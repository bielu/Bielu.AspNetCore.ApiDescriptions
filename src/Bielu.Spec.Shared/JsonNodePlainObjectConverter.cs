using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bielu.Spec.Shared;

/// <summary>Which .NET type <see cref="JsonNodePlainObjectConverter"/> tries first for a number that is not an integer.</summary>
public enum JsonFractionPreference
{
    /// <summary>
    /// <see cref="decimal"/> first, then <see cref="double"/>. A decimal keeps the number as written, trailing zeros
    /// included, so <c>3.0</c> stays <c>3.0</c> rather than becoming <c>3</c>.
    /// </summary>
    Decimal,

    /// <summary>
    /// <see cref="double"/> first, then <see cref="decimal"/>. For writers that handle decimals differently, such as
    /// MessagePack, which writes one as a string.
    /// </summary>
    Double,
}

/// <summary>
/// Converts a <see cref="JsonNode"/> tree to dictionaries, lists and primitive values with the same structure, for
/// serializers that take plain .NET objects (YamlDotNet, the StreamJsonRpc formatters).
/// </summary>
/// <remarks>
/// <para>
/// Values are classified by their JSON kind and read back from their JSON text, not probed with <c>TryGetValue</c>: a
/// value created in memory (<c>JsonValue.Create(42)</c>, or <c>obj["x"] = 42</c>) only answers <c>TryGetValue</c>
/// for the exact type it wraps, so an <see cref="int"/> would not read as a <see cref="long"/>.
/// </para>
/// <para>
/// Numbers are kept exact where a .NET number type can hold them: an integer becomes a <see cref="long"/> or
/// <see cref="ulong"/>, and any other number the first of <see cref="decimal"/> and <see cref="double"/>, in the order
/// <see cref="JsonFractionPreference"/> gives, that holds it exactly. A number neither holds exactly becomes the
/// nearest value of the preferred type (a decimal keeps 28 significant digits, a double about 17), unless that would
/// be infinite (<c>1e400</c>) or zero (<c>1e-400</c>); then it is returned as its JSON text in a string, since no
/// serializer can write it as a number.
/// </para>
/// </remarks>
public static class JsonNodePlainObjectConverter
{
    /// <summary>Converts <paramref name="node"/> to dictionaries, lists and primitive values.</summary>
    /// <param name="node">The tree to convert.</param>
    /// <param name="fractions">Which type to try first for a number that is not an integer.</param>
    /// <returns>
    /// A <see cref="Dictionary{TKey, TValue}"/> of <see cref="string"/> to <see cref="object"/> for an object, a
    /// <see cref="List{T}"/> of <see cref="object"/> for an array, or a <see cref="bool"/>, number,
    /// <see cref="string"/> or <see langword="null"/> for a value.
    /// </returns>
    public static object? ToPlainObject(JsonNode? node, JsonFractionPreference fractions = JsonFractionPreference.Decimal) => node switch
    {
        null => null,
        JsonObject obj => obj.ToDictionary(property => property.Key, property => ToPlainObject(property.Value, fractions)),
        JsonArray array => array.Select(item => ToPlainObject(item, fractions)).ToList(),
        JsonValue value => ToScalar(value, fractions),
        _ => node.ToJsonString(),
    };

    private static object? ToScalar(JsonValue value, JsonFractionPreference fractions) => value.GetValueKind() switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        JsonValueKind.Number => ToNumber(value.ToJsonString(), fractions),
        // A value wrapping another type that serializes as a string (a Guid, a DateTime) does not answer
        // TryGetValue<string>, so it is read back from its JSON text instead.
        JsonValueKind.String => value.TryGetValue<string>(out var text)
            ? text
            : JsonNode.Parse(value.ToJsonString())!.GetValue<string>(),
        _ => value.ToJsonString(),
    };

    /// <summary>The narrowest exact .NET number for a JSON number's text; see the class remarks.</summary>
    internal static object ToNumber(string json, JsonFractionPreference fractions)
    {
        if (long.TryParse(json, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var integer))
        {
            return integer;
        }

        if (ulong.TryParse(json, NumberStyles.None, CultureInfo.InvariantCulture, out var unsigned))
        {
            return unsigned;
        }

        var text = Canonical(json);
        double.TryParse(json, NumberStyles.Float, CultureInfo.InvariantCulture, out var floating);
        var exactDouble = double.IsFinite(floating) && Canonical(floating.ToString("R", CultureInfo.InvariantCulture)) == text;
        var isDecimal = decimal.TryParse(json, NumberStyles.Float, CultureInfo.InvariantCulture, out var @decimal);
        var exactDecimal = isDecimal && Canonical(@decimal.ToString(CultureInfo.InvariantCulture)) == text;

        return (fractions, exactDouble, exactDecimal) switch
        {
            (JsonFractionPreference.Decimal, _, true) => @decimal,
            (_, true, _) => floating,
            (_, _, true) => @decimal,
            // A rounded decimal is only kept when it is not zero: 1e-400 parses as a decimal zero.
            (JsonFractionPreference.Decimal, _, _) when isDecimal && @decimal != 0 => @decimal,
            _ when double.IsFinite(floating) && floating != 0 => floating,
            _ => json,
        };
    }

    /// <summary>
    /// A number's sign, significant digits and power of ten, so equal numbers written differently compare equal. The
    /// power is a <see cref="BigInteger"/>, since JSON puts no limit on an exponent: <c>1e-2147483649</c> is valid.
    /// </summary>
    private static (bool Negative, string Digits, BigInteger Exponent) Canonical(string number)
    {
        var negative = number.StartsWith('-');
        var text = number.TrimStart('-', '+');
        var exponent = BigInteger.Zero;
        var e = text.IndexOfAny(['e', 'E']);
        if (e >= 0)
        {
            exponent = BigInteger.Parse(text[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            text = text[..e];
        }

        var dot = text.IndexOf('.', StringComparison.Ordinal);
        if (dot >= 0)
        {
            exponent -= text.Length - dot - 1;
            text = text.Remove(dot, 1);
        }

        text = text.TrimStart('0');
        var digits = text.TrimEnd('0');
        return digits.Length == 0 ? (false, "0", BigInteger.Zero) : (negative, digits, exponent + text.Length - digits.Length);
    }
}
