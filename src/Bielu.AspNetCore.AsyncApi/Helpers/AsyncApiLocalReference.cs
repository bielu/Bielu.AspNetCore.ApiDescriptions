namespace Bielu.AspNetCore.AsyncApi.Helpers;

/// <summary>
/// Reads local <c>$ref</c> values (<c>#/channels/orders</c>) as the JSON Pointers they are, so references that
/// spell the same key differently (<c>#/channels/%6Frders</c>, <c>~0</c>, <c>~1</c>) compare equal.
/// </summary>
internal static class AsyncApiLocalReference
{
    /// <summary>
    /// The decoded reference tokens of a local reference: the fragment is percent-decoded (RFC 3986), split on
    /// <c>/</c>, and each token unescaped (<c>~1</c> to <c>/</c>, then <c>~0</c> to <c>~</c>, RFC 6901).
    /// </summary>
    /// <returns>The tokens, or <see langword="null"/> when <paramref name="reference"/> is not a local JSON Pointer.</returns>
    public static string[]? Tokens(string? reference)
    {
        if (reference is null || !reference.StartsWith('#'))
        {
            return null;
        }

        var pointer = Uri.UnescapeDataString(reference[1..]);
        if (pointer.Length == 0)
        {
            return [];
        }

        return pointer[0] != '/'
            ? null
            : pointer[1..].Split('/').Select(token => token.Replace("~1", "/").Replace("~0", "~")).ToArray();
    }

    /// <summary>Reads <c>#/{section}/{key}</c>, for example a channel or server reference.</summary>
    public static bool TryGetKey(string? reference, string section, out string key)
    {
        if (Tokens(reference) is [var first, var second] && first == section)
        {
            key = second;
            return true;
        }

        key = string.Empty;
        return false;
    }

    /// <summary>Reads <c>#/channels/{channelKey}/messages/{messageKey}</c>.</summary>
    public static bool TryGetChannelMessage(string? reference, out string channelKey, out string messageKey)
    {
        if (Tokens(reference) is ["channels", var channel, "messages", var message])
        {
            channelKey = channel;
            messageKey = message;
            return true;
        }

        channelKey = string.Empty;
        messageKey = string.Empty;
        return false;
    }
}
