using System.Text;
using System.Text.Json.Nodes;
using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Validation;
using Bielu.OpenRpc.Writers;
using Shouldly;
using Xunit;

namespace Bielu.OpenRpc.Tests;

public class OpenRpcReaderTests
{
    /// <summary>A document in the shape of the OpenRPC project's petstore example.</summary>
    private const string PetstoreJson = """
        {
          "openrpc": "1.4.1",
          "info": { "version": "1.0.0", "title": "Petstore", "license": { "name": "MIT" } },
          "servers": [{ "url": "http://localhost:8080" }],
          "methods": [
            {
              "name": "list_pets",
              "summary": "List all pets",
              "tags": [{ "name": "pets" }],
              "paramStructure": "by-position",
              "params": [
                { "name": "limit", "description": "How many items to return", "required": false, "schema": { "type": "integer", "minimum": 1 } }
              ],
              "result": { "name": "pets", "schema": { "type": "array", "items": { "$ref": "#/components/schemas/Pet" } } },
              "errors": [{ "code": 100, "message": "pets busy" }],
              "examples": [
                {
                  "name": "listPetExample",
                  "description": "List pet example",
                  "params": [{ "name": "limit", "value": 1 }],
                  "result": { "name": "listPetResultExample", "value": [{ "id": 7, "name": "fluffy" }] }
                }
              ]
            },
            {
              "name": "get_pet",
              "params": [{ "$ref": "#/components/contentDescriptors/PetId" }],
              "result": { "name": "pet", "schema": { "$ref": "#/components/schemas/Pet" } },
              "links": [{ "name": "self", "method": "get_pet", "params": { "petId": "$result.id" } }]
            }
          ],
          "components": {
            "contentDescriptors": {
              "PetId": { "name": "petId", "required": true, "schema": { "type": "integer" } }
            },
            "schemas": {
              "Pet": { "type": "object", "required": ["id", "name"], "properties": { "id": { "type": "integer" }, "name": { "type": "string" } } }
            }
          }
        }
        """;

    [Fact]
    public void Read_Json_ReadsEveryPart()
    {
        // Act
        var result = OpenRpcStringReader.Read(PetstoreJson);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        result.HasErrors.ShouldBeFalse();
        var document = result.Document!;
        document.OpenRpc.ShouldBe("1.4.1");
        document.Info.License!.Name.ShouldBe("MIT");
        document.Servers!.Single().Url.ShouldBe("http://localhost:8080");

        var list = document.Methods[0].Value!;
        list.ParamStructure.ShouldBe(OpenRpcParamStructure.ByPosition);
        list.Tags!.Single().Value!.Name.ShouldBe("pets");
        list.Params.Single().Value!.Required.ShouldBe(false);
        list.Errors!.Single().Value!.Code.ShouldBe(100);
        list.Examples!.Single().Value!.Result!.Value!.Value!.AsArray().Count.ShouldBe(1);

        var get = document.Methods[1].Value!;
        get.Params.Single().Reference!.Ref.ShouldBe("#/components/contentDescriptors/PetId");
        get.Links!.Single().Value!.Params!["petId"]!.GetValue<string>().ShouldBe("$result.id");

        document.Components!.ContentDescriptors!["PetId"].Required.ShouldBe(true);
        document.Components.Schemas!["Pet"]!["required"]!.AsArray().Count.ShouldBe(2);
        OpenRpcValidator.Validate(document).ShouldBeEmpty();
    }

    [Fact]
    public void Read_ThenWrite_ReproducesTheDocument()
    {
        // Act
        var document = OpenRpcStringReader.Read(PetstoreJson).Document!;

        // Assert
        JsonNode.DeepEquals(document.ToJsonNode(), JsonNode.Parse(PetstoreJson)).ShouldBeTrue();
    }

    [Fact]
    public void Read_WrittenFullDocument_RoundTripsThroughJsonAndYaml()
    {
        // Arrange
        var original = OpenRpcTestDocuments.Petstore().ToJsonNode();

        // Act
        var fromJson = OpenRpcStringReader.Read(OpenRpcJsonWriter.Write(OpenRpcTestDocuments.Petstore()));
        var fromYaml = OpenRpcStringReader.Read(OpenRpcYamlWriter.Write(OpenRpcTestDocuments.Petstore()));

        // Assert
        fromJson.Diagnostics.ShouldBeEmpty();
        fromYaml.Diagnostics.ShouldBeEmpty();
        fromJson.Document!.ToJsonNode().ToJsonString().ShouldBe(original.ToJsonString());
        fromYaml.Document!.ToJsonNode().ToJsonString().ShouldBe(original.ToJsonString());
    }

    [Fact]
    public void Read_YamlFlowMappingStartingWithBrace_FallsBackToYaml()
    {
        // Arrange
        const string yaml = "{ openrpc: 1.4.1, info: { title: T, version: '1' }, methods: [] }";

        // Act
        var result = OpenRpcStringReader.Read(yaml);

        // Assert
        result.Diagnostics.ShouldBeEmpty();
        result.Document!.Info.Title.ShouldBe("T");
    }

    [Fact]
    public void Read_TextAndStreamReaders_ReadTheSameDocument()
    {
        // Arrange
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(PetstoreJson));

        // Act
        var fromText = OpenRpcTextReader.Read(new StringReader(PetstoreJson));
        var fromStream = OpenRpcStreamReader.Read(stream);

        // Assert
        fromText.Document!.Methods.Count.ShouldBe(2);
        fromStream.Document!.Methods.Count.ShouldBe(2);
        stream.CanRead.ShouldBeTrue();
    }

    [Fact]
    public void Read_UnparsableInput_ReturnsDiagnosticWithoutDocument()
    {
        // Act
        var result = OpenRpcStringReader.Read("openrpc: [unclosed");

        // Assert
        result.Document.ShouldBeNull();
        result.HasErrors.ShouldBeTrue();
        result.Diagnostics.Single().Path.ShouldBe("/");
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("just text")]
    public void Read_RootThatIsNotAnObject_ReportsErrorWithEmptyDocument(string content)
    {
        // Act
        var result = OpenRpcStringReader.Read(content);

        // Assert
        result.Diagnostics.Single().Path.ShouldBe("/");
        result.Document!.Methods.ShouldBeEmpty();
    }

    [Fact]
    public void Read_MissingRequiredFields_ReportsEachWithDefaults()
    {
        // Act
        var result = OpenRpcStringReader.Read("""{ "info": {}, "methods": [{ "params": [{ "name": "a" }] }, { "name": "b" }] }""");

        // Assert
        result.Diagnostics.Select(d => d.Path).ShouldBe(
        [
            "/openrpc",
            "/info/title",
            "/info/version",
            "/methods/0/name",
            "/methods/0/params/0/schema",
            "/methods/1/params",
        ]);
        result.Document!.Methods[1].Value!.Params.ShouldBeEmpty();
        result.Document.Methods[0].Value!.Params[0].Value!.Schema.ShouldBeOfType<JsonObject>();
    }

    [Theory]
    [InlineData("""{ "openrpc": "1.4.1", "openrpc": "1.4.0", "info": { "title": "t", "version": "1" }, "methods": [] }""")]
    [InlineData("""{ "openrpc": "1.4.1", "info": { "title": "t", "title": "u", "version": "1" }, "methods": [] }""")]
    [InlineData("""{ "openrpc": "1.4.1", "info": { "title": "t", "version": "1" }, "methods": [{ "name": "m", "params": [], "x-a": { "b": 1, "b": 2 } }] }""")]
    [InlineData("openrpc: 1.4.1\nopenrpc: 1.4.0\ninfo: { title: t, version: '1' }\nmethods: []\n")]
    public void Read_RepeatedMemberName_ReportsDiagnosticWithoutThrowing(string content)
    {
        // Act
        var result = OpenRpcStringReader.Read(content);

        // Assert
        result.Document.ShouldBeNull();
        result.Diagnostics.Single().Path.ShouldBe("/");
        result.HasErrors.ShouldBeTrue();
    }

    [Fact]
    public void Read_LicenseWithoutName_ReportsError()
    {
        // Act
        var result = OpenRpcStringReader.Read("""{ "openrpc": "1.4.1", "info": { "title": "t", "version": "1", "license": { "url": "https://example.com" } }, "methods": [] }""");

        // Assert
        result.Diagnostics.Single().Path.ShouldBe("/info/license/name");
        result.Document!.Info.License!.Url.ShouldBe("https://example.com");
    }

    [Fact]
    public void Read_EmptyReference_ReportsError()
    {
        // Act
        var result = OpenRpcStringReader.Read("""{ "openrpc": "1.4.1", "info": { "title": "t", "version": "1" }, "methods": [{ "$ref": "" }, { "$ref": "#/x-methods/a" }] }""");

        // Assert
        result.Diagnostics.Single().Path.ShouldBe("/methods/0/$ref");
        result.Document!.Methods.Single().Reference!.Ref.ShouldBe("#/x-methods/a");
    }

    [Fact]
    public void Read_MissingInfoAndMethods_ReportsErrors()
    {
        // Act
        var result = OpenRpcStringReader.Read("""{ "openrpc": "1.4.1" }""");

        // Assert
        result.Diagnostics.Select(d => d.Path).ShouldBe(["/info", "/methods"]);
    }

    [Fact]
    public void Read_WrongTypes_ReportsErrors()
    {
        // Arrange
        const string json = """
            {
              "openrpc": 1.4,
              "info": "nope",
              "servers": {},
              "methods": [
                null,
                "text",
                {
                  "name": "m",
                  "paramStructure": "named",
                  "params": [],
                  "deprecated": "yes",
                  "errors": [{ "code": "one", "message": 1 }],
                  "tags": [{ "$ref": 5 }]
                }
              ],
              "components": { "schemas": [], "errors": { "e": null, "f": 3 } }
            }
            """;

        // Act
        var result = OpenRpcStringReader.Read(json);

        // Assert
        result.Diagnostics.Select(d => d.Path).ShouldBe(
        [
            "/openrpc",
            "/info",
            "/servers",
            "/methods/0",
            "/methods/1",
            "/methods/2/paramStructure",
            "/methods/2/errors/0/code",
            "/methods/2/errors/0/message",
            "/methods/2/deprecated",
            "/methods/2/tags/0/$ref",
            "/components/schemas",
            "/components/errors/e",
            "/components/errors/f",
        ],
        ignoreOrder: true);
        result.Diagnostics.ShouldAllBe(d => !d.IsWarning);
    }

    [Fact]
    public void Read_UnrecognizedVersion_Warns()
    {
        // Act
        var result = OpenRpcStringReader.Read("""{ "openrpc": "2.0.0", "info": { "title": "T", "version": "1" }, "methods": [] }""");

        // Assert
        var diagnostic = result.Diagnostics.Single();
        diagnostic.Path.ShouldBe("/openrpc");
        diagnostic.IsWarning.ShouldBeTrue();
    }

    [Fact]
    public void Read_UnknownFields_AreKeptAsExtensions()
    {
        // Arrange
        const string json = """{ "openrpc": "1.4.1", "info": { "title": "T", "version": "1", "x-logo": "l", "owner": "me" }, "methods": [] }""";

        // Act
        var lenient = OpenRpcStringReader.Read(json);
        var strict = OpenRpcStringReader.Read(json, new OpenRpcReaderSettings { IgnoreUnrecognizedFields = false });

        // Assert
        lenient.Diagnostics.ShouldBeEmpty();
        lenient.Document!.Info.Extensions!.Keys.ShouldBe(["x-logo", "owner"]);
        strict.Diagnostics.Single().Path.ShouldBe("/info/owner");
        strict.Diagnostics.Single().IsWarning.ShouldBeTrue();
    }

    [Fact]
    public void Read_UnknownFieldsOnObjectsWithoutExtensions_AreDroppedWithWarning()
    {
        // Arrange
        const string json = """
            {
              "openrpc": "1.4.1",
              "info": { "title": "T", "version": "1" },
              "methods": [{ "name": "m", "params": [{ "$ref": "#/components/contentDescriptors/a", "summary": "s" }], "errors": [{ "code": 1, "message": "m", "x-hint": 1 }] }],
              "components": { "contentDescriptors": { "a": { "name": "a", "schema": true } }, "extra": {} }
            }
            """;

        // Act
        var result = OpenRpcStringReader.Read(json);

        // Assert
        result.Diagnostics.Select(d => d.Path).ShouldBe(["/methods/0/params/0/summary", "/methods/0/errors/0/x-hint", "/components/extra"]);
        result.Diagnostics.ShouldAllBe(d => d.IsWarning);
    }

    [Fact]
    public void Read_ExampleWithoutValue_ReportsError()
    {
        // Arrange
        const string json = """
            { "openrpc": "1.4.1", "info": { "title": "T", "version": "1" }, "methods": [],
              "components": { "examples": { "a": { "name": "a" }, "b": { "name": "b", "value": null } } } }
            """;

        // Act
        var result = OpenRpcStringReader.Read(json);

        // Assert
        result.Diagnostics.Single().Path.ShouldBe("/components/examples/a/value");
        result.Document!.Components!.Examples!["b"].Value.ShouldBeNull();
    }

    [Fact]
    public void Read_ServerVariablesAndExternalDocs_AreRead()
    {
        // Arrange
        const string json = """
            {
              "openrpc": "1.4.1",
              "info": { "title": "T", "version": "1", "contact": { "email": "a@b.c" } },
              "externalDocs": { "url": "https://docs" },
              "servers": [{ "url": "ws://{host}", "variables": { "host": { "default": "localhost", "enum": ["localhost", 5], "x": 1 } } }],
              "methods": []
            }
            """;

        // Act
        var result = OpenRpcStringReader.Read(json);

        // Assert
        result.Diagnostics.Select(d => d.Path).ShouldBe(["/servers/0/variables/host/x", "/servers/0/variables/host/enum/1"], ignoreOrder: true);
        var variable = result.Document!.Servers![0].Variables!["host"];
        variable.Enum.ShouldBe(["localhost"]);
        result.Document.ExternalDocs!.Url.ShouldBe("https://docs");
        result.Document.Info.Contact!.Email.ShouldBe("a@b.c");
    }

    [Fact]
    public void Read_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() => OpenRpcStringReader.Read(null!));
        Should.Throw<ArgumentNullException>(() => OpenRpcTextReader.Read(null!));
        Should.Throw<ArgumentNullException>(() => OpenRpcStreamReader.Read(null!));
    }
}
