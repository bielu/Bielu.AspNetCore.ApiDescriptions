using Bielu.Cli.Shared;
using Bielu.Cli.Shared.Diagnostics;
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Validation;

namespace Bielu.OpenRpc.Cli.Commands;

/// <summary>The parsed arguments of <c>validate</c>.</summary>
internal sealed class ValidateCommandContext
{
    /// <summary>The documents (paths or globs) to validate.</summary>
    public List<string> Files { get; } = [];

    /// <summary>Whether warnings fail the run too.</summary>
    public bool Strict { get; set; }

    /// <summary>The output format: <c>text</c> or <c>json</c>.</summary>
    public string Format { get; set; } = "text";
}

/// <summary>
/// Validates OpenRPC documents: the reader's diagnostics (malformed JSON or YAML, a field of the wrong type, an
/// unrecognized version) plus <see cref="OpenRpcValidator"/>'s rules (unique names and codes, references that resolve, ...).
/// </summary>
internal sealed class ValidateCommandWorker
{
    private readonly ValidateCommandContext _context;
    private readonly ICliLogger _logger;

    public ValidateCommandWorker(ValidateCommandContext context, Action<string> writeInfo, Action<string> writeWarning, Action<string> writeError)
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
        var files = CliFileResolver.ExpandFilePatterns(_context.Files);
        if (files.Count == 0)
        {
            _logger.Error("No files found to validate.");
            return CliExitCode.Failure;
        }

        var reports = files.Select(ValidateFile).ToList();
        ValidateReportWriter.Write(reports, _context.Format, _context.Strict, _logger);

        return ValidateReportWriter.HasFailures(reports, _context.Strict) ? CliExitCode.Failure : CliExitCode.Success;
    }

    private static FileDiagnosticReport ValidateFile(string file)
    {
        if (!File.Exists(file))
        {
            return new FileDiagnosticReport { FilePath = file, Errors = [new DiagnosticItem("File not found.", null)] };
        }

        string content;
        try
        {
            content = File.ReadAllText(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Reported against the file, so one unreadable document in a glob does not abandon the rest of the run.
            return new FileDiagnosticReport { FilePath = file, Errors = [new DiagnosticItem($"Could not read file: {ex.Message}", null)] };
        }

        var result = OpenRpcStringReader.Read(content);
        var diagnostics = result.Diagnostics.Concat(result.Document is null ? [] : OpenRpcValidator.Validate(result.Document));

        var report = new FileDiagnosticReport { FilePath = file };
        foreach (var diagnostic in diagnostics)
        {
            (diagnostic.IsWarning ? report.Warnings : report.Errors).Add(new DiagnosticItem(diagnostic.Message, diagnostic.Path));
        }

        return report;
    }
}
