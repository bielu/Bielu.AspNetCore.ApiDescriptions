using System.Globalization;

namespace Bielu.OpenRpc;

/// <summary>
/// The OpenRPC Specification version a document declares in its <c>openrpc</c> field. The major and minor
/// versions set the feature set and tooling does not consider the patch version, so only major.minor is modeled.
/// </summary>
public enum OpenRpcVersion
{
    /// <summary>OpenRPC 1.0.x.</summary>
    V1_0,

    /// <summary>OpenRPC 1.1.x.</summary>
    V1_1,

    /// <summary>OpenRPC 1.2.x.</summary>
    V1_2,

    /// <summary>OpenRPC 1.3.x.</summary>
    V1_3,

    /// <summary>OpenRPC 1.4.x.</summary>
    V1_4,
}

/// <summary>Conversions between <see cref="OpenRpcVersion"/> and the strings used in a document's <c>openrpc</c> field.</summary>
public static class OpenRpcVersionExtensions
{
    /// <summary>The newest version this library implements.</summary>
    public const OpenRpcVersion Latest = OpenRpcVersion.V1_4;

    /// <summary>Returns the version string a document declares for <paramref name="version"/>, for example <c>1.4.0</c>.</summary>
    /// <param name="version">The version to convert.</param>
    /// <returns>The <c>major.minor.0</c> string of that version; tooling does not consider the patch version.</returns>
    public static string ToVersionString(this OpenRpcVersion version) =>
        version is >= OpenRpcVersion.V1_0 and <= Latest
            ? string.Create(CultureInfo.InvariantCulture, $"1.{(int)version}.0")
            : throw new ArgumentOutOfRangeException(nameof(version), version, null);

    /// <summary>
    /// Parses a document's <c>openrpc</c> field. Accepts <c>1.&lt;minor&gt;.&lt;patch&gt;</c> for a minor version
    /// this library implements, with a numeric patch; anything else, including <c>1.10.0</c> or <c>1.4</c>, is rejected.
    /// </summary>
    /// <param name="value">The version string to parse.</param>
    /// <param name="version">The parsed version when parsing succeeds; otherwise the default value.</param>
    /// <returns><see langword="true"/> if <paramref name="value"/> is a well-formed version this library implements.</returns>
    public static bool TryParse(string? value, out OpenRpcVersion version)
    {
        version = default;

        if (!TryParseParts(value, out var major, out var minor) || major != 1 || minor > (int)Latest)
        {
            return false;
        }

        version = (OpenRpcVersion)minor;
        return true;
    }

    /// <summary>Whether <paramref name="value"/> is shaped like a semantic version, <c>major.minor.patch</c>, whatever its numbers.</summary>
    internal static bool IsWellFormed(string? value) => TrySplit(value, out _);

    private static bool TryParseParts(string? value, out int major, out int minor)
    {
        major = minor = 0;

        // The patch is checked for shape only: tooling ignores its value, so it may exceed any integer type.
        return TrySplit(value, out var parts)
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out major)
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor);
    }

    private static bool TrySplit(string? value, out string[] parts)
    {
        parts = value?.Split('.') ?? [];
        return parts.Length == 3 && parts.All(IsNumericIdentifier);
    }

    /// <summary>A SemVer numeric identifier: ASCII digits, with no leading zero unless it is <c>0</c> itself.</summary>
    private static bool IsNumericIdentifier(string part) =>
        part.Length > 0 && part.All(char.IsAsciiDigit) && (part.Length == 1 || part[0] != '0');
}
