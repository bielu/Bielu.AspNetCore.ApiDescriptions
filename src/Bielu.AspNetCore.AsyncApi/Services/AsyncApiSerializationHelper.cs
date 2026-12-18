// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Text.RegularExpressions;
using ByteBard.AsyncAPI;
using ByteBard.AsyncAPI.Models;
using ByteBard.AsyncAPI.Writers;

namespace Bielu.AspNetCore.AsyncApi.Services;

/// <summary>
/// Helper class for AsyncAPI document serialization.
/// Provides methods to serialize AsyncAPI documents with proper schema compliance.
/// </summary>
/// <remarks>
/// ByteBard writes the version its writer targets (<c>2.6.0</c> or <c>3.1.0</c>) whatever
/// <see cref="AsyncApiDocument.Asyncapi"/> says, so a document declaring an earlier minor version
/// (<see cref="AsyncApiOptions.SpecVersion"/>) gets that version written over ByteBard's. The version comes from the
/// caller, resolved by <see cref="DeclaredSpecVersion"/> from the same options that picked the writer, never from
/// the model: a transformer that changes <see cref="AsyncApiDocument.Asyncapi"/>, or a merged document carrying a
/// source's version, can't declare a version the writer doesn't write. ByteBard always writes <c>asyncapi</c> as the
/// document's first field; if it stops doing so, serialization fails rather than serving a document that declares
/// the wrong version.
/// </remarks>
internal static partial class AsyncApiSerializationHelper
{
    private const string V2WriterSpecVersion = "2.6.0";
    private const string V3WriterSpecVersion = "3.1.0";

    /// <summary>The version ByteBard's writer for <paramref name="version"/> declares.</summary>
    public static string WriterSpecVersion(AsyncApiVersion version) =>
        version == AsyncApiVersion.AsyncApi2_0 ? V2WriterSpecVersion : V3WriterSpecVersion;

    /// <summary>
    /// The version a document written by the <paramref name="writer"/> writer declares:
    /// <see cref="AsyncApiOptions.SpecVersion"/> when set, otherwise the writer's own version.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="AsyncApiOptions.SpecVersion"/> isn't a <c>major.minor.patch</c> version of the writer's major
    /// version, or is newer than the version the writer writes.
    /// </exception>
    public static string DeclaredSpecVersion(AsyncApiOptions options, AsyncApiVersion writer)
    {
        var writerVersion = WriterSpecVersion(writer);
        if (options.SpecVersion is not { } specVersion)
        {
            return writerVersion;
        }

        var declared = ParseVersion(specVersion);
        var written = ParseVersion(writerVersion)!.Value;
        if (declared is not { } version || version.Major != written.Major || version.CompareTo(written) > 0)
        {
            throw new InvalidOperationException(
                $"The AsyncAPI document '{options.DocumentName}' declares SpecVersion '{specVersion}', which isn't a " +
                $"major.minor.patch version of AsyncAPI {written.Major}.x no newer than {writerVersion}, the version " +
                $"its {nameof(AsyncApiOptions.AsyncApiVersion)} ({writer}) writes.");
        }

        return specVersion;
    }

    /// <summary>
    /// Serializes an AsyncAPI V2 document to JSON.
    /// </summary>
    /// <remarks>
    /// The output is ByteBard's, as for 3.x. It used to be parsed and written again with
    /// <see cref="System.Text.Json"/>'s default options, which minified it and escaped every non-ASCII character
    /// (and <c>+</c>, <c>&lt;</c>, <c>&gt;</c>) for no gain. ByteBard leaves an empty <c>channels</c> map out, though
    /// 2.x requires the field (and allows it to be empty), so a document without channels gets an empty one.
    /// ByteBard writes one send and one receive operation per channel, so a channel's operations with the same action
    /// are written as one, with every message (<see cref="AsyncApiV2ChannelOperations"/>).
    /// </remarks>
    /// <param name="document">The AsyncAPI document to serialize.</param>
    /// <param name="declaredVersion">
    /// The version to declare, from <see cref="DeclaredSpecVersion"/>; <see langword="null"/> declares the writer's.
    /// </param>
    /// <returns>JSON string representation of the document.</returns>
    public static string SerializeV2ToJson(AsyncApiDocument document, string? declaredVersion = null)
    {
        using var stringWriter = new StringWriter();
        var jsonWriter = new AsyncApiJsonWriter(stringWriter);
        AsyncApiV2ChannelOperations.ForV2(document).SerializeV2(jsonWriter);
        var serialized = DeclareJson(stringWriter.ToString(), V2WriterSpecVersion, declaredVersion);
        return HasChannels(document) ? serialized : AddEmptyJsonChannels(serialized);
    }

    /// <summary>
    /// Serializes an AsyncAPI V2 document to YAML.
    /// </summary>
    /// <remarks>Written like <see cref="SerializeV2ToJson"/>.</remarks>
    /// <param name="document">The AsyncAPI document to serialize.</param>
    /// <param name="declaredVersion">
    /// The version to declare, from <see cref="DeclaredSpecVersion"/>; <see langword="null"/> declares the writer's.
    /// </param>
    /// <returns>YAML string representation of the document.</returns>
    public static string SerializeV2ToYaml(AsyncApiDocument document, string? declaredVersion = null)
    {
        using var stringWriter = new StringWriter();
        var yamlWriter = new AsyncApiYamlWriter(stringWriter, null);
        AsyncApiV2ChannelOperations.ForV2(document).SerializeV2(yamlWriter);
        var serialized = DeclareYaml(stringWriter.ToString(), V2WriterSpecVersion, declaredVersion);
        return HasChannels(document) ? serialized : AddEmptyYamlChannels(serialized);
    }

    /// <summary>
    /// Serializes an AsyncAPI V3 document to JSON.
    /// Uses StringWriter to avoid streaming issues with IIS in-process mode
    /// where writing directly to the response PipeWriter can cause truncated output.
    /// </summary>
    /// <param name="document">The AsyncAPI document to serialize.</param>
    /// <param name="declaredVersion">
    /// The version to declare, from <see cref="DeclaredSpecVersion"/>; <see langword="null"/> declares the writer's.
    /// </param>
    /// <returns>JSON string representation of the document.</returns>
    public static string SerializeV3ToJson(AsyncApiDocument document, string? declaredVersion = null)
    {
        using var stringWriter = new StringWriter();
        var jsonWriter = new AsyncApiJsonWriter(stringWriter);
        document.SerializeV3(jsonWriter);
        return DeclareJson(stringWriter.ToString(), V3WriterSpecVersion, declaredVersion);
    }

    /// <summary>
    /// Serializes an AsyncAPI V3 document to YAML.
    /// Uses StringWriter to avoid streaming issues with IIS in-process mode
    /// where writing directly to the response PipeWriter can cause truncated output.
    /// </summary>
    /// <param name="document">The AsyncAPI document to serialize.</param>
    /// <param name="declaredVersion">
    /// The version to declare, from <see cref="DeclaredSpecVersion"/>; <see langword="null"/> declares the writer's.
    /// </param>
    /// <returns>YAML string representation of the document.</returns>
    public static string SerializeV3ToYaml(AsyncApiDocument document, string? declaredVersion = null)
    {
        using var stringWriter = new StringWriter();
        var yamlWriter = new AsyncApiYamlWriter(stringWriter, null);
        document.SerializeV3(yamlWriter);
        return DeclareYaml(stringWriter.ToString(), V3WriterSpecVersion, declaredVersion);
    }

    private static (int Major, int Minor, int Patch)? ParseVersion(string version)
    {
        var parts = version.Split('.');
        if (parts.Length != 3 || !parts.All(part => part.Length > 0 && part.All(char.IsAsciiDigit)))
        {
            return null;
        }

        return int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) &&
            int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor) &&
            int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var patch)
                ? (major, minor, patch)
                : null;
    }

    private static bool HasChannels(AsyncApiDocument document) => document.Channels is { Count: > 0 };

    private static string DeclareJson(string serialized, string written, string? declared) =>
        Declare(serialized, written, declared, JsonVersionField());

    private static string DeclareYaml(string serialized, string written, string? declared) =>
        Declare(serialized, written, declared, YamlVersionField());

    private static string Declare(string serialized, string written, string? declared, Regex versionField)
    {
        if (string.IsNullOrEmpty(declared) || declared == written)
        {
            return serialized;
        }

        var match = versionField.Match(serialized);
        if (!match.Success || match.Groups["version"].Value != written)
        {
            throw new InvalidOperationException(
                $"Cannot declare AsyncAPI {declared}: the serialized document doesn't start with the 'asyncapi: {written}' " +
                "field ByteBard writes.");
        }

        var version = match.Groups["version"];
        return string.Concat(serialized.AsSpan(0, version.Index), declared, serialized.AsSpan(version.Index + version.Length));
    }

    private static string AddEmptyJsonChannels(string serialized)
    {
        // The root object always has 'asyncapi' and 'info', so the new field follows a value.
        var end = serialized.LastIndexOf('}');
        var lastValue = serialized.AsSpan(0, end).TrimEnd().Length;
        return string.Concat(serialized.AsSpan(0, lastValue), ",\n  \"channels\": { }\n", serialized.AsSpan(end));
    }

    private static string AddEmptyYamlChannels(string serialized) =>
        serialized.EndsWith('\n') ? $"{serialized}channels: {{ }}\n" : $"{serialized}\nchannels: {{ }}\n";

    [GeneratedRegex("""\A\s*\{\s*"asyncapi"\s*:\s*"(?<version>[^"]*)" """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex JsonVersionField();

    [GeneratedRegex("""\A\s*asyncapi:[ \t]*(?<quote>['"]?)(?<version>[^'"\r\n]*)\k<quote>""")]
    private static partial Regex YamlVersionField();
}
