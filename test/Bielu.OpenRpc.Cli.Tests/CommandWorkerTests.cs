using Bielu.Cli.Shared;
using Bielu.OpenRpc.Cli.Commands;
using Shouldly;
using Xunit;

namespace Bielu.OpenRpc.Cli.Tests;

[Collection(ConsoleOutputCollection.Name)]
public class ValidateCommandWorkerTests
{
    private static int Run(CliTestWorkspace workspace, ValidateCommandContext context) =>
        new ValidateCommandWorker(context, workspace.Info.Add, workspace.Warnings.Add, workspace.Errors.Add).Process();

    [Fact]
    public void Process_JsonFormat_WritesTheReportToTheConsole()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        using var console = new ConsoleCapture();
        var context = new ValidateCommandContext { Files = { workspace.Write("calc.json", Documents.Calculator) }, Format = "json" };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Success);
        console.Text.ShouldContain("calc.json");
    }

    [Fact]
    public void Process_ValidDocument_Succeeds()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new ValidateCommandContext { Files = { workspace.Write("calc.json", Documents.Calculator) } };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Success);
        workspace.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Process_YamlDocument_Succeeds()
    {
        using var workspace = new CliTestWorkspace();
        var context = new ValidateCommandContext { Files = { workspace.Write("calc.yaml", Documents.CalculatorYaml) } };

        Run(workspace, context).ShouldBe(CliExitCode.Success);
    }

    [Fact]
    public void Process_RuleViolation_FailsAndNamesThePath()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var duplicate = Documents.Calculator.Replace("\"methods\": [", "\"methods\": [{ \"name\": \"add\", \"params\": [] },");
        var context = new ValidateCommandContext { Files = { workspace.Write("dup.json", duplicate) } };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.AllMessages.ShouldContain("/methods/1/name");
    }

    [Fact]
    public void Process_ReaderError_Fails()
    {
        using var workspace = new CliTestWorkspace();
        var context = new ValidateCommandContext { Files = { workspace.Write("bad.json", """{ "openrpc": "1.4.0", "info": "no", "methods": [] }""") } };

        Run(workspace, context).ShouldBe(CliExitCode.Failure);
    }

    [Fact]
    public void Process_UnparsableFile_Fails()
    {
        using var workspace = new CliTestWorkspace();
        var context = new ValidateCommandContext { Files = { workspace.Write("junk.yaml", "openrpc: [unclosed") } };

        Run(workspace, context).ShouldBe(CliExitCode.Failure);
    }

    [Fact]
    public void Process_WarningsOnly_SucceedsUnlessStrict()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var warned = Documents.Calculator.Replace("\"1.4.0\"", "\"1.9.0\"");
        var path = workspace.Write("warn.json", warned);

        // Act
        var lenient = Run(workspace, new ValidateCommandContext { Files = { path } });
        var strict = Run(workspace, new ValidateCommandContext { Files = { path }, Strict = true });

        // Assert
        lenient.ShouldBe(CliExitCode.Success);
        strict.ShouldBe(CliExitCode.Failure);
    }

    [Fact]
    public void Process_MissingFile_FailsButOtherFilesAreStillChecked()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new ValidateCommandContext
        {
            Files = { workspace.Path("missing.json"), workspace.Write("calc.json", Documents.Calculator) },
        };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.AllMessages.ShouldContain("File not found.");
        workspace.AllMessages.ShouldContain("calc.json");
    }

    [Fact]
    public void Process_GlobInMissingDirectory_IsReportedAndOtherFilesAreStillChecked()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new ValidateCommandContext
        {
            Files = { workspace.Write("calc.json", Documents.Calculator), workspace.Path(System.IO.Path.Combine("absent", "*.json")) },
        };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.AllMessages.ShouldContain("File not found.");
        workspace.AllMessages.ShouldContain("calc.json");
    }

    [Fact]
    public void Process_GlobWithoutMatches_Fails()
    {
        using var workspace = new CliTestWorkspace();
        var context = new ValidateCommandContext { Files = { workspace.Path("*.openrpc.json") } };

        Run(workspace, context).ShouldBe(CliExitCode.Failure);
        workspace.Errors.ShouldContain("No files found to validate.");
    }

    [Fact]
    public void Process_Glob_ValidatesEveryMatch()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        workspace.Write("a.openrpc.json", Documents.Calculator);
        workspace.Write("b.openrpc.json", Documents.Calculator.Replace("\"title\": \"Calculator\"", "\"title\": \"\""));
        var context = new ValidateCommandContext { Files = { workspace.Path("*.openrpc.json") } };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.AllMessages.ShouldContain("/info/title");
    }

    [Fact]
    public void Process_UnreadableFile_IsReportedAgainstTheFile()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var directory = Directory.CreateDirectory(workspace.Path("folder.json")).FullName;
        var context = new ValidateCommandContext { Files = { directory } };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
    }

    [Fact]
    public void Constructor_ThrowsForNullArguments()
    {
        Should.Throw<ArgumentNullException>(() => new ValidateCommandWorker(null!, _ => { }, _ => { }, _ => { }));
        Should.Throw<ArgumentNullException>(() => new ValidateCommandWorker(new ValidateCommandContext(), null!, _ => { }, _ => { }));
        Should.Throw<ArgumentNullException>(() => new ValidateCommandWorker(new ValidateCommandContext(), _ => { }, null!, _ => { }));
        Should.Throw<ArgumentNullException>(() => new ValidateCommandWorker(new ValidateCommandContext(), _ => { }, _ => { }, null!));
    }
}

[Collection(ConsoleOutputCollection.Name)]
public class DiffCommandWorkerTests
{
    private const string Removed = """{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "methods": [] }""";

    private static int Run(CliTestWorkspace workspace, DiffCommandContext context) =>
        new DiffCommandWorker(context, workspace.Info.Add, workspace.Warnings.Add, workspace.Errors.Add).Process();

    [Fact]
    public void Process_BreakingChange_IsReported_AndFailsOnlyWhenAsked()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new DiffCommandContext { BasePath = workspace.Write("base.json", Documents.Calculator), HeadPath = workspace.Write("head.json", Removed) };

        // Act
        var lenient = Run(workspace, context);
        context.FailOnBreaking = true;
        var strict = Run(workspace, context);

        // Assert
        lenient.ShouldBe(CliExitCode.Success);
        strict.ShouldBe(CliExitCode.Failure);
        workspace.AllMessages.ShouldContain("Method 'add' was removed.");
    }

    [Theory]
    [InlineData("text")]
    [InlineData("json")]
    [InlineData("markdown")]
    public void Process_WritesEveryFormat(string format)
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        using var console = new ConsoleCapture();
        var context = new DiffCommandContext { BasePath = workspace.Write("base.json", Documents.Calculator), HeadPath = workspace.Write("head.json", Removed), Format = format };

        // Act
        Run(workspace, context);

        // Assert
        (workspace.AllMessages + console.Text).ShouldContain("methods/add");
    }

    [Fact]
    public void Process_NoChanges_Succeeds()
    {
        using var workspace = new CliTestWorkspace();
        var path = workspace.Write("same.json", Documents.Calculator);

        Run(workspace, new DiffCommandContext { BasePath = path, HeadPath = path, FailOnBreaking = true }).ShouldBe(CliExitCode.Success);
    }

    [Fact]
    public void Process_YamlAndJson_AreComparable()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new DiffCommandContext { BasePath = workspace.Write("base.yaml", Documents.CalculatorYaml), HeadPath = workspace.Write("head.json", Documents.Calculator), FailOnBreaking = true };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        // The YAML fixture has no 'b' param or result, so the JSON one adds a required param and a result.
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.AllMessages.ShouldContain("Param 'b'");
    }

    [Fact]
    public void Process_MissingOrUnparsableInput_Fails()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var good = workspace.Write("good.json", Documents.Calculator);
        var junk = workspace.Write("junk.yaml", "openrpc: [unclosed");

        // Act & Assert
        Run(workspace, new DiffCommandContext { BasePath = workspace.Path("nope.json"), HeadPath = good }).ShouldBe(CliExitCode.Failure);
        Run(workspace, new DiffCommandContext { BasePath = good, HeadPath = workspace.Path("nope.json") }).ShouldBe(CliExitCode.Failure);
        Run(workspace, new DiffCommandContext { BasePath = good, HeadPath = junk }).ShouldBe(CliExitCode.Failure);
        workspace.Errors.ShouldContain(error => error.StartsWith("Base file not found"));
        workspace.Errors.ShouldContain(error => error.StartsWith("Head file not found"));
        workspace.Errors.ShouldContain(error => error.EndsWith("so the documents were not compared."));
    }

    [Fact]
    public void Process_ReaderError_FailsInsteadOfComparingAPartialDocument()
    {
        // Arrange
        // An info that is not an object is a reader error; the methods are the same, so a comparison would find nothing.
        using var workspace = new CliTestWorkspace();
        var broken = Documents.Calculator.Replace("""{ "title": "Calculator", "version": "1.0.0" }""", "\"x\"");
        var context = new DiffCommandContext { BasePath = workspace.Write("base.json", Documents.Calculator), HeadPath = workspace.Write("head.json", broken) };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.Errors.ShouldContain(error => error.Contains("head.json") && error.Contains("/info"));
    }

    [Fact]
    public void Process_WarningsOnly_AreCompared()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var warned = Documents.Calculator.Replace("\"1.4.0\"", "\"1.9.0\"");
        var context = new DiffCommandContext { BasePath = workspace.Write("base.json", Documents.Calculator), HeadPath = workspace.Write("head.json", warned), FailOnBreaking = true };

        // Act & Assert
        Run(workspace, context).ShouldBe(CliExitCode.Success);
    }

    [Fact]
    public void Process_UnresolvedMethodReference_IsWarned()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var external = """{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "methods": [{ "$ref": "https://example.com/methods.json#/add" }] }""";
        var context = new DiffCommandContext { BasePath = workspace.Write("base.json", external), HeadPath = workspace.Write("head.json", external) };

        // Act
        Run(workspace, context);

        // Assert
        workspace.Warnings.ShouldContain(warning => warning.Contains("https://example.com/methods.json#/add"));
    }

    /// <summary>
    /// The release-review repro: the same method's required <c>id</c> param is given through a reference to another
    /// file, whose descriptor's schema is <c>string</c> for the base and <c>integer</c> for the head.
    /// </summary>
    private static DiffCommandContext ExternalParamReference(CliTestWorkspace workspace, bool failOnBreaking, string format = "text")
    {
        const string document = """{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "methods": [{ "name": "getUser", "params": [{ "$ref": "./DESCRIPTORS#/id" }] }] }""";
        workspace.Write("base-descriptors.json", """{ "id": { "name": "id", "required": true, "schema": { "type": "string" } } }""");
        workspace.Write("head-descriptors.json", """{ "id": { "name": "id", "required": true, "schema": { "type": "integer" } } }""");
        return new DiffCommandContext
        {
            BasePath = workspace.Write("base.json", document.Replace("DESCRIPTORS", "base-descriptors.json")),
            HeadPath = workspace.Write("head.json", document.Replace("DESCRIPTORS", "head-descriptors.json")),
            FailOnBreaking = failOnBreaking,
            Format = format,
        };
    }

    [Fact]
    public void Process_ChangedSchemaBehindLocalReference_FailsAsBreaking()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        using var console = new ConsoleCapture();
        const string document = """
            {
              "openrpc": "1.4.0",
              "info": { "title": "Orders", "version": "1" },
              "methods": [{
                "name": "find",
                "params": [{ "name": "id", "required": true, "schema": { "$ref": "#/components/contentDescriptors/Id/schema" } }]
              }],
              "components": { "contentDescriptors": { "Id": { "name": "id", "schema": { "type": "string" } } } }
            }
            """;
        var context = new DiffCommandContext
        {
            BasePath = workspace.Write("base.json", document),
            HeadPath = workspace.Write("head.json", document.Replace("string", "integer")),
            FailOnBreaking = true,
            Format = "json",
        };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.Warnings.ShouldBeEmpty();
        console.Text.ShouldContain("methods/find/params/id/schema");
    }

    [Fact]
    public void Process_UnresolvedReferenceWithFailOnBreaking_FailsAsIncomplete()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = ExternalParamReference(workspace, failOnBreaking: true);

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.Errors.ShouldContain(error => error.Contains("The comparison was incomplete"));
        workspace.Errors.ShouldContain("  - base methods/getUser/params/0: './base-descriptors.json#/id'");
        workspace.Errors.ShouldContain("  - head methods/getUser/params/0: './head-descriptors.json#/id'");
        workspace.Warnings.Count.ShouldBe(2);
    }

    [Fact]
    public void Process_UnresolvedReferenceWithoutFailOnBreaking_SucceedsAndWarns()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = ExternalParamReference(workspace, failOnBreaking: false);

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Success);
        workspace.Errors.ShouldBeEmpty();
        workspace.Warnings.ShouldContain(warning => warning.Contains("methods/getUser/params/0") && warning.Contains("./head-descriptors.json#/id"));
    }

    [Theory]
    [InlineData("json")]
    [InlineData("markdown")]
    public void Process_UnresolvedReference_KeepsTheReportAlone(string format)
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        using var console = new ConsoleCapture();
        var context = ExternalParamReference(workspace, failOnBreaking: true, format);

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        console.Text.ShouldNotContain("descriptors.json");
        if (format == "json")
        {
            System.Text.Json.Nodes.JsonNode.Parse(console.Text).ShouldBeOfType<System.Text.Json.Nodes.JsonArray>().ShouldBeEmpty();
        }
    }

    [Fact]
    public void Process_ResolvedReferenceWithBreakingChange_FailsOnBreakingOnly()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        const string document = """{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "methods": [{ "name": "getUser", "params": [{ "$ref": "#/components/contentDescriptors/id" }] }], "components": { "contentDescriptors": { "id": { "name": "id", "required": true, "schema": { "type": "SCHEMA" } } } } }""";
        var context = new DiffCommandContext
        {
            BasePath = workspace.Write("base.json", document.Replace("SCHEMA", "string")),
            HeadPath = workspace.Write("head.json", document.Replace("SCHEMA", "integer")),
            FailOnBreaking = true,
        };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.Errors.ShouldContain(error => error.Contains("methods/getUser/params/id/schema"));
        workspace.Errors.ShouldNotContain(error => error.Contains("incomplete"));
        workspace.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public void Process_UnreadableInput_Fails()
    {
        using var workspace = new CliTestWorkspace();
        var directory = Directory.CreateDirectory(workspace.Path("folder")).FullName;
        var good = workspace.Write("good.json", Documents.Calculator);

        // A directory exists as a path but cannot be read as a file.
        Run(workspace, new DiffCommandContext { BasePath = good, HeadPath = directory }).ShouldBe(CliExitCode.Failure);
    }

    [Fact]
    public void Constructor_ThrowsForNullArguments()
    {
        Should.Throw<ArgumentNullException>(() => new DiffCommandWorker(null!, _ => { }, _ => { }, _ => { }));
        Should.Throw<ArgumentNullException>(() => new DiffCommandWorker(new DiffCommandContext(), null!, _ => { }, _ => { }));
        Should.Throw<ArgumentNullException>(() => new DiffCommandWorker(new DiffCommandContext(), _ => { }, null!, _ => { }));
        Should.Throw<ArgumentNullException>(() => new DiffCommandWorker(new DiffCommandContext(), _ => { }, _ => { }, null!));
    }
}

public class ConvertCommandWorkerTests
{
    private static int Run(CliTestWorkspace workspace, ConvertCommandContext context) =>
        new ConvertCommandWorker(context, workspace.Info.Add, workspace.Warnings.Add, workspace.Errors.Add, workspace.Output.Add).Process();

    [Fact]
    public void Process_JsonToStdout_WritesYaml()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new ConvertCommandContext { InputPath = workspace.Write("calc.json", Documents.Calculator) };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Success);
        workspace.Output.Single().ShouldContain("openrpc: 1.4.0");
    }

    [Fact]
    public void Process_YamlToStdout_WritesJson()
    {
        using var workspace = new CliTestWorkspace();
        var context = new ConvertCommandContext { InputPath = workspace.Write("calc.yaml", Documents.CalculatorYaml) };

        Run(workspace, context).ShouldBe(CliExitCode.Success);
        workspace.Output.Single().ShouldContain("\"openrpc\": \"1.4.0\"");
    }

    [Theory]
    [InlineData("out.yaml", "openrpc: 1.4.0")]
    [InlineData("out.YML", "openrpc: 1.4.0")]
    [InlineData("out.json", "\"openrpc\": \"1.4.0\"")]
    [InlineData("out.txt", "\"openrpc\": \"1.4.0\"")]
    public void Process_OutputExtension_ChoosesFormat(string outputName, string expected)
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new ConvertCommandContext { InputPath = workspace.Write("calc.json", Documents.Calculator), OutputPath = workspace.Path(outputName) };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Success);
        File.ReadAllText(workspace.Path(outputName)).ShouldContain(expected);
        workspace.Info.ShouldContain($"Wrote {workspace.Path(outputName)}.");
    }

    [Theory]
    [InlineData("json", "\"openrpc\"")]
    [InlineData("JSON", "\"openrpc\"")]
    [InlineData("yaml", "openrpc: 1.4.0")]
    [InlineData("yml", "openrpc: 1.4.0")]
    public void Process_FormatOption_WinsOverTheExtension(string format, string expected)
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new ConvertCommandContext { InputPath = workspace.Write("calc.json", Documents.Calculator), OutputPath = workspace.Path("out.yaml"), Format = format };

        // Act
        Run(workspace, context);

        // Assert
        File.ReadAllText(workspace.Path("out.yaml")).ShouldContain(expected);
    }

    [Fact]
    public void Process_UnknownFormat_Fails()
    {
        using var workspace = new CliTestWorkspace();
        var context = new ConvertCommandContext { InputPath = workspace.Write("calc.json", Documents.Calculator), Format = "xml" };

        Run(workspace, context).ShouldBe(CliExitCode.Failure);
        workspace.Errors.Single().ShouldContain("Unknown format 'xml'");
    }

    [Fact]
    public void Process_RuleViolation_IsNotConverted()
    {
        // Arrange
        // Reads cleanly, but validate rejects the duplicate method name.
        using var workspace = new CliTestWorkspace();
        var duplicate = """{ "openrpc": "1.4.0", "info": { "title": "T", "version": "1" }, "methods": [{ "name": "add", "params": [] }, { "name": "add", "params": [] }] }""";
        var context = new ConvertCommandContext { InputPath = workspace.Write("dup.json", duplicate), OutputPath = workspace.Path("out.yaml") };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        File.Exists(workspace.Path("out.yaml")).ShouldBeFalse();
        workspace.Errors.ShouldContain(error => error.EndsWith("is not a valid OpenRPC document, so it was not converted."));
    }

    [Fact]
    public void Process_WarningsOnly_AreConverted()
    {
        using var workspace = new CliTestWorkspace();
        var warned = Documents.Calculator.Replace("\"1.4.0\"", "\"1.9.0\"");

        Run(workspace, new ConvertCommandContext { InputPath = workspace.Write("warn.json", warned) }).ShouldBe(CliExitCode.Success);
    }

    [Fact]
    public void Process_YamlFlowMapping_ConvertsToJson()
    {
        // Arrange
        // YAML that starts with '{' like JSON, but is not JSON.
        using var workspace = new CliTestWorkspace();
        var context = new ConvertCommandContext { InputPath = workspace.Write("flow.yaml", "{ openrpc: 1.4.0, info: { title: T, version: '1' }, methods: [] }") };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Success);
        workspace.Output.Single().ShouldContain("\"openrpc\": \"1.4.0\"");
    }

    [Fact]
    public void Process_InvalidDocument_IsNotConverted()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var context = new ConvertCommandContext { InputPath = workspace.Write("bad.json", """{ "openrpc": "1.4.0", "info": "x", "methods": [] }"""), OutputPath = workspace.Path("out.yaml") };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        File.Exists(workspace.Path("out.yaml")).ShouldBeFalse();
        workspace.Errors.ShouldContain(error => error.Contains("/info"));
    }

    [Fact]
    public void Process_MissingInput_Fails()
    {
        using var workspace = new CliTestWorkspace();

        Run(workspace, new ConvertCommandContext { InputPath = workspace.Path("nope.json") }).ShouldBe(CliExitCode.Failure);
    }

    [Fact]
    public void Process_UnreadableInput_Fails()
    {
        using var workspace = new CliTestWorkspace();
        var directory = Directory.CreateDirectory(workspace.Path("folder")).FullName;

        Run(workspace, new ConvertCommandContext { InputPath = directory }).ShouldBe(CliExitCode.Failure);
    }

    [Fact]
    public void Process_UnwritableOutput_Fails()
    {
        // Arrange
        using var workspace = new CliTestWorkspace();
        var directory = Directory.CreateDirectory(workspace.Path("taken.yaml")).FullName;
        var context = new ConvertCommandContext { InputPath = workspace.Write("calc.json", Documents.Calculator), OutputPath = directory };

        // Act
        var exitCode = Run(workspace, context);

        // Assert
        exitCode.ShouldBe(CliExitCode.Failure);
        workspace.Errors.Single().ShouldStartWith("Failed to write output");
    }

    [Fact]
    public void Constructor_ThrowsForNullArguments()
    {
        var context = new ConvertCommandContext();
        Should.Throw<ArgumentNullException>(() => new ConvertCommandWorker(null!, _ => { }, _ => { }, _ => { }, _ => { }));
        Should.Throw<ArgumentNullException>(() => new ConvertCommandWorker(context, null!, _ => { }, _ => { }, _ => { }));
        Should.Throw<ArgumentNullException>(() => new ConvertCommandWorker(context, _ => { }, null!, _ => { }, _ => { }));
        Should.Throw<ArgumentNullException>(() => new ConvertCommandWorker(context, _ => { }, _ => { }, null!, _ => { }));
        Should.Throw<ArgumentNullException>(() => new ConvertCommandWorker(context, _ => { }, _ => { }, _ => { }, null!));
    }
}

public class CommandContextTests
{
    [Fact]
    public void Defaults_AreTextOutputAndNoFailureOnBreaking()
    {
        new ValidateCommandContext().Format.ShouldBe("text");
        new ValidateCommandContext().Strict.ShouldBeFalse();
        new DiffCommandContext().Format.ShouldBe("text");
        new DiffCommandContext().FailOnBreaking.ShouldBeFalse();
        new ConvertCommandContext().Format.ShouldBeEmpty();
    }
}
