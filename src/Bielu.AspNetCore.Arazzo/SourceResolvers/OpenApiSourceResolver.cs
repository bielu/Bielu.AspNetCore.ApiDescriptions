using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Bielu.Arazzo;
using Bielu.Arazzo.Models;
using Bielu.Arazzo.SourceResolvers;
using Microsoft.OpenApi;

namespace Bielu.AspNetCore.Arazzo.SourceResolvers;

/// <summary>
/// Resolves Arazzo <c>operationId</c>/<c>operationPath</c> references against a live <see cref="OpenApiDocument"/>.
/// Registered for <see cref="ArazzoSourceDescriptionType.OpenApi"/> sources by <c>AddArazzo</c>'s self-wiring.
/// </summary>
/// <remarks>
/// The document is resolved as the JSON it serializes to, with the same rules as
/// <see cref="OpenApiJsonSourceResolver"/>, so a reference resolves when it resolves in the served document. A
/// self-wired document is serialized at the OpenAPI version <c>AddOpenApi</c> serves it at; any other at the newest
/// version this build of <c>Microsoft.OpenApi</c> writes (3.2 on .NET 11, 3.1 on .NET 10). In OpenAPI 3.2 a
/// <c>QUERY</c> operation is <c>/paths/{path}/query</c> and another method such as <c>COPY</c> is
/// <c>/paths/{path}/additionalOperations/COPY</c>; earlier versions have no place for either. Operations under
/// <c>webhooks</c> and in callbacks count.
/// </remarks>
public sealed class OpenApiSourceResolver : ArazzoSourceResolver<OpenApiDocument>
{
    private static readonly OpenApiJsonSourceResolver JsonResolver = new();

    // The version AddOpenApi serves each self-wired document at, recorded by OpenApiSourceDocumentProvider.
    private static readonly ConditionalWeakTable<OpenApiDocument, StrongBox<OpenApiSpecVersion>> ServedVersions = new();

    /// <inheritdoc />
    public override string SourceType => ArazzoSourceDescriptionType.OpenApi.Value;

    /// <inheritdoc />
    public override bool TryResolveOperation(OpenApiDocument document, string operationId, out JsonNode? operation)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(operationId);

        return JsonResolver.TryResolveOperation(Serialize(document), operationId, out operation);
    }

    /// <summary>
    /// Resolves a JSON Pointer to an Operation Object, such as <c>/paths/~1orders/post</c> or, as
    /// <c>ArazzoStepBuilder.OperationPath</c> writes it for a method OpenAPI has no field for,
    /// <c>/paths/~1orders/additionalOperations/COPY</c>.
    /// </summary>
    public override bool TryResolveOperationPath(OpenApiDocument document, string jsonPointer, out JsonNode? operation)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(jsonPointer);

        return JsonResolver.TryResolveOperationPath(Serialize(document), jsonPointer, out operation);
    }

    /// <summary>Records the OpenAPI version <paramref name="document"/> is served at, to resolve it at that version.</summary>
    internal static void RecordServedVersion(OpenApiDocument document, OpenApiSpecVersion version) =>
        ServedVersions.AddOrUpdate(document, new StrongBox<OpenApiSpecVersion>(version));

    // Serialized on every lookup, so a document changed between lookups is never resolved as it was before.
    private static JsonNode Serialize(OpenApiDocument document)
    {
        using var stringWriter = new StringWriter();
        var writer = new OpenApiJsonWriter(stringWriter);
        var version = ServedVersions.TryGetValue(document, out var served) ? served.Value : NewestVersion;
        switch (version)
        {
            case OpenApiSpecVersion.OpenApi2_0:
                document.SerializeAsV2(writer);
                break;
            case OpenApiSpecVersion.OpenApi3_0:
                document.SerializeAsV3(writer);
                break;
#if NET11_0_OR_GREATER
            case OpenApiSpecVersion.OpenApi3_1:
                document.SerializeAsV31(writer);
                break;
            default:
                document.SerializeAsV32(writer);
                break;
#else
            default:
                document.SerializeAsV31(writer);
                break;
#endif
        }

        return JsonNode.Parse(stringWriter.ToString()) ?? new JsonObject();
    }

#if NET11_0_OR_GREATER
    private const OpenApiSpecVersion NewestVersion = OpenApiSpecVersion.OpenApi3_2;
#else
    private const OpenApiSpecVersion NewestVersion = OpenApiSpecVersion.OpenApi3_1;
#endif
}
