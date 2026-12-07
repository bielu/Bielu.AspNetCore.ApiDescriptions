using System.Text.Json;
using System.Text.Json.Serialization;

namespace Bielu.AspNetCore.OpenRpc.Tests;

/// <summary>The serializer options the document service uses by default: web defaults, numbers as numbers.</summary>
internal static class TestSerializerOptions
{
    public static JsonSerializerOptions Strict { get; } = new(JsonSerializerOptions.Web) { NumberHandling = JsonNumberHandling.Strict };
}
