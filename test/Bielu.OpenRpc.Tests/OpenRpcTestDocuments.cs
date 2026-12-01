using System.Text.Json.Nodes;
using Bielu.OpenRpc.Models;

namespace Bielu.OpenRpc.Tests;

/// <summary>Documents shared by the tests.</summary>
internal static class OpenRpcTestDocuments
{
    public static JsonObject IntegerSchema() => new() { ["type"] = "integer" };

    public static OpenRpcContentDescriptor Param(string name, bool? required = true) =>
        new() { Name = name, Required = required, Schema = IntegerSchema() };

    /// <summary>A small valid document with one method.</summary>
    public static OpenRpcDocument Calculator(params OpenRpcMethod[] extraMethods) => new()
    {
        OpenRpc = "1.4.1",
        Info = new OpenRpcInfo { Title = "Calculator", Version = "1.0.0" },
        Methods =
        [
            new OpenRpcMethod
            {
                Name = "add",
                Params = [Param("a"), Param("b")],
                Result = new OpenRpcContentDescriptor { Name = "sum", Schema = IntegerSchema() },
            },
            .. extraMethods.Select(method => (OpenRpcReferenceable<OpenRpcMethod>)method),
        ],
    };

    /// <summary>A document using every object of the specification, with references into its components.</summary>
    public static OpenRpcDocument Petstore() => new()
    {
        Schema = "https://meta.open-rpc.org/",
        OpenRpc = "1.4.1",
        Info = new OpenRpcInfo
        {
            Title = "Petstore",
            Description = "A sample API.",
            TermsOfService = "https://example.com/terms",
            Version = "1.0.0",
            Contact = new OpenRpcContact { Name = "Support", Email = "support@example.com", Url = "https://example.com" },
            License = new OpenRpcLicense { Name = "MIT", Url = "https://opensource.org/licenses/MIT" },
            Extensions = new Dictionary<string, JsonNode?> { ["x-audience"] = "public" },
        },
        ExternalDocs = new OpenRpcExternalDocs { Description = "Guide", Url = "https://example.com/docs" },
        Servers =
        [
            new OpenRpcServer
            {
                Url = "ws://{host}:{port}",
                Name = "local",
                Summary = "Local server",
                Description = "Runs next to the app.",
                Variables = new Dictionary<string, OpenRpcServerVariable>
                {
                    ["host"] = new() { Default = "localhost" },
                    ["port"] = new() { Default = "8545", Enum = ["8545", "8546"], Description = "The port." },
                },
            },
        ],
        Methods =
        [
            new OpenRpcMethod
            {
                Name = "list_pets",
                Summary = "List pets",
                Description = "Returns every pet.",
                Tags = [new OpenRpcTag { Name = "pets" }, OpenRpcReference.ToComponent("tags", "store")],
                ParamStructure = OpenRpcParamStructure.ByName,
                Params = [OpenRpcReference.ToComponent("contentDescriptors", "limit")],
                Result = new OpenRpcContentDescriptor
                {
                    Name = "pets",
                    Schema = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["$ref"] = "#/components/schemas/Pet" } },
                },
                Errors = [new OpenRpcError { Code = 100, Message = "Too many pets.", Data = new JsonObject { ["max"] = 10 } }, OpenRpcReference.ToComponent("errors", "NotFound")],
                Links = [new OpenRpcLink { Name = "get", Method = "get_pet", Params = new Dictionary<string, JsonNode?> { ["id"] = "$result[0].id" } }],
                Examples =
                [
                    new OpenRpcExamplePairing
                    {
                        Name = "two pets",
                        Description = "Lists two pets.",
                        Params = [new OpenRpcExample { Name = "limit", Value = 2 }],
                        Result = OpenRpcReference.ToComponent("examples", "pets"),
                    },
                ],
                Deprecated = false,
                Servers = [new OpenRpcServer { Url = "https://pets.example.com" }],
                ExternalDocs = new OpenRpcExternalDocs { Url = "https://example.com/docs/list_pets" },
                Extensions = new Dictionary<string, JsonNode?> { ["x-rate-limit"] = 5 },
            },
            new OpenRpcMethod
            {
                Name = "get_pet",
                Params = [Param("id")],
                Result = new OpenRpcContentDescriptor { Name = "pet", Schema = new JsonObject { ["$ref"] = "#/components/schemas/Pet" } },
            },
        ],
        Components = new OpenRpcComponents
        {
            Schemas = new Dictionary<string, JsonNode?>
            {
                ["Pet"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject { ["id"] = IntegerSchema() } },
            },
            ContentDescriptors = new Dictionary<string, OpenRpcContentDescriptor> { ["limit"] = Param("limit", required: false) },
            Errors = new Dictionary<string, OpenRpcError> { ["NotFound"] = new() { Code = 404, Message = "Not found." } },
            Links = new Dictionary<string, OpenRpcLink> { ["self"] = new() { Name = "self", Method = "list_pets" } },
            Examples = new Dictionary<string, OpenRpcExample> { ["pets"] = new() { Name = "pets", Value = new JsonArray(new JsonObject { ["id"] = 1 }, new JsonObject { ["id"] = 2 }) } },
            ExamplePairings = new Dictionary<string, OpenRpcExamplePairing> { ["empty"] = new() { Name = "empty", Params = [] } },
            Tags = new Dictionary<string, OpenRpcTag> { ["store"] = new() { Name = "store", Description = "Store operations." } },
        },
        Extensions = new Dictionary<string, JsonNode?> { ["x-generator"] = "tests" },
    };
}
