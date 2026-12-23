# OpenRPC libraries and the dotnet openrpc CLI

## Libraries

`Bielu.OpenRpc.NET` holds the object model, JSON and YAML writers, and `OpenRpcValidator`; `Bielu.OpenRpc.NET.Readers` reads JSON or YAML with diagnostics. Neither needs ASP.NET Core.

```bash
dotnet add package Bielu.OpenRpc.NET
dotnet add package Bielu.OpenRpc.NET.Readers
```

```csharp
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Validation;
using Bielu.OpenRpc.Writers;

var result = OpenRpcStringReader.Read(jsonOrYaml); // also OpenRpcStreamReader, OpenRpcTextReader

if (result.HasErrors || result.Document is null)
{
    foreach (var diagnostic in result.Diagnostics)
    {
        Console.WriteLine(diagnostic);
    }
    return;
}

var diagnostics = OpenRpcValidator.Validate(result.Document);
var yaml = OpenRpcYamlWriter.Write(result.Document);
var json = OpenRpcJsonWriter.Write(result.Document);
```

## dotnet openrpc

```bash
dotnet tool install --global Bielu.OpenRpc.Cli
```

| Command | Use |
| --- | --- |
| `validate --file openrpc.json --strict` | Validate against the specification; `--strict` fails on warnings. |
| `diff --base old.json --head new.json --fail-on-breaking` | What a client would notice. Breaking: a removed method or param, a new required param, params inserted or reordered by position, a changed schema. Not breaking: new methods, new optional params, deprecation. `--format json` or `markdown` writes only the report to standard output. |
| `convert --file openrpc.json --output openrpc.yaml` | Convert between JSON and YAML. |

Notes:

- `diff` follows `$ref`s inside each document but does not fetch other files or URLs. Anything behind a reference it cannot follow is reported as a warning on standard error; with `--fail-on-breaking` that makes the run fail, since the comparison is incomplete.
- `diff` and `convert` refuse a document that reads with errors; warnings do not stop them.
- In CI, run `diff --fail-on-breaking` against the document `dotnet getdocument` writes, compared with the main branch's.
