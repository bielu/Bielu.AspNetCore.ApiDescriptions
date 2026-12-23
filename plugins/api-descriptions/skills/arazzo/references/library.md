# Arazzo libraries without ASP.NET Core

`Bielu.Arazzo.NET` is a framework-free object model, JSON and YAML writers, validator, and runtime-expression parser. `Bielu.Arazzo.NET.Readers` adds the JSON and YAML readers (it is the only package that depends on YamlDotNet). Use them in tools, tests, generators, or services that do not host the documents.

```bash
dotnet add package Bielu.Arazzo.NET
dotnet add package Bielu.Arazzo.NET.Readers
```

## Read

```csharp
using Bielu.Arazzo.Readers;

var result = ArazzoStringReader.Read(yamlOrJsonText); // JSON or YAML, detected from the first character

if (result.Document is null)
{
    foreach (var error in result.Diagnostics.Errors)
    {
        Console.WriteLine($"{error.Path}: {error.Message}");
    }
    return;
}

var document = result.Document;
```

`ArazzoStreamReader` and `ArazzoTextReader` read from a `Stream` or `TextReader`. Reading never throws for malformed input; problems are diagnostics on the result.

## Validate

```csharp
using Bielu.Arazzo.Validation;

var errors = ArazzoValidator.Validate(document);
```

It checks structure: unique `workflowId` and `stepId` values, one target per step, the `inputs` schema shape, that `$components` references resolve, that outputs are expressions or selectors, and that a document declaring `arazzo: 1.0.x` uses no 1.1 feature. It does not check that an `operationId` or channel exists in the source documents; that is `ArazzoWorkspace`'s job, or `dotnet arazzo validate --source`.

## Write

```csharp
using Bielu.Arazzo.Writers;

var json = ArazzoJsonWriter.Write(document);
var yaml = ArazzoYamlWriter.Write(document);
```

## Runtime expressions

```csharp
using Bielu.Arazzo.Expressions;

if (RuntimeExpressionParser.TryParse("$message.payload#/status", out var expression, out var error))
{
    // expression is a RuntimeExpression.Message with a JSON Pointer into the payload
}
```

The parser covers the whole runtime-expression grammar: `$url`, `$method`, `$statusCode`, `$request.*`, `$response.*`, `$message.*`, `$inputs.*`, `$outputs.*`, `$steps.*`, `$workflows.*`, `$sourceDescriptions.*`, `$components.*`, and `$self`.

## Resolve steps against source documents

`ArazzoWorkspace` resolves a step's `operationId`, `operationPath`, or `channelPath` against the documents its source descriptions point at. Implement `IArazzoSourceResolver` for each source type (`openapi`, `asyncapi`, `arazzo`), register it, then register the documents:

```csharp
using Bielu.Arazzo;

var workspace = new ArazzoWorkspace();
workspace.RegisterResolver(new MyAsyncApiSourceResolver());
workspace.RegisterDocument("events", "asyncapi", myAsyncApiDocument);

if (workspace.TryResolveOperation("events", "sendLightMeasurement", out var operation))
{
    // resolved against the real document
}
```

`Bielu.AspNetCore.Arazzo` provides resolvers for the app's own documents; outside ASP.NET Core you supply them.
