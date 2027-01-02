using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bielu.Arazzo.Expressions;

internal static class ArazzoJsonPointerHelper
{
    /// <summary>Evaluates an RFC 6901 pointer against <paramref name="root"/>; an absent or empty pointer means the whole value.</summary>
    public static JsonNode? Evaluate(string? pointer, JsonNode? root)
    {
        if (string.IsNullOrEmpty(pointer) || root is null)
        {
            return root;
        }

        // Malformed pointer syntax: spec §5.8.11.4.5 requires evaluation errors to fail, not throw.
        if (!TryParse(pointer, out var segments))
        {
            return null;
        }

        try
        {
            // JsonNode -> JsonElement via text round-trip rather than JsonSerializer.Deserialize<JsonElement>,
            // to avoid a reflection-based serializer call in an IsAotCompatible project.
            using var document = JsonDocument.Parse(root.ToJsonString());
            var current = document.RootElement;
            foreach (var segment in segments)
            {
                if (!TryStep(current, segment, out current))
                {
                    return null;
                }
            }

            return JsonNode.Parse(current.GetRawText());
        }
        catch (Exception)
        {
            // A value that cannot be written as JSON is an evaluation error too.
            return null;
        }
    }

    /// <summary>
    /// Splits an RFC 6901 pointer into its unescaped segments, or returns <see langword="false"/> when it is malformed:
    /// it is not empty and does not start with <c>/</c>, or has a <c>~</c> that is not part of <c>~0</c> or <c>~1</c>.
    /// </summary>
    public static bool TryParse(string pointer, [NotNullWhen(true)] out string[]? segments)
    {
        segments = null;
        if (pointer.Length == 0)
        {
            segments = [];
            return true;
        }

        if (pointer[0] != '/')
        {
            return false;
        }

        for (var i = pointer.IndexOf('~'); i >= 0; i = pointer.IndexOf('~', i + 1))
        {
            if (i + 1 >= pointer.Length || pointer[i + 1] is not ('0' or '1'))
            {
                return false;
            }
        }

        // ~1 before ~0, as RFC 6901 §4 requires, so that ~01 becomes ~1 and not /.
        segments = pointer[1..].Split('/');
        for (var i = 0; i < segments.Length; i++)
        {
            segments[i] = segments[i].Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
        }

        return true;
    }

    private static bool TryStep(JsonElement current, string segment, out JsonElement next)
    {
        next = default;
        switch (current.ValueKind)
        {
            case JsonValueKind.Object:
                return current.TryGetProperty(segment, out next);

            // RFC 6901 §4: digits only, without leading zeros. "-" names the element after the last, which never exists.
            case JsonValueKind.Array when (segment.Length == 1 || !segment.StartsWith('0'))
                                          && int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                                          && index < current.GetArrayLength():
                next = current[index];
                return true;

            default:
                return false;
        }
    }
}
