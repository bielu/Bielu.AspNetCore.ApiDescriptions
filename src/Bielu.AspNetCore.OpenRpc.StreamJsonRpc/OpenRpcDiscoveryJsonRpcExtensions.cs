using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Bielu.AspNetCore.OpenRpc.Extensions;
using StreamJsonRpc;

namespace Bielu.AspNetCore.OpenRpc.StreamJsonRpc;

/// <summary>Adds the OpenRPC service discovery method, <c>rpc.discover</c>, to a StreamJsonRpc connection.</summary>
public static class OpenRpcDiscoveryJsonRpcExtensions
{
    /// <summary>
    /// Adds <c>rpc.discover</c> to <paramref name="jsonRpc"/>, returning the OpenRPC document <c>MapOpenRpc()</c> serves.
    /// Call it before <see cref="JsonRpc.StartListening"/>.
    /// </summary>
    /// <param name="jsonRpc">The connection.</param>
    /// <param name="services">The application services the document is resolved from.</param>
    /// <param name="documentName">The name of the OpenRPC document describing this connection.</param>
    /// <returns>The connection, for chaining.</returns>
    /// <remarks>
    /// The document is returned as plain dictionaries, lists and values, which every StreamJsonRpc formatter
    /// (Newtonsoft.Json, System.Text.Json, MessagePack) writes as the document's own JSON structure. Numbers are kept
    /// exact where a .NET number type can hold them; a fraction that only <see cref="decimal"/> holds exactly is
    /// returned as one, which the MessagePack formatter writes as a string. A number beyond the range of
    /// <see cref="double"/>, such as <c>1e400</c>, or so close to zero that a double holds only zero, such as
    /// <c>1e-400</c>, is returned as its JSON text in a string, since no formatter can write it as a number.
    /// </remarks>
    /// <example>
    /// <code>
    /// var jsonRpc = new JsonRpc(new WebSocketMessageHandler(socket));
    /// jsonRpc.AddLocalRpcTarget(calculator);
    /// jsonRpc.AddOpenRpcDiscovery(app.Services);
    /// jsonRpc.StartListening();
    /// </code>
    /// </example>
    public static JsonRpc AddOpenRpcDiscovery(this JsonRpc jsonRpc, IServiceProvider services, string documentName = OpenRpcDefaults.DefaultDocumentName)
    {
        ArgumentNullException.ThrowIfNull(jsonRpc);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);

        jsonRpc.AddLocalRpcMethod(OpenRpcDiscoveryExtensions.DiscoverMethodName, new Func<CancellationToken, Task<object?>>(async cancellationToken =>
            ToPlainObject(await services.GetOpenRpcDiscoveryDocumentAsync(documentName, cancellationToken).ConfigureAwait(false))));

        return jsonRpc;
    }

    /// <summary>Converts a JSON tree to dictionaries, lists and primitive values with the same structure.</summary>
    internal static object? ToPlainObject(JsonNode? node) => node switch
    {
        JsonObject obj => obj.ToDictionary(property => property.Key, property => ToPlainObject(property.Value)),
        JsonArray array => array.Select(ToPlainObject).ToList(),
        JsonValue value => value.GetValueKind() switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when value.TryGetValue<long>(out var integer) => integer,
            JsonValueKind.Number when value.TryGetValue<ulong>(out var unsigned) => unsigned,
            JsonValueKind.Number => Fraction(value),
            JsonValueKind.String => value.GetValue<string>(),
            _ => null,
        },
        _ => null,
    };

    /// <summary>
    /// A non-integer number, or one beyond <see cref="ulong"/>: a <see cref="double"/> when that holds it exactly, as it
    /// does most fractions. Otherwise a <see cref="decimal"/> when that does, since every formatter but MessagePack
    /// writes one exactly; MessagePack writes it as a string, so it is only used where a double would change the value.
    /// A number beyond the range of a double is returned as its JSON text: as a double it would be infinite, which the
    /// System.Text.Json formatter refuses to write and the Newtonsoft.Json one writes as invalid JSON. So is a non-zero
    /// number that neither type holds as anything but zero, such as <c>1e-400</c>, rather than changing it to zero.
    /// </summary>
    private static object Fraction(JsonValue value)
    {
        var json = value.ToJsonString();
        var number = value.GetValue<double>();
        if (!double.IsFinite(number))
        {
            return json;
        }

        var text = Canonical(json);
        if (Canonical(number.ToString("R", CultureInfo.InvariantCulture)) == text)
        {
            return number;
        }

        if (value.TryGetValue<decimal>(out var exact) && Canonical(exact.ToString(CultureInfo.InvariantCulture)) == text)
        {
            return exact;
        }

        return number == 0 ? json : number;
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
