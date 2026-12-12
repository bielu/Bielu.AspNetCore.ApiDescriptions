using System.Text.Json;
using Bielu.Cli.Shared;
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Validation;
using Bielu.OpenRpc.Writers;

namespace Bielu.OpenRpc.Cli.Commands;

/// <summary>The parsed arguments of <c>convert</c>.</summary>
internal sealed class ConvertCommandContext
{
    /// <summary>The document to convert.</summary>
    public string InputPath { get; set; } = string.Empty;

    /// <summary>Where to write the result, or empty for standard output.</summary>
    public string OutputPath { get; set; } = string.Empty;

    /// <summary>The output format, <c>json</c> or <c>yaml</c>; empty to infer it.</summary>
    public string Format { get; set; } = string.Empty;
}

/// <summary>
/// Converts an OpenRPC document between JSON and YAML. Without <c>--format</c>, the output's file extension decides, and
/// otherwise the document is converted to the other format than it is in.
/// </summary>
internal sealed class ConvertCommandWorker
{
    private readonly ConvertCommandContext _context;
    private readonly ICliLogger _logger;
    private readonly Action<string> _writeOutput;

    public ConvertCommandWorker(ConvertCommandContext context, Action<string> writeInfo, Action<string> writeWarning, Action<string> writeError, Action<string> writeOutput)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(writeInfo);
        ArgumentNullException.ThrowIfNull(writeWarning);
        ArgumentNullException.ThrowIfNull(writeError);
        ArgumentNullException.ThrowIfNull(writeOutput);

        _context = context;
        _logger = new DelegatingCliLogger(writeInfo, writeWarning, writeError);
        _writeOutput = writeOutput;
    }

    public int Process()
    {
        if (!File.Exists(_context.InputPath))
        {
            _logger.Error($"File not found: {_context.InputPath}");
            return CliExitCode.Failure;
        }

        string content;
        try
        {
            content = File.ReadAllText(_context.InputPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Error($"Failed to read input: {ex.Message}");
            return CliExitCode.Failure;
        }

        if (!TryChooseFormat(content, out var yaml))
        {
            return CliExitCode.Failure;
        }

        var result = OpenRpcStringReader.Read(content);
        if (result.Document is null || result.HasErrors)
        {
            foreach (var error in result.Diagnostics.Where(d => !d.IsWarning))
            {
                _logger.Error($"{error.Path}: {error.Message}");
            }

            _logger.Error($"{_context.InputPath} is not a readable OpenRPC document, so it was not converted.");
            return CliExitCode.Failure;
        }

        // The same rules as validate, so a document validate rejects is not converted either. Warnings do not stop it.
        var validationErrors = OpenRpcValidator.Validate(result.Document).Where(d => !d.IsWarning).ToList();
        if (validationErrors.Count > 0)
        {
            foreach (var error in validationErrors)
            {
                _logger.Error($"{error.Path}: {error.Message}");
            }

            _logger.Error($"{_context.InputPath} is not a valid OpenRPC document, so it was not converted.");
            return CliExitCode.Failure;
        }

        var converted = yaml ? OpenRpcYamlWriter.Write(result.Document) : OpenRpcJsonWriter.Write(result.Document);
        if (_context.OutputPath.Length == 0)
        {
            _writeOutput(converted);
            return CliExitCode.Success;
        }

        try
        {
            File.WriteAllText(_context.OutputPath, converted);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Error($"Failed to write output: {ex.Message}");
            return CliExitCode.Failure;
        }

        _logger.Info($"Wrote {_context.OutputPath}.");
        return CliExitCode.Success;
    }

    private bool TryChooseFormat(string content, out bool yaml)
    {
        yaml = false;
        switch (_context.Format.ToLowerInvariant())
        {
            case "json":
                return true;
            case "yaml" or "yml":
                yaml = true;
                return true;
            case "":
                yaml = _context.OutputPath.Length > 0
                    ? _context.OutputPath.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase) || _context.OutputPath.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)
                    : IsJson(content);
                return true;
            default:
                _logger.Error($"Unknown format '{_context.Format}'; use json or yaml.");
                return false;
        }
    }

    /// <summary>
    /// Whether <paramref name="content"/> is JSON, so it converts to YAML. A YAML flow mapping also starts with
    /// <c>{</c>, so only parsing tells them apart.
    /// </summary>
    private static bool IsJson(string content)
    {
        try
        {
            using var _ = JsonDocument.Parse(content);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
