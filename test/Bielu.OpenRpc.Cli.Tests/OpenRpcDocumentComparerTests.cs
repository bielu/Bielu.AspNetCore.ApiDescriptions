using Bielu.Cli.Shared.Diff;
using Bielu.OpenRpc.Cli.Commands;
using Shouldly;
using Xunit;
using static Bielu.OpenRpc.Cli.Tests.Documents;

namespace Bielu.OpenRpc.Cli.Tests;

public class OpenRpcDocumentComparerTests
{
    private static List<DocumentChange> Compare(Models.OpenRpcDocument @base, Models.OpenRpcDocument head) =>
        [.. new OpenRpcDocumentComparer().Compare(@base, head)];

    [Fact]
    public void Compare_SameDocument_HasNoChanges()
    {
        var document = With(Method("add", Param("a"), Result()));

        Compare(document, With(Method("add", Param("a"), Result()))).ShouldBeEmpty();
    }

    [Fact]
    public void Compare_RemovedAndAddedMethods()
    {
        // Act
        var changes = Compare(With(Method("add"), Method("sub")), With(Method("add"), Method("mul")));

        // Assert
        changes.Summary().ShouldBe([("methods/sub", ChangeSeverity.Breaking), ("methods/mul", ChangeSeverity.NonBreaking)]);
    }

    [Fact]
    public void Compare_RemovedParam_IsBreaking_AndAddedRequiredParamIsToo()
    {
        // Act
        var removed = Compare(With(Method("m", $"{Param("a")},{Param("b")}")), With(Method("m", Param("a"))));
        var addedRequired = Compare(With(Method("m", Param("a"))), With(Method("m", $"{Param("a")},{Param("b")}")));
        var addedOptional = Compare(With(Method("m", Param("a"))), With(Method("m", $"{Param("a")},{Param("b", required: false)}")));

        // Assert
        removed.Summary().ShouldBe([("methods/m/params/b", ChangeSeverity.Breaking)]);
        addedRequired.Summary().ShouldBe([("methods/m/params/b", ChangeSeverity.Breaking)]);
        addedOptional.Summary().ShouldBe([("methods/m/params/b", ChangeSeverity.NonBreaking)]);
    }

    [Fact]
    public void Compare_RequiredToggled()
    {
        // Act
        var nowRequired = Compare(With(Method("m", Param("a", required: false))), With(Method("m", Param("a"))));
        var nowOptional = Compare(With(Method("m", Param("a"))), With(Method("m", Param("a", required: null))));

        // Assert
        nowRequired.Summary().ShouldBe([("methods/m/params/a", ChangeSeverity.Breaking)]);
        nowOptional.Summary().ShouldBe([("methods/m/params/a", ChangeSeverity.NonBreaking)]);
    }

    [Fact]
    public void Compare_ParamSchema_AnnotationsAreIgnored_ButConstraintsAreNot()
    {
        // Act
        var annotated = Compare(
            With(Method("m", Param("a", """{ "type": "string", "description": "old", "title": "A" }"""))),
            With(Method("m", Param("a", """{ "type": "string", "description": "new" }"""))));
        var constrained = Compare(
            With(Method("m", Param("a", """{ "type": "string" }"""))),
            With(Method("m", Param("a", """{ "type": "string", "maxLength": 3 }"""))));

        // Assert
        annotated.ShouldBeEmpty();
        constrained.Summary().ShouldBe([("methods/m/params/a/schema", ChangeSeverity.Breaking)]);
    }

    [Fact]
    public void Compare_RequiredPropertyOrder_DoesNotChangeTheSchema()
    {
        // Arrange
        var before = With(Method("m", Param("a", """{ "type": "object", "required": ["first", "second"] }""")));
        var reordered = With(Method("m", Param("a", """{ "type": "object", "required": ["second", "first"] }""")));
        var changed = With(Method("m", Param("a", """{ "type": "object", "required": ["first", "third"] }""")));

        // Act & Assert
        Compare(before, reordered).ShouldBeEmpty();
        Compare(before, changed).Summary().ShouldBe([("methods/m/params/a/schema", ChangeSeverity.Breaking)]);
    }

    [Fact]
    public void Compare_PropertyNamedLikeAnAnnotation_IsNotIgnored()
    {
        // Act
        var changes = Compare(
            With(Method("m", Param("a", """{ "type": "object", "properties": { "description": { "type": "string" } } }"""))),
            With(Method("m", Param("a", """{ "type": "object", "properties": { "description": { "type": "integer" } } }"""))));

        // Assert
        changes.Summary().ShouldBe([("methods/m/params/a/schema", ChangeSeverity.Breaking)]);
    }

    [Fact]
    public void Compare_EnumValues_AreCompared_NotNormalized()
    {
        // Act
        var changes = Compare(
            With(Method("m", Param("a", """{ "enum": [{ "description": "x" }] }"""))),
            With(Method("m", Param("a", """{ "enum": [{ "description": "y" }] }"""))));

        // Assert
        changes.Summary().ShouldBe([("methods/m/params/a/schema", ChangeSeverity.Breaking)]);
    }

    [Fact]
    public void Compare_ReorderedParams_ByPosition_AreBreaking_ButByNameAreNot()
    {
        // Arrange
        var ab = $"{Param("a")},{Param("b")}";
        var ba = $"{Param("b")},{Param("a")}";

        // Act
        var byPosition = Compare(With(Method("m", ab)), With(Method("m", ba)));
        var byName = Compare(With(Method("m", ab, extra: """, "paramStructure": "by-name" """)), With(Method("m", ba, extra: """, "paramStructure": "by-name" """)));

        // Assert
        byPosition.Summary().ShouldBe([("methods/m/params", ChangeSeverity.Breaking)]);
        byName.ShouldBeEmpty();
    }

    [Fact]
    public void Compare_ReorderedParams_FromByNameToEither_AreNotBreaking()
    {
        // Arrange
        // Every existing call is by name, so the order the new by-position form uses breaks none of them.
        var ab = $"{Param("a")},{Param("b")}";
        var ba = $"{Param("b")},{Param("a")}";

        // Act
        var changes = Compare(With(Method("m", ab, extra: """, "paramStructure": "by-name" """)), With(Method("m", ba, extra: """, "paramStructure": "either" """)));

        // Assert
        changes.Summary().ShouldBe([("methods/m/paramStructure", ChangeSeverity.NonBreaking)]);
    }

    [Fact]
    public void Compare_OptionalParamInsertedBeforeExistingOne_IsBreakingByPosition()
    {
        // Act
        var inserted = Compare(With(Method("m", Param("a"))), With(Method("m", $"{Param("x", required: false)},{Param("a")}")));
        var appended = Compare(With(Method("m", Param("a"))), With(Method("m", $"{Param("a")},{Param("x", required: false)}")));

        // Assert
        inserted.Select(c => c.Severity).ShouldContain(ChangeSeverity.Breaking);
        inserted.ShouldContain(c => c.Path == "methods/m/params" && c.Severity == ChangeSeverity.Breaking);
        appended.Summary().ShouldBe([("methods/m/params/x", ChangeSeverity.NonBreaking)]);
    }

    [Theory]
    [InlineData("either", "by-name", ChangeSeverity.Breaking)]
    [InlineData("by-name", "by-position", ChangeSeverity.Breaking)]
    [InlineData("by-name", "either", ChangeSeverity.NonBreaking)]
    public void Compare_ParamStructure(string from, string to, ChangeSeverity severity)
    {
        // Act
        var changes = Compare(
            With(Method("m", extra: $", \"paramStructure\": \"{from}\"")),
            With(Method("m", extra: $", \"paramStructure\": \"{to}\"")));

        // Assert
        changes.Summary().ShouldBe([("methods/m/paramStructure", severity)]);
    }

    [Fact]
    public void Compare_Result()
    {
        // Act
        var lost = Compare(With(Method("m", result: Result())), With(Method("m")));
        var gained = Compare(With(Method("m")), With(Method("m", result: Result())));
        var changed = Compare(With(Method("m", result: Result())), With(Method("m", result: Result("""{ "type": "string" }"""))));

        // Assert
        lost.Summary().ShouldBe([("methods/m/result", ChangeSeverity.Breaking)]);
        gained.Summary().ShouldBe([("methods/m/result", ChangeSeverity.NonBreaking)]);
        changed.Summary().ShouldBe([("methods/m/result/schema", ChangeSeverity.Breaking)]);
    }

    [Fact]
    public void Compare_Errors_AreNonBreaking()
    {
        // Act
        var changes = Compare(
            With(Method("m", extra: """, "errors": [{ "code": 1, "message": "a" }, { "code": 2, "message": "b" }]""")),
            With(Method("m", extra: """, "errors": [{ "code": 2, "message": "b" }, { "code": 3, "message": "c" }]""")));

        // Assert
        changes.Summary().ShouldBe([("methods/m/errors/1", ChangeSeverity.NonBreaking), ("methods/m/errors/3", ChangeSeverity.NonBreaking)]);
    }

    [Fact]
    public void Compare_Deprecation_IsNonBreaking()
    {
        // Act
        var deprecated = Compare(With(Method("m")), With(Method("m", extra: """, "deprecated": true""")));
        var restored = Compare(With(Method("m", extra: """, "deprecated": true""")), With(Method("m")));

        // Assert
        deprecated.Single().Message.ShouldContain("deprecated");
        restored.Single().Message.ShouldContain("un-deprecated");
        deprecated.Concat(restored).ShouldAllBe(c => c.Severity == ChangeSeverity.NonBreaking);
    }

    [Fact]
    public void Compare_ReferencedParamsAndErrors_AreResolved()
    {
        // Arrange
        const string baseComponents = """{ "contentDescriptors": { "limit": { "name": "limit", "required": true, "schema": { "type": "integer" } } }, "errors": { "gone": { "code": 5, "message": "m" } } }""";
        const string headComponents = """{ "contentDescriptors": { "limit": { "name": "limit", "required": true, "schema": { "type": "string" } } } }""";
        var method = Method("m", """{ "$ref": "#/components/contentDescriptors/limit" }""", extra: """, "errors": [{ "$ref": "#/components/errors/gone" }]""");
        var headMethod = Method("m", """{ "$ref": "#/components/contentDescriptors/limit" }""");

        // Act
        var changes = Compare(WithComponents(baseComponents, method), WithComponents(headComponents, headMethod));

        // Assert
        changes.Summary().ShouldBe([("methods/m/params/limit/schema", ChangeSeverity.Breaking), ("methods/m/errors/5", ChangeSeverity.NonBreaking)]);
    }

    [Fact]
    public void Compare_ReferencedMethods_AreResolved()
    {
        // Arrange
        // The base lists the method through a reference into an extension, following a second reference; the head
        // drops the entry but keeps the extension, so the method is gone.
        const string methods = """{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "x-methods": { "alias": { "$ref": "#/x-methods/add" }, "add": { "name": "add", "params": [{ "name": "a", "required": true, "schema": { "type": "integer" } }] } }, "methods": [METHODS] }""";
        var @base = Readers.OpenRpcStringReader.Read(methods.Replace("METHODS", """{ "$ref": "#/x-methods/alias" }""")).Document!;
        var head = Readers.OpenRpcStringReader.Read(methods.Replace("METHODS", "")).Document!;
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(@base, head);

        // Assert
        changes.Summary().ShouldBe([("methods/add", ChangeSeverity.Breaking)]);
        comparer.Warnings.ShouldBeEmpty();
        comparer.Compare(@base, @base).ShouldBeEmpty();
    }

    [Fact]
    public void Compare_UnresolvedMethodReference_IsReportedAsAWarning()
    {
        // Arrange
        var document = Readers.OpenRpcStringReader.Read("""{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "methods": [{ "$ref": "#/x-missing" }] }""").Document!;
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(document, document);

        // Assert
        changes.ShouldBeEmpty();
        comparer.Warnings.Count.ShouldBe(2);
        comparer.Warnings.ShouldAllBe(warning => warning.Contains("'#/x-missing'"));
    }

    [Fact]
    public void Compare_ComponentSchemas()
    {
        // Act
        var changes = Compare(
            WithComponents("""{ "schemas": { "Gone": { "type": "string" }, "Same": { "type": "string" }, "Changed": { "type": "string" } } }"""),
            WithComponents("""{ "schemas": { "New": { "type": "string" }, "Same": { "type": "string", "description": "x" }, "Changed": { "type": "integer" } } }"""));

        // Assert
        changes.Summary().ShouldBe(
        [
            ("components/schemas/Gone", ChangeSeverity.Breaking),
            ("components/schemas/Changed", ChangeSeverity.Breaking),
            ("components/schemas/New", ChangeSeverity.NonBreaking),
        ]);
    }

    [Fact]
    public void Compare_ExternalParamReferenceWithChangedTarget_IsUnresolvedNotUnchanged()
    {
        // Arrange
        // The release-review repro: the referenced descriptor's schema went from string to integer in another file.
        var @base = With(Method("getUser", """{ "$ref": "./descriptors.json#/id" }"""));
        var head = With(Method("getUser", """{ "$ref": "./descriptors.json#/id" }"""));
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(@base, head);

        // Assert
        changes.ShouldBeEmpty();
        comparer.UnresolvedReferences.ShouldBe(
        [
            new UnresolvedReference("base", "methods/getUser/params/0", "./descriptors.json#/id"),
            new UnresolvedReference("head", "methods/getUser/params/0", "./descriptors.json#/id"),
        ]);
        comparer.Warnings.ShouldContain(warning => warning.Contains("The base document's methods/getUser/params/0 reference './descriptors.json#/id' points outside the document")
            && warning.Contains("the params of method 'getUser' were not compared"));
    }

    [Fact]
    public void Compare_InlineParamInBase_UnresolvedReferenceInHead_DoesNotReportRemoval()
    {
        // Arrange
        var @base = With(Method("m", $"{Param("a")},{Param("b")}"));
        var head = With(Method("m", $$"""{{Param("a")}},{ "$ref": "#/components/contentDescriptors/missing" }"""));
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(@base, head);

        // Assert
        changes.ShouldBeEmpty();
        comparer.UnresolvedReferences.ShouldBe([new UnresolvedReference("head", "methods/m/params/1", "#/components/contentDescriptors/missing")]);
        comparer.Warnings.ShouldHaveSingleItem().ShouldContain("does not resolve within the document");
    }

    [Fact]
    public void Compare_InlineMethodInBase_UnresolvedMethodInHead_DoesNotReportRemovalOrAddition()
    {
        // Arrange
        var @base = With(Method("add"));
        var head = With("""{ "$ref": "https://example.com/methods.json#/add" }""", Method("sub"));
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var removed = comparer.Compare(@base, head);
        var removedWarnings = comparer.Warnings.ToList();
        var added = comparer.Compare(head, @base);

        // Assert
        removed.Summary().ShouldBe([("methods/sub", ChangeSeverity.NonBreaking)]);
        removedWarnings.ShouldContain(warning => warning.Contains("Method 'add' is not in the head document") && warning.Contains("not reported as removed"));
        added.Summary().ShouldBe([("methods/sub", ChangeSeverity.Breaking)]);
        comparer.Warnings.ShouldContain(warning => warning.Contains("Method 'add' is not in the base document") && warning.Contains("not reported as added"));
        comparer.UnresolvedReferences.ShouldHaveSingleItem().Document.ShouldBe("base");
    }

    [Fact]
    public void Compare_UnresolvedResultReference_WarnsInsteadOfReportingTheResultGone()
    {
        // Arrange
        var @base = With(Method("m", result: Result()));
        var head = With(Method("m", result: """{ "$ref": "results.json#/sum" }"""));
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(@base, head);

        // Assert
        changes.ShouldBeEmpty();
        comparer.UnresolvedReferences.ShouldBe([new UnresolvedReference("head", "methods/m/result", "results.json#/sum")]);
        comparer.Warnings.ShouldHaveSingleItem().ShouldContain("the result of method 'm' was not compared");
    }

    [Fact]
    public void Compare_UnresolvedErrorReference_WarnsInsteadOfReportingErrorsGone()
    {
        // Arrange
        var @base = With(Method("m", extra: """, "errors": [{ "code": 1, "message": "a" }]"""));
        var head = With(Method("m", extra: """, "errors": [{ "code": 1, "message": "a" }, { "$ref": "#/components/errors/missing" }]"""));
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(@base, head);

        // Assert
        changes.ShouldBeEmpty();
        comparer.UnresolvedReferences.ShouldBe([new UnresolvedReference("head", "methods/m/errors/1", "#/components/errors/missing")]);
        comparer.Warnings.ShouldHaveSingleItem().ShouldContain("the errors of method 'm' were not compared");
    }

    [Fact]
    public void Compare_ReferenceChains_AreFollowed_AndAChangeBehindOneIsBreaking()
    {
        // Arrange
        // The param points at an extension that points at the component; the error and the result go through
        // pointers outside components too.
        const string document = """
            { "openrpc": "1.4.0", "info": { "title": "T", "version": "1" },
              "x-refs": { "id": { "$ref": "#/components/contentDescriptors/id" }, "error": { "$ref": "#/x-error" } },
              "x-error": { "code": 7, "message": "m" },
              "x-result": { "name": "user", "schema": { "type": "object" } },
              "methods": [{ "name": "getUser", "params": [{ "$ref": "#/x-refs/id" }], "result": { "$ref": "#/x-result" }, "errors": [{ "$ref": "#/x-refs/error" }] }],
              "components": { "contentDescriptors": { "id": { "name": "id", "required": true, "schema": { "type": "SCHEMA" } } } } }
            """;
        var @base = Readers.OpenRpcStringReader.Read(document.Replace("SCHEMA", "string")).Document!;
        var head = Readers.OpenRpcStringReader.Read(document.Replace("SCHEMA", "integer")).Document!;
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var same = comparer.Compare(@base, @base);
        var changed = comparer.Compare(@base, head);

        // Assert
        same.ShouldBeEmpty();
        changed.Summary().ShouldBe([("methods/getUser/params/id/schema", ChangeSeverity.Breaking)]);
        comparer.UnresolvedReferences.ShouldBeEmpty();
        comparer.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public void Compare_CyclicReference_IsUnresolved()
    {
        // Arrange
        const string document = """
            { "openrpc": "1.4.0", "info": { "title": "T", "version": "1" },
              "x-a": { "$ref": "#/x-b" }, "x-b": { "$ref": "#/x-a" },
              "methods": [{ "name": "m", "params": [{ "$ref": "#/x-a" }] }] }
            """;
        var parsed = Readers.OpenRpcStringReader.Read(document).Document!;
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(parsed, parsed);

        // Assert
        changes.ShouldBeEmpty();
        comparer.UnresolvedReferences.Select(r => r.Path).ShouldBe(["methods/m/params/0", "methods/m/params/0"]);
    }

    [Fact]
    public void Compare_ExternalSchemaReference_IsUnresolved_ButLiteralValuesAreIgnored()
    {
        // Arrange
        var @base = With(Method("m", Param("a", """{ "$ref": "schemas.json#/Id" }"""), Result()));
        var head = With(Method("m", Param("a", """{ "$ref": "schemas.json#/Id" }"""), Result()));
        var literalValues = With(Method("m", Param("a", """{ "enum": [{ "$ref": "not-a-reference" }], "examples": [{ "$ref": "sample.json" }] }""")));
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(@base, head);
        var unresolved = comparer.UnresolvedReferences.ToList();
        comparer.Compare(literalValues, literalValues);

        // Assert
        changes.ShouldBeEmpty();
        unresolved.ShouldBe(
        [
            new UnresolvedReference("base", "methods/m/params/a/schema", "schemas.json#/Id"),
            new UnresolvedReference("head", "methods/m/params/a/schema", "schemas.json#/Id"),
        ]);
        comparer.UnresolvedReferences.ShouldBeEmpty();
    }

    [Fact]
    public void Compare_ExternalReferenceInComponentSchema_IsUnresolved()
    {
        // Arrange
        var document = WithComponents("""{ "schemas": { "User": { "type": "object", "properties": { "id": { "$ref": "ids.json" } } }, "Admin": { "allOf": [{ "$ref": "#/components/schemas/User" }, { "$ref": "roles.json" }] } } }""");
        var comparer = new OpenRpcDocumentComparer();

        // Act
        comparer.Compare(document, document);

        // Assert
        comparer.UnresolvedReferences.Select(r => (r.Document, r.Path)).ShouldBe(
        [
            ("base", "components/schemas/User/properties/id"), ("head", "components/schemas/User/properties/id"),
            ("base", "components/schemas/Admin/allOf/1"), ("base", "components/schemas/Admin/allOf/0/$ref/properties/id"),
            ("head", "components/schemas/Admin/allOf/1"), ("head", "components/schemas/Admin/allOf/0/$ref/properties/id"),
        ]);
    }

    [Theory]
    [InlineData("integer", true)]
    [InlineData("string", false)]
    public void Compare_RecursiveLocalSchemaTarget_ReportsAChangeOnlyWhenTheTargetChanges(string headType, bool changed)
    {
        // Arrange
        const string schema = """{ "$ref": "#/components/contentDescriptors/Id/schema" }""";
        const string components = """
            { "contentDescriptors": { "Id": { "name": "id", "schema": {
                "type": "object",
                "properties": {
                    "id": { "type": "SCHEMA_TYPE" },
                    "child": { "$ref": "#/components/contentDescriptors/Id/schema" }
                }
            } } } }
            """;
        var method = Method("m", Param("a", schema));
        var before = WithComponents(components.Replace("SCHEMA_TYPE", "string"), method);
        var after = WithComponents(components.Replace("SCHEMA_TYPE", headType), method);
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(before, after);

        // Assert
        comparer.UnresolvedReferences.ShouldBeEmpty();
        if (changed)
        {
            changes.Summary().ShouldBe([("methods/m/params/a/schema", ChangeSeverity.Breaking)]);
        }
        else
        {
            changes.ShouldBeEmpty();
        }
    }

    [Fact]
    public void Compare_ReferenceUnderSchemaId_UsesTheEnclosingResource()
    {
        // Arrange
        const string schema = """{ "$ref": "#/components/contentDescriptors/Id/schema/properties/value" }""";
        const string components = """
            { "contentDescriptors": { "Id": { "name": "id", "schema": {
                "$id": "id.json",
                "definitions": { "Value": SCHEMA },
                "properties": { "value": { "$ref": "#/definitions/Value" } }
            } } } }
            """;
        var method = Method("m", Param("a", schema));
        var before = WithComponents(components.Replace("SCHEMA", "true"), method);
        var after = WithComponents(components.Replace("SCHEMA", "false"), method);
        var comparer = new OpenRpcDocumentComparer();

        // Act
        var changes = comparer.Compare(before, after);

        // Assert
        comparer.UnresolvedReferences.ShouldBeEmpty();
        changes.Summary().ShouldBe([("methods/m/params/a/schema", ChangeSeverity.Breaking)]);
    }

    [Theory]
    [InlineData("#/components/schemas/Missing")]
    [InlineData("#unknown")]
    public void Compare_UnsupportedOrMissingLocalSchemaTarget_IsUnresolved(string reference)
    {
        // Arrange
        var schema = """{ "properties": { "examples": { "$ref": "REFERENCE" } } }""".Replace("REFERENCE", reference);
        var document = With(Method("m", Param("a", schema)));
        var comparer = new OpenRpcDocumentComparer();

        // Act
        comparer.Compare(document, document);

        // Assert
        comparer.UnresolvedReferences.ShouldBe(
        [
            new UnresolvedReference("base", "methods/m/params/a/schema/properties/examples", reference),
            new UnresolvedReference("head", "methods/m/params/a/schema/properties/examples", reference),
        ]);
    }

    [Fact]
    public void Compare_ThrowsForNullDocuments()
    {
        var document = With(Method("m"));
        var comparer = new OpenRpcDocumentComparer();
        Should.Throw<ArgumentNullException>(() => comparer.Compare(null!, document));
        Should.Throw<ArgumentNullException>(() => comparer.Compare(document, null!));
    }
}
