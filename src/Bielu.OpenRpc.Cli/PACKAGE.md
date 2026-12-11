# Bielu.OpenRpc.Cli

`dotnet openrpc` — a .NET tool for validating, diffing and converting
[OpenRPC](https://spec.open-rpc.org/) documents.

## Installation

```sh
dotnet tool install --global Bielu.OpenRpc.Cli
```

## Commands

```sh
# The document's errors and warnings: malformed JSON or YAML, wrong field types, duplicate method names,
# required params after optional ones, references that don't resolve, ...
dotnet openrpc validate --file openrpc.json --strict

# What a client would notice between two versions, failing on a breaking change
dotnet openrpc diff --base old.json --head new.json --fail-on-breaking

# JSON to YAML, or back
dotnet openrpc convert --file openrpc.json --output openrpc.yaml
```

`validate` takes paths or globs and `--format text|json`. `--strict` makes warnings fail the run.

`diff` reads each change the way a client does. Breaking: a removed method or param, a new required param, a param
that became required, a param inserted before existing ones or reordered (by position), a `paramStructure` that narrowed,
a method that lost its result, and a changed param, result or component schema. Not breaking: a new method, a new
optional param, a param that became optional, documented errors, deprecation. Schema changes ignore annotations such as
`description` and `title`. `--format` is `text`, `json` or `markdown`.

References are followed within each document, including references to references; references to other files or URLs
are not fetched. Whatever such a reference points at is not compared, and each one is reported as a warning on standard
error. `--fail-on-breaking` then fails the run, since the comparison is incomplete: exit code 1 means a breaking change
or a reference that could not be compared. Without the flag the warnings are printed and the run succeeds.

`convert` writes the other format than the input is in. `--output`'s extension, or `--format json|yaml`, chooses it
instead, and the result goes to standard output without `--output`. A document with errors is not converted.

## Documentation

- [OpenRPC](https://apidescriptions.bielu.pl/articles/openrpc.html)

## Feedback & Contributing

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
Bug reports and contributions are welcome at [the GitHub repository](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions).
