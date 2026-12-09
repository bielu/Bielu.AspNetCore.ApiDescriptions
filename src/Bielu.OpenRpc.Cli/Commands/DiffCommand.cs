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

        // A document read with errors is only partly there (a malformed field is left at its default), so comparing it
        // could hide a change. Both must read cleanly; warnings do not stop the comparison.
        var baseReadable = IsReadable(baseResult, _context.BasePath);
        var headReadable = IsReadable(headResult, _context.HeadPath);
        if (!baseReadable || !headReadable)
        {
            return CliExitCode.Failure;
        }

        var comparer = new OpenRpcDocumentComparer();
        var changes = comparer.Compare(baseResult.Document!, headResult.Document!);
        foreach (var warning in comparer.Warnings)
        {
            _logger.Warning(warning);
        }

        DiffReportWriter.Write(changes, _context.Format, "OpenRPC Diff Report", _logger);

        return _context.FailOnBreaking && DiffReportWriter.HasBreakingChanges(changes) ? CliExitCode.Failure : CliExitCode.Success;
    }

    private bool IsReadable(OpenRpcReadResult result, string path)
    {
        if (result.Document is not null && !result.HasErrors)
        {
            return true;
        }

        foreach (var error in result.Diagnostics.Where(d => !d.IsWarning))
        {
            _logger.Error($"{path}: {error.Path}: {error.Message}");
        }

        _logger.Error($"{path} is not a readable OpenRPC document, so the documents were not compared.");
        return false;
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
