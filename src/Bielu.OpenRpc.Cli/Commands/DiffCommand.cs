using Bielu.Cli.Shared;
using Bielu.Cli.Shared.Diff;
using Bielu.OpenRpc.Readers;

namespace Bielu.OpenRpc.Cli.Commands;

/// <summary>The parsed arguments of <c>diff</c>.</summary>
internal sealed class DiffCommandContext
{
    /// <summary>The base (old) document.</summary>
    public string BasePath { get; set; } = string.Empty;

    /// <summary>The head (new) document.</summary>
    public string HeadPath { get; set; } = string.Empty;

    /// <summary>Whether breaking changes fail the run.</summary>
    public bool FailOnBreaking { get; set; }

    /// <summary>The output format: <c>text</c>, <c>json</c> or <c>markdown</c>.</summary>
    public string Format { get; set; } = "text";
}

/// <summary>Compares two OpenRPC documents and reports the changes a client would notice.</summary>
internal sealed class DiffCommandWorker
{
    private readonly DiffCommandContext _context;
    private readonly ICliLogger _logger;

    public DiffCommandWorker(DiffCommandContext context, Action<string> writeInfo, Action<string> writeWarning, Action<string> writeError)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(writeInfo);
        ArgumentNullException.ThrowIfNull(writeWarning);
        ArgumentNullException.ThrowIfNull(writeError);

        _context = context;
        _logger = new DelegatingCliLogger(writeInfo, writeWarning, writeError);
    }

    public int Process()
    {
        if (!TryRead(_context.BasePath, "Base", out var baseContent) || !TryRead(_context.HeadPath, "Head", out var headContent))
        {
            return CliExitCode.Failure;
        }

        var baseResult = OpenRpcStringReader.Read(baseContent);
        var headResult = OpenRpcStringReader.Read(headContent);
        if (baseResult.Document is null || headResult.Document is null)
        {
            _logger.Error("Unable to parse one or both documents.");
            return CliExitCode.Failure;
        }

        var changes = new OpenRpcDocumentComparer().Compare(baseResult.Document, headResult.Document);
        DiffReportWriter.Write(changes, _context.Format, "OpenRPC Diff Report", _logger);

        return _context.FailOnBreaking && DiffReportWriter.HasBreakingChanges(changes) ? CliExitCode.Failure : CliExitCode.Success;
    }

    private bool TryRead(string path, string which, out string content)
    {
        content = string.Empty;
        if (!File.Exists(path))
        {
            _logger.Error($"{which} file not found: {path}");
            return false;
        }

        try
        {
            content = File.ReadAllText(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Error($"Failed to read input: {ex.Message}");
            return false;
        }
    }
}
