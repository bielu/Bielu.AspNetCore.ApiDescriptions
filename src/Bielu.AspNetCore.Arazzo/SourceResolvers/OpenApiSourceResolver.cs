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
/// <para>
/// A self-wired document is serialized once, when startup validation fetches it, and every step of that pass is
/// resolved against the same snapshot. Any other document is serialized on each lookup. An operation found is
/// returned as a copy, detached from the document it was found in.
/// </para>
/// </remarks>
public sealed class OpenApiSourceResolver : ArazzoSourceResolver<OpenApiDocument>
{
    private static readonly OpenApiJsonSourceResolver JsonResolver = new();

    // Each self-wired document as served, taken by OpenApiSourceDocumentProvider. Kept as long as the document is,
    // which is one validation pass: the provider fetches a fresh document for each.
    private static readonly ConditionalWeakTable<OpenApiDocument, JsonNode> ServedSnapshots = new();

    /// <inheritdoc />
    public override string SourceType => ArazzoSourceDescriptionType.OpenApi.Value;

    /// <inheritdoc />
    public override bool TryResolveOperation(OpenApiDocument document, string operationId, out JsonNode? operation)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(operationId);

        return Detached(JsonResolver.TryResolveOperation(JsonOf(document), operationId, out var found), found, out operation);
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

        return Detached(JsonResolver.TryResolveOperationPath(JsonOf(document), jsonPointer, out var found), found, out operation);
    }

    /// <summary>
    /// Takes the snapshot of <paramref name="document"/> as it is served at <paramref name="version"/>, which every
    /// later lookup in it resolves against.
    /// </summary>
    internal static void RecordServedDocument(OpenApiDocument document, OpenApiSpecVersion version) =>
        ServedSnapshots.AddOrUpdate(document, Serialize(document, version));

    private static JsonNode JsonOf(OpenApiDocument document) =>
        ServedSnapshots.TryGetValue(document, out var snapshot) ? snapshot : Serialize(document, NewestVersion);

    // A copy holds only the operation, where the node found would keep its whole document alive for as long as a
    // caller, such as a validation report, keeps the target.
    private static bool Detached(bool resolved, JsonNode? found, out JsonNode? operation)
    {
        operation = resolved ? found?.DeepClone() : null;
        return resolved;
    }

    private static JsonNode Serialize(OpenApiDocument document, OpenApiSpecVersion version)
    {
        using var stringWriter = new StringWriter();
        var writer = new OpenApiJsonWriter(stringWriter);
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
