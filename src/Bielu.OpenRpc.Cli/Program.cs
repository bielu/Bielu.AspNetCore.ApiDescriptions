using Bielu.Cli.Shared;
using Bielu.OpenRpc.Cli.Commands;

// Usage: dotnet openrpc validate --file <path> [--file <path> ...] [--strict] [--format text|json]
// Usage: dotnet openrpc diff --base <path> --head <path> [--fail-on-breaking] [--format text|json|markdown]
// Usage: dotnet openrpc convert --file <path> [--output <path>] [--format json|yaml]

var logger = new ConsoleCliLogger();

if (args.Length == 0 || args[0] is "--help" or "-h")
{
    PrintUsage();
    return CliExitCode.Success;
}

switch (args[0])
{
    case "validate":
        return RunValidate(args);
    case "diff":
        return RunDiff(args);
    case "convert":
        return RunConvert(args);
    default:
        logger.Error($"Unknown command: {args[0]}");
        PrintUsage();
        return CliExitCode.Failure;
}

int RunValidate(string[] commandArgs)
{
    var context = new ValidateCommandContext();

    for (var i = 1; i < commandArgs.Length; i++)
    {
        switch (commandArgs[i])
        {
            case "--file":
                if (!CliArgumentReader.TryReadValue(commandArgs, ref i, "--file", logger, out var file))
                {
                    return CliExitCode.Failure;
                }

                context.Files.Add(file);
                break;
            case "--strict":
                context.Strict = true;
                break;
            case "--format":
                if (!CliArgumentReader.TryReadValue(commandArgs, ref i, "--format", logger, out var format))
                {
                    return CliExitCode.Failure;
                }

                context.Format = format;
                break;
            default:
                logger.Error($"Unknown argument for validate: {commandArgs[i]}");
                PrintUsage();
                return CliExitCode.Failure;
        }
    }

    if (context.Files.Count == 0)
    {
        logger.Error("At least one --file is required for validate.");
        return CliExitCode.Failure;
    }

    return new ValidateCommandWorker(context, logger.Info, logger.Warning, logger.Error).Process();
}

int RunDiff(string[] commandArgs)
{
    var context = new DiffCommandContext();

    for (var i = 1; i < commandArgs.Length; i++)
    {
        switch (commandArgs[i])
        {
            case "--base":
                if (!CliArgumentReader.TryReadValue(commandArgs, ref i, "--base", logger, out var basePath))
                {
                    return CliExitCode.Failure;
                }

                context.BasePath = basePath;
                break;
            case "--head":
                if (!CliArgumentReader.TryReadValue(commandArgs, ref i, "--head", logger, out var headPath))
                {
                    return CliExitCode.Failure;
                }

                context.HeadPath = headPath;
                break;
            case "--fail-on-breaking":
                context.FailOnBreaking = true;
                break;
            case "--format":
                if (!CliArgumentReader.TryReadValue(commandArgs, ref i, "--format", logger, out var format))
                {
                    return CliExitCode.Failure;
                }

                context.Format = format;
                break;
            default:
                logger.Error($"Unknown argument for diff: {commandArgs[i]}");
                PrintUsage();
                return CliExitCode.Failure;
        }
    }

    if (string.IsNullOrEmpty(context.BasePath) || string.IsNullOrEmpty(context.HeadPath))
    {
        logger.Error("Both --base and --head are required for diff.");
        return CliExitCode.Failure;
    }

    // Warnings go to stderr, like errors, so stdout stays the report alone: valid JSON or Markdown with those formats.
    return new DiffCommandWorker(context, logger.Info, message => Console.Error.WriteLine($"warn: {message}"), logger.Error).Process();
}

int RunConvert(string[] commandArgs)
{
    var context = new ConvertCommandContext();

    for (var i = 1; i < commandArgs.Length; i++)
    {
        switch (commandArgs[i])
        {
            case "--file":
                if (!CliArgumentReader.TryReadValue(commandArgs, ref i, "--file", logger, out var file))
                {
                    return CliExitCode.Failure;
                }

                context.InputPath = file;
                break;
            case "--output":
                if (!CliArgumentReader.TryReadValue(commandArgs, ref i, "--output", logger, out var output))
                {
                    return CliExitCode.Failure;
                }

                context.OutputPath = output;
                break;
            case "--format":
                if (!CliArgumentReader.TryReadValue(commandArgs, ref i, "--format", logger, out var format))
                {
                    return CliExitCode.Failure;
                }

                context.Format = format;
                break;
            default:
                logger.Error($"Unknown argument for convert: {commandArgs[i]}");
                PrintUsage();
                return CliExitCode.Failure;
        }
    }

    if (string.IsNullOrEmpty(context.InputPath))
    {
        logger.Error("--file is required for convert.");
        return CliExitCode.Failure;
    }

    return new ConvertCommandWorker(context, logger.Info, logger.Warning, logger.Error, Console.Out.Write).Process();
}

void PrintUsage()
{
    logger.Info("""
        dotnet-openrpc: validate, diff and convert OpenRPC documents.

        Usage:
          dotnet openrpc validate --file <path> [--file <path> ...] [--strict] [--format text|json]
          dotnet openrpc diff --base <path> --head <path> [--fail-on-breaking] [--format text|json|markdown]
          dotnet openrpc convert --file <path> [--output <path>] [--format json|yaml]

        validate  Reports the document's errors and warnings. --file takes paths or globs; --strict fails on warnings too.
        diff      Reports what a client would notice between two versions: removed methods, new required params,
                  changed schemas. --fail-on-breaking exits 1 when there are breaking changes.
        convert   Converts between JSON and YAML. Without --format the output file's extension decides, or the
                  other format than the input is in. Without --output the result goes to standard output.
        """);
}
