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
    public void Compare_ThrowsForNullDocuments()
    {
        var document = With(Method("m"));
        var comparer = new OpenRpcDocumentComparer();
        Should.Throw<ArgumentNullException>(() => comparer.Compare(null!, document));
        Should.Throw<ArgumentNullException>(() => comparer.Compare(document, null!));
    }
}
