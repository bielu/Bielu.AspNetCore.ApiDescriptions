namespace Bielu.OpenRpc.Validation;

/// <summary>A validation finding, located by a JSON Pointer from the document root, for example <c>/methods/2/params/0</c>.</summary>
public sealed record OpenRpcDiagnostic
{
    /// <summary>Creates a diagnostic.</summary>
    /// <param name="path">Where in the document the finding is.</param>
    /// <param name="message">A human-readable description of the finding.</param>
    /// <param name="isWarning">Whether the finding is advisory rather than a violation of the specification.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="message"/> is <see langword="null"/>.</exception>
    public OpenRpcDiagnostic(string path, string message, bool isWarning = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(message);

        Path = path;
        Message = message;
        IsWarning = isWarning;
    }

    /// <summary>Where in the document the finding is.</summary>
    public string Path { get; init; }

    /// <summary>A human-readable description of the finding.</summary>
    public string Message { get; init; }

    /// <summary>Whether the finding is advisory rather than a violation of the specification.</summary>
    public bool IsWarning { get; init; }

    /// <inheritdoc />
    public override string ToString() => $"{(IsWarning ? "warning" : "error")} at {Path}: {Message}";
}
