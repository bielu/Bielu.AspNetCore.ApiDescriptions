using System.Text.Json.Nodes;
using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Validation;
using Shouldly;
using Xunit;
using static Bielu.OpenRpc.Tests.OpenRpcTestDocuments;

namespace Bielu.OpenRpc.Tests;

public class OpenRpcValidatorTests
{
    private static OpenRpcDiagnostic Single(OpenRpcDocument document)
    {
        var diagnostics = OpenRpcValidator.Validate(document);
        diagnostics.Count.ShouldBe(1, string.Join(Environment.NewLine, diagnostics));
        return diagnostics[0];
    }

    [Fact]
    public void Validate_ThrowsForNullDocument()
    {
        Should.Throw<ArgumentNullException>(() => OpenRpcValidator.Validate(null!));
    }

    [Fact]
    public void Validate_MinimalDocument_ReportsNothing()
    {
        OpenRpcValidator.Validate(Calculator()).ShouldBeEmpty();
    }

    [Fact]
    public void Validate_FullDocumentWithResolvableReferences_ReportsNothing()
    {
        OpenRpcValidator.Validate(Petstore()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("1.4")]
    [InlineData("latest")]
    [InlineData("")]
    [InlineData("1.04.1")]
    public void Validate_MalformedVersion_ReportsError(string version)
    {
        // Arrange
        var document = Calculator();
        document.OpenRpc = version;

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/openrpc");
        diagnostic.IsWarning.ShouldBeFalse();
    }

    [Theory]
    [InlineData("1.5.0")]
    [InlineData("2.0.0")]
    public void Validate_UnimplementedVersion_ReportsWarning(string version)
    {
        // Arrange
        var document = Calculator();
        document.OpenRpc = version;

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/openrpc");
        diagnostic.IsWarning.ShouldBeTrue();
        diagnostic.Message.ShouldContain("1.4.x");
    }

    [Fact]
    public void Validate_EmptyRequiredStrings_ReportsEachOne()
    {
        // Arrange
        var document = Calculator();
        document.Info.Title = "";
        document.Info.Version = " ";
        document.ExternalDocs = new OpenRpcExternalDocs { Url = "" };
        document.Servers = [new OpenRpcServer { Url = "" }];

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(["/info/title", "/info/version", "/externalDocs/url", "/servers/0/url"]);
    }

    [Fact]
    public void Validate_ExtensionWithoutPrefix_ReportsErrorOnEveryExtensibleObject()
    {
        // Arrange
        var bad = () => new Dictionary<string, JsonNode?> { ["custom"] = 1, ["x-fine"] = 2 };
        var document = Calculator();
        document.Extensions = bad();
        document.Info.Extensions = bad();
        document.Info.Contact = new OpenRpcContact { Extensions = bad() };
        document.Info.License = new OpenRpcLicense { Extensions = bad() };
        document.Methods[0].Value!.Extensions = bad();
        document.Methods[0].Value!.Params[0].Value!.Extensions = bad();

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(["/custom", "/info/custom", "/info/contact/custom", "/info/license/custom", "/methods/0/custom", "/methods/0/params/0/custom"]);
    }

    [Fact]
    public void Validate_DuplicateMethodNames_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "add", Params = [] });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/name");
        diagnostic.Message.ShouldContain("'add'");
    }

    [Fact]
    public void Validate_EmptyMethod_ReportsError()
    {
        // Arrange
        var document = Calculator();
        document.Methods.Add(new OpenRpcReferenceable<OpenRpcMethod>());

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1");
    }

    [Fact]
    public void Validate_RpcPrefix_WarnsExceptForDiscover()
    {
        // Arrange
        var document = Calculator(
            new OpenRpcMethod { Name = "rpc.discover", Params = [] },
            new OpenRpcMethod { Name = "rpc.ping", Params = [] });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/2/name");
        diagnostic.IsWarning.ShouldBeTrue();
    }

    [Fact]
    public void Validate_DuplicateParamNames_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "twice", Params = [Param("a"), Param("a")] });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/params/1");
    }

    [Fact]
    public void Validate_DuplicateParamThroughReference_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "limited", Params = [Param("limit"), OpenRpcReference.ToComponent("contentDescriptors", "limit")] });
        document.Components = new OpenRpcComponents
        {
            ContentDescriptors = new Dictionary<string, OpenRpcContentDescriptor> { ["limit"] = Param("limit") },
        };

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/params/1");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public void Validate_RequiredParamAfterOptional_ReportsError(bool? optionalRequired)
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "page", Params = [Param("cursor", optionalRequired), Param("size")] });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/params/1");
        diagnostic.Message.ShouldContain("'cursor'");
    }

    [Fact]
    public void Validate_OptionalParamsAfterRequired_ReportsNothing()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "page", Params = [Param("size"), Param("cursor", false), Param("filter", null)] });

        // Act & Assert
        OpenRpcValidator.Validate(document).ShouldBeEmpty();
    }

    [Fact]
    public void Validate_DuplicateErrorCodes_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "fail",
            Params = [],
            Errors = [new OpenRpcError { Code = 1, Message = "One." }, OpenRpcReference.ToComponent("errors", "AlsoOne")],
        });
        document.Components = new OpenRpcComponents
        {
            Errors = new Dictionary<string, OpenRpcError> { ["AlsoOne"] = new() { Code = 1, Message = "Also one." } },
        };

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/errors/1/code");
    }

    [Theory]
    [InlineData(-32768, true)]
    [InlineData(-32100, true)]
    [InlineData(-32099, false)]
    [InlineData(-32000, false)]
    [InlineData(-32602, false)]
    [InlineData(-32700, false)]
    [InlineData(-31999, false)]
    [InlineData(-32769, false)]
    public void Validate_ReservedErrorCode_WarnsOutsidePredefinedCodes(int code, bool warns)
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "fail", Params = [], Errors = [new OpenRpcError { Code = code, Message = "Failed." }] });

        // Act
        var diagnostics = OpenRpcValidator.Validate(document);

        // Assert
        diagnostics.Count.ShouldBe(warns ? 1 : 0);
        diagnostics.ShouldAllBe(d => d.IsWarning && d.Path == "/methods/1/errors/0/code");
    }

    [Fact]
    public void Validate_EmptyErrorMessage_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "fail", Params = [], Errors = [new OpenRpcError { Code = 1, Message = "" }] });

        // Act & Assert
        Single(document).Path.ShouldBe("/methods/1/errors/0/message");
    }

    [Fact]
    public void Validate_UnresolvedComponentReference_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "limited", Params = [OpenRpcReference.ToComponent("contentDescriptors", "missing")] });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/params/0");
        diagnostic.Message.ShouldContain("does not resolve");
    }

    [Fact]
    public void Validate_ReferenceToWrongSection_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "limited", Params = [OpenRpcReference.ToComponent("schemas", "Limit")] });
        document.Components = new OpenRpcComponents { Schemas = new Dictionary<string, JsonNode?> { ["Limit"] = IntegerSchema() } };

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/params/0");
        diagnostic.Message.ShouldContain("#/components/contentDescriptors");
    }

    [Fact]
    public void Validate_ExternalReference_IsNotFollowed()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "remote",
            Params = [new OpenRpcReference { Ref = "https://example.com/openrpc.json#/components/contentDescriptors/limit" }],
        });

        // Act & Assert
        OpenRpcValidator.Validate(document).ShouldBeEmpty();
    }

    [Fact]
    public void Validate_InternalMethodReference_MustResolve()
    {
        // Arrange
        var document = Calculator();
        document.Extensions = new Dictionary<string, JsonNode?>
        {
            ["x-methods"] = new JsonObject { ["subtract"] = new JsonObject { ["name"] = "subtract", ["params"] = new JsonArray() } },
        };
        document.Methods.Add(new OpenRpcReference { Ref = "#/x-methods/subtract" });
        document.Methods.Add(new OpenRpcReference { Ref = "#/methods/9" });
        document.Methods.Add(new OpenRpcReference { Ref = "#methods" });

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(["/methods/2", "/methods/3"]);
    }

    [Fact]
    public void Validate_MethodReferenceToOtherObject_ReportsError()
    {
        // Arrange
        var document = Calculator();
        document.Methods.Add(new OpenRpcReference { Ref = "#/info" });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1");
        diagnostic.Message.ShouldContain("Method Object");
    }

    [Fact]
    public void Validate_MethodReferenceDuplicatingName_ReportsError()
    {
        // Arrange
        var document = Calculator();
        document.Methods.Add(new OpenRpcReference { Ref = "#/methods/0" });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1");
        diagnostic.Message.ShouldContain("'add'");
    }

    [Fact]
    public void Validate_MethodReferenceChain_IsFollowed()
    {
        // Arrange
        var document = Calculator();
        document.Extensions = new Dictionary<string, JsonNode?>
        {
            ["x-alias"] = new JsonObject { ["$ref"] = "#/x-subtract" },
            ["x-subtract"] = new JsonObject { ["name"] = "subtract", ["params"] = new JsonArray() },
            ["x-external"] = new JsonObject { ["$ref"] = "https://example.com/openrpc.json#/methods/0" },
        };
        document.Methods.Add(new OpenRpcReference { Ref = "#/x-alias" });
        document.Methods.Add(new OpenRpcReference { Ref = "#/x-external" });

        // Act & Assert
        OpenRpcValidator.Validate(document).ShouldBeEmpty();
    }

    [Fact]
    public void Validate_MethodReferenceOutsideMethods_ValidatesTheMethodOnce()
    {
        // Arrange
        var document = Calculator();
        document.Extensions = new Dictionary<string, JsonNode?>
        {
            ["x-methods"] = new JsonObject
            {
                ["bad"] = new JsonObject
                {
                    ["name"] = "",
                    ["params"] = new JsonArray(
                        123,
                        new JsonObject { ["name"] = "a", ["schema"] = new JsonObject() },
                        new JsonObject { ["name"] = "a", ["required"] = true, ["schema"] = new JsonObject() },
                        new JsonObject { ["name"] = "b" },
                        new JsonObject { ["$ref"] = "#/components/contentDescriptors/missing" }),
                },
            },
        };
        document.Methods.Add(new OpenRpcReference { Ref = "#/x-methods/bad" });
        document.Methods.Add(new OpenRpcReference { Ref = "#/x-methods/bad" });

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(
        [
            "/x-methods/bad/name",
            "/x-methods/bad/params/0",
            "/x-methods/bad/params/2",
            "/x-methods/bad/params/2",
            "/x-methods/bad/params/3/schema",
            "/x-methods/bad/params/4",
        ]);
    }

    [Fact]
    public void Validate_MethodReferenceNestedInMethodsEntry_ValidatesTheMethod()
    {
        // Arrange
        var document = Calculator();
        document.Methods[0].Value!.Extensions = new Dictionary<string, JsonNode?>
        {
            ["x-method"] = new JsonObject { ["name"] = "", ["params"] = new JsonArray(123) },
        };
        document.Methods.Add(new OpenRpcReference { Ref = "#/methods/0/x-method" });

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(["/methods/0/x-method/name", "/methods/0/x-method/params/0"]);
    }

    [Fact]
    public void Validate_MethodReferenceCycle_ReportsError()
    {
        // Arrange
        var document = Calculator();
        document.Methods.Add(new OpenRpcReference { Ref = "#/methods/2" });
        document.Methods.Add(new OpenRpcReference { Ref = "#/methods/1" });

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(["/methods/1", "/methods/2"]);
    }

    [Fact]
    public void Validate_UndefinedParamStructure_ReportsErrorWithoutThrowing()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "odd", Params = [], ParamStructure = (OpenRpcParamStructure)42 });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/paramStructure");
        diagnostic.IsWarning.ShouldBeFalse();
    }

    [Fact]
    public void Validate_ComponentNameNeedingPercentEncoding_ResolvesThroughToComponent()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "limited", Params = [OpenRpcReference.ToComponent("contentDescriptors", "a%20b")] });
        document.Components = new OpenRpcComponents
        {
            ContentDescriptors = new Dictionary<string, OpenRpcContentDescriptor>
            {
                ["a%20b"] = new() { Name = "limit", Schema = IntegerSchema() },
            },
        };

        // Act & Assert
        OpenRpcValidator.Validate(document).ShouldBeEmpty();
    }

    [Fact]
    public void Validate_EmptyReference_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "limited", Params = [new OpenRpcReference { Ref = "" }] });

        // Act & Assert
        Single(document).Path.ShouldBe("/methods/1/params/0");
    }

    [Fact]
    public void Validate_EmptyReferenceable_ReportsErrorWithoutThrowing()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod { Name = "broken", Params = [new OpenRpcReferenceable<OpenRpcContentDescriptor>()] });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/params/0");
    }

    [Fact]
    public void Validate_UnresolvedSchemaReference_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "pet",
            Params = [],
            Result = new OpenRpcContentDescriptor
            {
                Name = "pet",
                Schema = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonArray(new JsonObject { ["$ref"] = "#/components/schemas/Pet" }),
                    ["default"] = new JsonObject { ["$ref"] = "not a reference" },
                },
            },
        });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/result/schema/items/0/$ref");
    }

    [Fact]
    public void Validate_FragmentReferenceUnderSchemaId_ResolvesAgainstThatSchema()
    {
        // Arrange
        var schema = new JsonObject
        {
            ["$id"] = "https://example.com/pet.json",
            ["definitions"] = new JsonObject { ["Pet"] = new JsonObject() },
            ["$ref"] = "#/definitions/Pet",
            ["properties"] = new JsonObject
            {
                ["pet"] = new JsonObject { ["$ref"] = "#/definitions/Pet" },
                ["missing"] = new JsonObject { ["$ref"] = "#/definitions/Missing" },
                ["anchored"] = new JsonObject { ["$id"] = "#anchor", ["$ref"] = "#/definitions/Pet" },
            },
        };
        var document = Calculator(new OpenRpcMethod { Name = "pet", Params = [new OpenRpcContentDescriptor { Name = "pet", Schema = schema }] });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/params/0/schema/properties/missing/$ref");
    }

    [Theory]
    [InlineData("properties", "default")]
    [InlineData("properties", "$ref")]
    [InlineData("patternProperties", "enum")]
    [InlineData("$defs", "const")]
    public void Validate_SchemaMapEntryNamedLikeKeyword_IsCheckedAsSchema(string keyword, string name)
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "pet",
            Params = [],
            Result = new OpenRpcContentDescriptor
            {
                Name = "pet",
                Schema = new JsonObject
                {
                    [keyword] = new JsonObject { [name] = new JsonObject { ["$ref"] = "#/components/schemas/Missing" } },
                },
            },
        });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe($"/methods/1/result/schema/{keyword}/{name}/$ref");
    }

    [Fact]
    public void Validate_SchemaThatIsNotObjectOrBoolean_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "odd",
            Params = [new OpenRpcContentDescriptor { Name = "flag", Schema = JsonValue.Create(true) }],
            Result = new OpenRpcContentDescriptor { Name = "value", Schema = JsonValue.Create("integer") },
        });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/result/schema");
    }

    [Fact]
    public void Validate_LinkToUnknownMethod_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "linked",
            Params = [],
            Links = [new OpenRpcLink { Method = "add" }, new OpenRpcLink { Method = "subtract", Server = new OpenRpcServer { Url = "" } }],
        });

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(["/methods/1/links/1/method", "/methods/1/links/1/server/url"]);
    }

    [Fact]
    public void Validate_ExampleResultOnNotificationMethod_ReportsWarning()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "notify",
            Params = [],
            Examples =
            [
                new OpenRpcExamplePairing { Name = "sent", Params = [] },
                new OpenRpcExamplePairing { Name = "answered", Params = [], Result = new OpenRpcExample { Name = "ok", Value = true } },
            ],
        });

        // Act
        var diagnostic = Single(document);

        // Assert
        diagnostic.Path.ShouldBe("/methods/1/examples/1/result");
        diagnostic.IsWarning.ShouldBeTrue();
    }

    [Fact]
    public void Validate_ExamplePairingParamsMustPointAtExamples()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "sample",
            Params = [],
            Examples = [new OpenRpcExamplePairing { Name = "", Params = [OpenRpcReference.ToComponent("schemas", "Pet")] }],
        });
        document.Components = new OpenRpcComponents { Schemas = new Dictionary<string, JsonNode?> { ["Pet"] = IntegerSchema() } };

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(["/methods/1/examples/0/name", "/methods/1/examples/0/params/0"]);
    }

    [Fact]
    public void Validate_EmptyTagName_ReportsError()
    {
        // Arrange
        var document = Calculator(new OpenRpcMethod
        {
            Name = "tagged",
            Params = [],
            Tags = [new OpenRpcTag { Name = "", ExternalDocs = new OpenRpcExternalDocs { Url = "" } }],
        });

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(["/methods/1/tags/0/name", "/methods/1/tags/0/externalDocs/url"]);
    }

    [Fact]
    public void Validate_ServerVariables_WarnsForUndefinedVariableAndDefaultOutsideEnum()
    {
        // Arrange
        var document = Calculator();
        document.Servers =
        [
            new OpenRpcServer
            {
                Url = "ws://{host}:{port}",
                Variables = new Dictionary<string, OpenRpcServerVariable> { ["port"] = new() { Default = "80", Enum = ["8545"] } },
            },
        ];

        // Act
        var diagnostics = OpenRpcValidator.Validate(document);

        // Assert
        diagnostics.Select(d => d.Path).ShouldBe(["/servers/0/url", "/servers/0/variables/port/default"]);
        diagnostics.ShouldAllBe(d => d.IsWarning);
    }

    [Fact]
    public void Validate_ComponentsAreValidatedEvenWhenUnreferenced()
    {
        // Arrange
        var document = Calculator();
        document.Components = new OpenRpcComponents
        {
            Schemas = new Dictionary<string, JsonNode?> { ["a/b"] = JsonValue.Create(1) },
            ContentDescriptors = new Dictionary<string, OpenRpcContentDescriptor> { ["c"] = new() { Name = "", Schema = IntegerSchema() } },
            Errors = new Dictionary<string, OpenRpcError> { ["e"] = new() { Code = 1, Message = "" } },
            Links = new Dictionary<string, OpenRpcLink> { ["l"] = new() { Method = "nope" } },
            Examples = new Dictionary<string, OpenRpcExample> { ["x"] = new() { Name = "", Value = null } },
            ExamplePairings = new Dictionary<string, OpenRpcExamplePairing> { ["p"] = new() { Name = "", Params = [] } },
            Tags = new Dictionary<string, OpenRpcTag> { ["t"] = new() { Name = "" } },
        };

        // Act
        var paths = OpenRpcValidator.Validate(document).Select(d => d.Path);

        // Assert
        paths.ShouldBe(
        [
            "/components/schemas/a~1b",
            "/components/contentDescriptors/c/name",
            "/components/errors/e/message",
            "/components/links/l/method",
            "/components/examples/x/name",
            "/components/examplePairings/p/name",
            "/components/tags/t/name",
        ]);
    }

    [Fact]
    public void Diagnostic_ToString_IncludesSeverityAndPath()
    {
        new OpenRpcDiagnostic("/a", "Bad.").ToString().ShouldBe("error at /a: Bad.");
        new OpenRpcDiagnostic("/a", "Hmm.", isWarning: true).ToString().ShouldBe("warning at /a: Hmm.");
    }

    [Fact]
    public void Diagnostic_ThrowsForNullArguments()
    {
        Should.Throw<ArgumentNullException>(() => new OpenRpcDiagnostic(null!, "m"));
        Should.Throw<ArgumentNullException>(() => new OpenRpcDiagnostic("/", null!));
    }
}
