# Overlay library

```bash
dotnet add package Bielu.Overlay.NET          # model, validator, apply engine (depends on Meziantou.Framework.JsonPath)
dotnet add package Bielu.Overlay.NET.Readers  # JSON and YAML readers (the only package with YamlDotNet)
```

## Read

```csharp
using Bielu.Overlay.Readers;

var result = OverlayStringReader.Read(yamlOrJsonText); // also OverlayStreamReader, OverlayTextReader

if (result.HasErrors)
{
    foreach (var diagnostic in result.Diagnostics)
    {
        Console.WriteLine(diagnostic); // "error at /actions/0/target: ..."
    }
    return;
}

var overlay = result.Document!;
```

Reading never throws for malformed input.

## Validate

```csharp
using Bielu.Overlay.Validation;

foreach (var diagnostic in OverlayValidator.Validate(overlay))
{
    Console.WriteLine(diagnostic);
}
```

## Apply

```csharp
using System.Text.Json.Nodes;
using Bielu.Overlay;

var document = JsonNode.Parse(File.ReadAllText("asyncapi.json"));
var result = OverlayApplier.Apply(document, overlay, new OverlayApplyOptions { Strict = true });

if (result.HasErrors)
{
    // An action failed or, with Strict, a target stopped matching. The output may still hold what the
    // overlay was meant to remove, so stop instead of writing it.
    foreach (var diagnostic in result.Diagnostics)
    {
        Console.Error.WriteLine($"{diagnostic.Path}: {diagnostic.Message}");
    }

    return 1;
}

File.WriteAllText("public.json", result.Document!.ToJsonString());
```

- `Apply` works on a deep copy; the input is never changed, so one overlay can be applied to several documents.
- Application is best-effort: a failing action is reported in `Diagnostics` and skipped, and the rest still run. Check `HasErrors` before trusting the output.
- `Strict` turns a target that matches nothing into an error.

## Rewriting serialized documents another way

The pipeline packages are adapters over `AddSerializedDocumentTransformer`, which is in the core AsyncAPI package (`IAsyncApiSerializedDocumentTransformer`) and in `Bielu.AspNetCore.Arazzo` (`IArazzoSerializedDocumentTransformer`). Use it directly for text-level rewrites that are not overlays; it needs no overlay package.
