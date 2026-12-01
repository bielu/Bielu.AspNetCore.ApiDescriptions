using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Bielu.AspNetCore.ApiDescriptions;
using Bielu.AspNetCore.OpenRpc.Services;
using Bielu.AspNetCore.OpenRpc.Transformers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace Bielu.AspNetCore.OpenRpc.Extensions;

/// <summary>OpenRPC methods for <see cref="IEndpointRouteBuilder"/>.</summary>
public static class OpenRpcEndpointRouteBuilderExtensions
{
    private const string JsonMediaType = "application/json";
    private const string YamlMediaType = "application/yaml";

    /// <summary>Serves the app's OpenRPC documents.</summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="pattern">
    /// The route, with a <c>{documentName}</c> parameter. Ending it in <c>.yaml</c> or <c>.yml</c> serves YAML; otherwise
    /// JSON is served. The specification itself only describes JSON, so prefer JSON for clients.
    /// </param>
    /// <returns>A builder to customize the endpoint further, for example with <c>.RequireAuthorization()</c>.</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2026",
        Justification = "The handler has two simple, non-generic parameters (HttpContext, string), whose reflection-based binding is trim-safe.")]
    [UnconditionalSuppressMessage("AOT", "IL3050",
        Justification = "The handler has two simple, non-generic parameters (HttpContext, string), whose binding needs no runtime code generation.")]
    public static IEndpointConventionBuilder MapOpenRpc(this IEndpointRouteBuilder endpoints,
        [StringSyntax("Route")] string pattern = OpenRpcDefaults.DefaultOpenRpcRoute)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        var format = UseYaml(pattern) ? OpenRpcDocumentFormat.Yaml : OpenRpcDocumentFormat.Json;
        return endpoints.MapGet(pattern,
                (HttpContext context, string documentName = OpenRpcDefaults.DefaultDocumentName) => HandleAsync(context, documentName, format))
            .WithMetadata(new ApiDescriptionDocumentMetadata(OpenRpcBuildTimeDocumentSource.DocumentKind,
                format == OpenRpcDocumentFormat.Yaml ? YamlMediaType : JsonMediaType))
            .ExcludeFromDescription();
    }

    private static async Task HandleAsync(HttpContext context, string documentName, OpenRpcDocumentFormat format)
    {
        var lowercasedDocumentName = documentName.ToLowerInvariant();
        if (context.RequestServices.GetKeyedService<IOpenRpcDocumentProvider>(lowercasedDocumentName) is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "text/plain;charset=utf-8";
            await context.Response.WriteAsync($"No OpenRPC document with the name '{lowercasedDocumentName}' was found.");
            return;
        }

        // Serialized into a buffer before any header is sent, so a failure becomes an error status, not a 200 with a broken body.
        string serialized;
        try
        {
            serialized = await OpenRpcDocumentSerializer.SerializeAsync(context.RequestServices, lowercasedDocumentName, format, context.RequestAborted);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            GetLogger(context).LogError(ex, "Failed to generate OpenRPC document '{DocumentName}'.", SanitizeLog(lowercasedDocumentName));
            await WriteProblemAsync(context, $"Failed to generate the OpenRPC document '{lowercasedDocumentName}'.");
            return;
        }

        if (string.IsNullOrWhiteSpace(serialized))
        {
            GetLogger(context).LogError("OpenRPC document '{DocumentName}' serialized to an empty document.", SanitizeLog(lowercasedDocumentName));
            await WriteProblemAsync(context, $"The OpenRPC document '{lowercasedDocumentName}' serialized to an empty document.");
            return;
        }

        var etag = $"\"{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(serialized)))}\"";
        context.Response.Headers.ETag = etag;
        if (IsNotModified(context.Request, etag))
        {
            context.Response.StatusCode = StatusCodes.Status304NotModified;
            return;
        }

        var payload = Encoding.UTF8.GetBytes(serialized);
        context.Response.ContentType = (format == OpenRpcDocumentFormat.Yaml ? YamlMediaType : JsonMediaType) + ";charset=utf-8";
        context.Response.ContentLength = payload.Length;
        await context.Response.Body.WriteAsync(payload, context.RequestAborted);
    }

    /// <summary>RFC 9110 If-None-Match: <c>*</c>, or any listed entity-tag matching under weak comparison.</summary>
    private static bool IsNotModified(HttpRequest request, string etag)
    {
        var ifNoneMatch = request.GetTypedHeaders().IfNoneMatch;
        if (ifNoneMatch is not { Count: > 0 } || !EntityTagHeaderValue.TryParse(etag, out var responseTag))
        {
            return false;
        }

        return ifNoneMatch.Any(candidate =>
            candidate.Tag.Equals(EntityTagHeaderValue.Any.Tag, StringComparison.Ordinal)
            || candidate.Tag.Equals(responseTag.Tag, StringComparison.Ordinal));
    }

    private static bool UseYaml(string pattern) =>
        pattern.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) || pattern.EndsWith(".yml", StringComparison.OrdinalIgnoreCase);

    private static string SanitizeLog(string value) => value.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

    private static ILogger GetLogger(HttpContext context) =>
        context.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Bielu.AspNetCore.OpenRpc")
        ?? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

    /// <summary>Writes an RFC 9457 problem response; only called before the response has started.</summary>
    private static async Task WriteProblemAsync(HttpContext context, string detail)
    {
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json;charset=utf-8";

        var problem = new JsonObject
        {
            ["type"] = "https://tools.ietf.org/html/rfc9110#section-15.6.1",
            ["title"] = "An error occurred while producing the OpenRPC document.",
            ["status"] = StatusCodes.Status500InternalServerError,
            ["detail"] = detail,
        };
        var payload = Encoding.UTF8.GetBytes(problem.ToJsonString());
        context.Response.ContentLength = payload.Length;
        await context.Response.Body.WriteAsync(payload, context.RequestAborted);
    }
}
