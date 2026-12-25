# Security Policy

## Supported versions

Security fixes are released for the latest minor version of the current major release. Fixes are not backported to older minor or major versions, so upgrade to the latest release to receive them.

| Version | Supported |
|---------|-----------|
| 3.x (latest minor) | :white_check_mark: |
| 3.x (older minors) | :x: |
| < 3.0 | :x: |

This covers every package published from this repository: the `Bielu.*` NuGet packages, the `dotnet-asyncapi`, `dotnet-arazzo` and `dotnet-overlay` tools, the `dotnet new` templates, and the `@bielu/scalar-*` npm bundles. The projects under `src/examples` are samples and are not supported for production use.

## Reporting a vulnerability

**Do not report security vulnerabilities in public issues, discussions or pull requests.**

Report them privately through GitHub's [private vulnerability reporting](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/security/advisories/new). Include as much of the following as you can:

- the affected package(s) and version(s)
- a description of the vulnerability and its impact
- steps to reproduce, or a proof of concept
- any suggested fix or mitigation

## What to expect

- We aim to acknowledge a report within 7 days.
- We will confirm whether the issue is accepted, and keep you informed while a fix is prepared.
- Once a fix is released, we publish a GitHub security advisory, crediting you unless you ask to stay anonymous.

Please give us reasonable time to release a fix before disclosing the issue publicly.
