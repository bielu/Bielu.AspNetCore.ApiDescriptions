# Merger and API Gateway

Bielu.AspNetCore.AsyncApi provides tools for merging multiple AsyncAPI documents into a single "Unified API" document. This is particularly useful in microservice architectures where a central Gateway (like YARP or Ocelot) wants to present a single API specification to consumers.

## Merger Package

The `Bielu.AspNetCore.AsyncApi.Merger` package provides the core logic for merging documents.

```bash
dotnet add package Bielu.AspNetCore.AsyncApi.Merger
```

## CLI Merging

You can merge documents using the CLI tool:

```bash
dotnet asyncapi merge \
    --source ./docs/order-service.json \
    --source ./docs/inventory-service.json \
    --output ./docs/unified.json \
    --title "My Microservices API"
```

## ASP.NET Core Gateway Integration

In a gateway project, `AddAsyncApiMerge` fetches the downstream services' documents over HTTP and `MapMergedAsyncApi` serves the merged result:

```csharp
using ByteBard.AsyncAPI.Models;
using Bielu.AspNetCore.AsyncApi.Merger.Extensions;

builder.Services.AddAsyncApiMerge(options =>
{
    options.AddSource("https://orders.internal/asyncapi/v1.json", keyPrefix: "orders");
    options.AddSource("https://inventory.internal/asyncapi/v1.json", keyPrefix: "inventory");

    options.Info = new AsyncApiInfo { Title = "Mini Shop", Version = "1.0.0" };
});

var app = builder.Build();
app.MapMergedAsyncApi(); // GET /asyncapi/merged.json; pass a pattern to serve it elsewhere
```

| Option | Effect |
| --- | --- |
| `AddSource(uri, keyPrefix)` | A document to merge. The prefix keeps channels, operations and components with the same key in two services apart. |
| `Info` | The merged document's `info`. Without it, the first source's `info` is used. |
| `AsyncApiSpecVersion` | The specification version of the merged document. |
| `DefaultContentType` | The merged document's `defaultContentType`. |
| `CacheDuration` | How long the merged document is cached (default 5 minutes). |
| `HttpTimeout` | The timeout for fetching each source (default 30 seconds). |

To merge documents you already hold, without fetching them, call `AsyncApiDocumentMerger.MergeDocuments(...)` with each document and its key prefix.

## .NET Aspire Example

The [Aspire Mini Shop](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions/tree/main/src/examples/aspire) example demonstrates a YARP API Gateway that merges AsyncAPI documents from Order Service, Inventory Service, and Notification Service using this library.
