# Bielu.OpenRpc.NET.Readers

JSON and YAML readers for the [OpenRPC Specification](https://spec.open-rpc.org/), producing
[Bielu.OpenRpc.NET](https://www.nuget.org/packages/Bielu.OpenRpc.NET) documents.

Malformed input never throws: the result carries diagnostics with a JSON Pointer to each problem, and, whenever the
input parses as JSON or YAML at all, a document with defaults in place of missing required fields.

## Installation

```sh
dotnet add package Bielu.OpenRpc.NET.Readers
```

## Usage

```csharp
using Bielu.OpenRpc.Readers;
using Bielu.OpenRpc.Validation;

var result = OpenRpcStringReader.Read(File.ReadAllText("openrpc.json"));
foreach (var diagnostic in result.Diagnostics)
{
    Console.WriteLine(diagnostic);
}

if (!result.HasErrors)
{
    foreach (var finding in OpenRpcValidator.Validate(result.Document!))
    {
        Console.WriteLine(finding);
    }
}
```

`OpenRpcTextReader` and `OpenRpcStreamReader` read from a `TextReader` or `Stream`. The format is detected from the
content. On objects that allow extensions, fields that are not part of the specification are kept as extensions, so a
document can be read and written back without losing them. Error, Server Variable, Example Pairing, Components and
Reference objects cannot carry extensions, so their unknown fields, `x-` fields included, are dropped with a warning.
Set `OpenRpcReaderSettings.IgnoreUnrecognizedFields` to `false` to also get a warning for each unknown field on an
extensible object that does not start with `x-`.

## Feedback & Contributing

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
Bug reports and contributions are welcome at [the GitHub repository](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions).
