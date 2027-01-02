using System.Text.Json.Nodes;
using Bielu.Arazzo.Models;
using Bielu.Arazzo.Validation;
using Shouldly;
using Xunit;

namespace Bielu.Arazzo.Tests;

public class JsonSchemaShapeValidatorTests
{
    [Theory]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("""{"type":["string","null"],"format":"email","minLength":1.0,"maxLength":20,"pattern":"^a"}""")]
    [InlineData("""{"properties":{"a":true,"b":{"$ref":"#/$defs/b"}},"required":["a"],"$defs":{"b":{}}}""")]
    [InlineData("""{"patternProperties":{"^x-":{}},"additionalProperties":false,"propertyNames":{"pattern":"a"}}""")]
    [InlineData("""{"prefixItems":[{}],"items":false,"contains":{},"minContains":0,"uniqueItems":true}""")]
    [InlineData("""{"allOf":[{}],"anyOf":[true],"oneOf":[{}],"not":{},"if":{},"then":{},"else":{}}""")]
    [InlineData("""{"dependentRequired":{"a":["b"]},"dependentSchemas":{"a":{}},"dependencies":{"a":["b"],"b":{}}}""")]
    [InlineData("""{"minimum":-1.5,"exclusiveMaximum":10,"multipleOf":0.5,"default":null,"const":5,"enum":[1,null]}""")]
    [InlineData("""{"$id":"https://example.com/a#","$anchor":"a_1","$comment":"c","deprecated":true,"examples":[1]}""")]
    [InlineData("""{"$schema":"https://json-schema.org/draft/2020-12/schema","type":"object"}""")]
    [InlineData("""{"$schema":"http://json-schema.org/draft-07/schema#","$id":"#a","items":[{}],"additionalItems":false}""")]
    [InlineData("""{"$schema":"http://json-schema.org/draft-04/schema#","minimum":1,"exclusiveMinimum":true}""")]
    [InlineData("""{"$schema":"https://example.com/dialect","type":5}""")]
    [InlineData("""{"x-custom":5,"nullable":true}""")]
    [InlineData("""{"$schema":"https://json-schema.org/draft/2019-09/schema","$anchor":"a:b","exclusiveMinimum":1,"items":[{}]}""")]
    [InlineData("""{"$schema":"http://json-schema.org/draft-07/schema#","$anchor":"1 bad","$dynamicAnchor":5}""")]
    [InlineData("""{"$anchor":"_a","$dynamicAnchor":"_b"}""")]
    public void FindProblem_WellFormedSchema_ReturnsNull(string schema)
        => JsonSchemaShapeValidator.FindProblem(JsonNode.Parse(schema)).ShouldBeNull();

    [Theory]
    [InlineData("null", "must be an object or a boolean")]
    [InlineData("5", "must be an object or a boolean")]
    [InlineData("""{"type":"banana"}""", "'/type' 'banana'")]
    [InlineData("""{"type":5}""", "'/type'")]
    [InlineData("""{"type":["string",5]}""", "'/type'")]
    [InlineData("""{"type":["string","banana"]}""", "'/type' 'banana'")]
    [InlineData("""{"properties":[]}""", "'/properties'")]
    [InlineData("""{"properties":{"a/b":{"type":"nope"}}}""", "'/properties/a~1b/type'")]
    [InlineData("""{"properties":{"a":null}}""", "'/properties/a'")]
    [InlineData("""{"patternProperties":{"[":{}}}""", "regular expression")]
    [InlineData("""{"pattern":"["}""", "regular expression")]
    [InlineData("""{"pattern":5}""", "'/pattern'")]
    [InlineData("""{"items":[{}]}""", "'/items'")]
    [InlineData("""{"prefixItems":{}}""", "'/prefixItems'")]
    [InlineData("""{"required":"a"}""", "'/required'")]
    [InlineData("""{"required":[1]}""", "'/required'")]
    [InlineData("""{"minLength":-1}""", "'/minLength'")]
    [InlineData("""{"minLength":1.5}""", "'/minLength'")]
    [InlineData("""{"minLength":"1"}""", "'/minLength'")]
    [InlineData("""{"exclusiveMinimum":true}""", "'/exclusiveMinimum'")]
    [InlineData("""{"uniqueItems":"yes"}""", "'/uniqueItems'")]
    [InlineData("""{"enum":5}""", "'/enum'")]
    [InlineData("""{"allOf":[]}""", "'/allOf'")]
    [InlineData("""{"allOf":{}}""", "'/allOf'")]
    [InlineData("""{"oneOf":[{},5]}""", "'/oneOf/1'")]
    [InlineData("""{"not":5}""", "'/not'")]
    [InlineData("""{"title":5}""", "'/title'")]
    [InlineData("""{"$ref":5}""", "'/$ref'")]
    [InlineData("""{"$id":"#a"}""", "'/$id'")]
    [InlineData("""{"$anchor":"1 bad"}""", "'/$anchor'")]
    [InlineData("""{"$schema":5}""", "'/$schema'")]
    [InlineData("""{"$defs":{"a":5}}""", "'/$defs/a'")]
    [InlineData("""{"dependentRequired":{"a":"b"}}""", "'/dependentRequired/a'")]
    [InlineData("""{"dependencies":{"a":5}}""", "'/dependencies/a'")]
    [InlineData("""{"$schema":"http://json-schema.org/draft-07/schema#","items":[5]}""", "'/items/0'")]
    [InlineData("""{"$anchor":"a:b"}""", "'/$anchor'")]
    [InlineData("""{"$schema":"https://json-schema.org/draft/2019-09/schema","$anchor":"_a"}""", "'/$anchor'")]
    [InlineData("""{"$schema":"https://json-schema.org/draft/2019-09/schema","exclusiveMinimum":true}""", "'/exclusiveMinimum'")]
    [InlineData("""{"$schema":"http://json-schema.org/draft-07/schema#","exclusiveMaximum":true}""", "'/exclusiveMaximum'")]
    [InlineData("""{"$schema":"http://json-schema.org/draft-06/schema#","exclusiveMinimum":true}""", "'/exclusiveMinimum'")]
    [InlineData("""{"$schema":"http://json-schema.org/draft-04/schema#","exclusiveMinimum":1}""", "'/exclusiveMinimum'")]
    public void FindProblem_MalformedSchema_SaysWhere(string schema, string expected)
        => JsonSchemaShapeValidator.FindProblem(JsonNode.Parse(schema)).ShouldNotBeNull().ShouldContain(expected);

    [Fact]
    public void FindProblem_SchemaBuiltInCode_ReadsItsValues()
    {
        // Arrange
        var valid = new JsonObject { ["type"] = "string", ["minLength"] = 1, ["deprecated"] = true };
        var invalid = new JsonObject { ["minLength"] = -1 };

        // Act & Assert
        JsonSchemaShapeValidator.FindProblem(valid).ShouldBeNull();
        JsonSchemaShapeValidator.FindProblem(invalid).ShouldNotBeNull();
    }

    [Fact]
    public void Validate_InputsWithAnIdValidatedTwice_ReturnsNoSchemaError()
    {
        // Arrange
        var document = DocumentWithInputs(JsonNode.Parse("""{"$id":"https://example.com/validated-twice","type":"object"}"""));

        // Act
        ArazzoValidator.Validate(document);
        var errors = ArazzoValidator.Validate(document);

        // Assert
        errors.ShouldNotContain(e => e.Message.Contains("valid JSON Schema"));
    }

    [Fact]
    public void Validate_InputsBuiltFromDotNetValues_ChecksTheJsonTheyAreWrittenAs()
    {
        // Arrange
        var document = DocumentWithInputs(new JsonObject
        {
            ["$id"] = JsonValue.Create(new Uri("https://example.com/schema")),
            ["required"] = JsonValue.Create(new[] { "name" }),
            ["properties"] = JsonValue.Create(new Dictionary<string, object> { ["name"] = new { type = "string" } }),
        });

        // Act
        var errors = ArazzoValidator.Validate(document);

        // Assert
        errors.ShouldNotContain(e => e.Message.Contains("valid JSON Schema"));
    }

    [Fact]
    public void Validate_InputsThatCannotBeWrittenAsJson_ReturnsAnError()
    {
        // Arrange
        var document = DocumentWithInputs(new JsonObject { ["minLength"] = double.NaN });

        // Act
        var errors = ArazzoValidator.Validate(document);

        // Assert
        errors.ShouldContain(e => e.Message.Contains("valid JSON Schema"));
    }

    private static ArazzoDocument DocumentWithInputs(JsonNode? inputs) => new()
    {
        Arazzo = "1.0.1",
        Info = new ArazzoInfo { Title = "t", Version = "1" },
        SourceDescriptions = [new ArazzoSourceDescription { Name = "a", Url = "https://example.com/a.json" }],
        Workflows =
        [
            new ArazzoWorkflow
            {
                WorkflowId = "w",
                Steps = [new ArazzoStep { StepId = "s", OperationId = "op" }],
                Inputs = inputs,
            },
        ],
    };
}
