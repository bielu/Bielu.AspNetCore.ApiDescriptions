using System.Text.Json.Nodes;
using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Writers;
using Bielu.Spec.Shared;
using Shouldly;
using Xunit;

namespace Bielu.OpenRpc.Tests;

public class OpenRpcWriterTests
{
    [Fact]
    public void JsonWriter_MinimalDocument_WritesRequiredFieldsOnly()
    {
        // Arrange
        var document = new OpenRpcDocument
        {
            OpenRpc = "1.4.1",
            Info = new OpenRpcInfo { Title = "Empty", Version = "0.1.0" },
            Methods = [],
        };

        // Act
        var json = OpenRpcJsonWriter.Write(document, indented: false);

        // Assert
        json.ShouldBe("""{"openrpc":"1.4.1","info":{"title":"Empty","version":"0.1.0"},"methods":[]}""");
    }

    [Fact]
    public void JsonWriter_Indented_WritesIndentedJson()
    {
        // Arrange
        var document = OpenRpcTestDocuments.Calculator();

        // Act
        var json = OpenRpcJsonWriter.Write(document);

        // Assert
        json.ShouldContain("\n  \"info\": {");
    }

    [Fact]
    public void JsonWriter_FullDocument_WritesEveryField()
    {
        // Arrange
        var document = OpenRpcTestDocuments.Petstore();

        // Act
        var root = JsonNode.Parse(OpenRpcJsonWriter.Write(document))!;

        // Assert
        root["$schema"]!.GetValue<string>().ShouldBe("https://meta.open-rpc.org/");
        root["x-generator"]!.GetValue<string>().ShouldBe("tests");
        root["info"]!["contact"]!["email"]!.GetValue<string>().ShouldBe("support@example.com");
        root["info"]!["license"]!["name"]!.GetValue<string>().ShouldBe("MIT");
        root["info"]!["termsOfService"]!.GetValue<string>().ShouldBe("https://example.com/terms");
        root["info"]!["x-audience"]!.GetValue<string>().ShouldBe("public");
        root["externalDocs"]!["url"]!.GetValue<string>().ShouldBe("https://example.com/docs");
        root["servers"]![0]!["variables"]!["port"]!["enum"]!.AsArray().Count.ShouldBe(2);
        root["servers"]![0]!["summary"]!.GetValue<string>().ShouldBe("Local server");

        var method = root["methods"]![0]!;
        method["paramStructure"]!.GetValue<string>().ShouldBe("by-name");
        method["tags"]![1]!["$ref"]!.GetValue<string>().ShouldBe("#/components/tags/store");
        method["params"]![0]!["$ref"]!.GetValue<string>().ShouldBe("#/components/contentDescriptors/limit");
        method["errors"]![0]!["data"]!["max"]!.GetValue<int>().ShouldBe(10);
        method["links"]![0]!["params"]!["id"]!.GetValue<string>().ShouldBe("$result[0].id");
        method["examples"]![0]!["result"]!["$ref"]!.GetValue<string>().ShouldBe("#/components/examples/pets");
        method["deprecated"]!.GetValue<bool>().ShouldBeFalse();
        method["x-rate-limit"]!.GetValue<int>().ShouldBe(5);
        method["externalDocs"]!["url"]!.GetValue<string>().ShouldBe("https://example.com/docs/list_pets");

        var components = root["components"]!;
        components["schemas"]!["Pet"]!["type"]!.GetValue<string>().ShouldBe("object");
        components["contentDescriptors"]!["limit"]!["required"]!.GetValue<bool>().ShouldBeFalse();
        components["errors"]!["NotFound"]!["code"]!.GetValue<int>().ShouldBe(404);
        components["links"]!["self"]!["method"]!.GetValue<string>().ShouldBe("list_pets");
        components["examples"]!["pets"]!["value"]!.AsArray().Count.ShouldBe(2);
        components["examplePairings"]!["empty"]!["params"]!.AsArray().ShouldBeEmpty();
        components["tags"]!["store"]!["description"]!.GetValue<string>().ShouldBe("Store operations.");
    }

    [Fact]
    public void JsonWriter_ExampleWithNullValue_WritesJsonNull()
    {
        // Arrange
        var example = new OpenRpcExample { Name = "nothing", Value = null };

        // Act
        var json = OpenRpcJsonWriter.Write(example, indented: false);

        // Assert
        json.ShouldBe("""{"name":"nothing","value":null}""");
    }

    [Fact]
    public void ToJsonNode_ReturnsCopyOfSchema()
    {
        // Arrange
        var schema = OpenRpcTestDocuments.IntegerSchema();
        var descriptor = new OpenRpcContentDescriptor { Name = "a", Schema = schema };

        // Act
        var node = descriptor.ToJsonNode();
        schema["type"] = "string";

        // Assert
        node["schema"]!["type"]!.GetValue<string>().ShouldBe("integer");
    }

    [Fact]
    public void YamlWriter_FullDocument_ReadsBackAsTheSameTree()
    {
        // Arrange
        var document = OpenRpcTestDocuments.Petstore();

        // Act
        var yaml = OpenRpcYamlWriter.Write(document);

        // Assert
        var readBack = YamlToJsonNodeConverter.Convert(new StringReader(yaml));
        readBack!.ToJsonString().ShouldBe(document.ToJsonNode().ToJsonString());
    }

    [Fact]
    public void JsonWriter_ThrowsForNullValue()
    {
        Should.Throw<ArgumentNullException>(() => OpenRpcJsonWriter.Write(null!));
    }

    [Fact]
    public void YamlWriter_ThrowsForNullValue()
    {
        Should.Throw<ArgumentNullException>(() => OpenRpcYamlWriter.Write(null!));
    }
}
