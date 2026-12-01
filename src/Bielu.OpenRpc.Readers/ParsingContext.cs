using Bielu.OpenRpc.Validation;

namespace Bielu.OpenRpc.Readers;

internal sealed class ParsingContext(OpenRpcReaderSettings settings, List<OpenRpcDiagnostic> diagnostics)
{
    public OpenRpcReaderSettings Settings { get; } = settings;

    public void Error(string path, string message) => diagnostics.Add(new OpenRpcDiagnostic(path, message));

    public void Warn(string path, string message) => diagnostics.Add(new OpenRpcDiagnostic(path, message, isWarning: true));
}
