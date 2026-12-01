# API Documentation

Technical reference for the OpenRPC packages.

## Main Components

- **Bielu.OpenRpc.NET**: The object model, JSON/YAML writers and validator for the
  [OpenRPC Specification](https://spec.open-rpc.org/) (1.0.x to 1.4.x), the description format for JSON-RPC 2.0 APIs.
  Framework-free.
- **Bielu.OpenRpc.NET.Readers**: JSON and YAML readers that parse OpenRPC documents into the model above, with
  diagnostics rather than exceptions.
- **Bielu.AspNetCore.OpenRpc**: ASP.NET Core integration: documents generated from JSON-RPC target classes,
  `MapOpenRpc()`, build-time generation and `rpc.discover`.

Use the left navigation to explore the namespaces and classes.
