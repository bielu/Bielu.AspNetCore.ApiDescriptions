using Bielu.Cli.Shared.Diff;
using Bielu.OpenRpc.Models;
using Bielu.OpenRpc.Readers;

namespace Bielu.OpenRpc.Cli.Tests;

/// <summary>
/// Captures what is written to the console, which the JSON and Markdown reports use. The console is process-wide,
/// so tests using this are in one non-parallel collection.
/// </summary>
internal sealed class ConsoleCapture : IDisposable
{
    private readonly TextWriter _original = Console.Out;
    private readonly StringWriter _writer = new();

    public ConsoleCapture() => Console.SetOut(_writer);

    public string Text => _writer.ToString();

    public void Dispose() => Console.SetOut(_original);
}

[Xunit.CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ConsoleOutputCollection
{
    public const string Name = "Console output";
}

/// <summary>A directory of files that exists for one test, and the messages a command wrote.</summary>
internal sealed class CliTestWorkspace : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("openrpc-cli-").FullName;

    public List<string> Info { get; } = [];

    public List<string> Warnings { get; } = [];

    public List<string> Errors { get; } = [];

    public List<string> Output { get; } = [];

    public string Path(string name) => System.IO.Path.Combine(_directory, name);

    public string Write(string name, string content)
    {
        var path = Path(name);
        File.WriteAllText(path, content);
        return path;
    }

    public string AllMessages => string.Join(Environment.NewLine, Info.Concat(Warnings).Concat(Errors));

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}

internal static class Documents
{
    /// <summary>A valid document with one method, <c>add</c>, whose two params are integers.</summary>
    public const string Calculator = """
        {
          "openrpc": "1.4.0",
          "info": { "title": "Calculator", "version": "1.0.0" },
          "methods": [
            {
              "name": "add",
              "params": [
                { "name": "a", "required": true, "schema": { "type": "integer" } },
                { "name": "b", "required": true, "schema": { "type": "integer" } }
              ],
              "result": { "name": "sum", "schema": { "type": "integer" } }
            }
          ]
        }
        """;

    public const string CalculatorYaml = """
        openrpc: 1.4.0
        info:
          title: Calculator
          version: 1.0.0
        methods:
          - name: add
            params:
              - name: a
                required: true
                schema:
                  type: integer
        """;

    /// <summary>Builds a document with the given methods, each a JSON method object.</summary>
    public static OpenRpcDocument With(params string[] methods) =>
        OpenRpcStringReader.Read($$"""{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "methods": [{{string.Join(",", methods)}}] }""").Document!;

    public static OpenRpcDocument WithComponents(string components, params string[] methods) =>
        OpenRpcStringReader.Read($$"""{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "methods": [{{string.Join(",", methods)}}], "components": {{components}} }""").Document!;

    public static string Method(string name, string parameters = "", string? result = null, string extra = "") =>
        $$"""{ "name": "{{name}}", "params": [{{parameters}}]{{(result is null ? "" : $", \"result\": {result}")}}{{extra}} }""";

    public static string Param(string name, string schema = """{ "type": "integer" }""", bool? required = true) =>
        $$"""{ "name": "{{name}}", "schema": {{schema}}{{(required is null ? "" : $", \"required\": {required.ToString()!.ToLowerInvariant()}")}} }""";

    public static string Result(string schema = """{ "type": "integer" }""") => $$"""{ "name": "result", "schema": {{schema}} }""";
}

internal static class ChangeExtensions
{
    public static IEnumerable<(string Path, ChangeSeverity Severity)> Summary(this IEnumerable<DocumentChange> changes) =>
        changes.Select(change => (change.Path, change.Severity));
}
