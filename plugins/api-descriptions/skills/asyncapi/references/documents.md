# Shaping documents

## Several documents

```csharp
builder.Services.AddAsyncApi("public", options => options.WithInfo("Public API", "1.0.0"));
builder.Services.AddAsyncApi("internal", options => options.WithInfo("Internal API", "1.0.0"));

app.MapAsyncApi(); // /asyncapi/public.json and /asyncapi/internal.json
```

```csharp
[AsyncApi("public")]
public class PublicMessageBus { /* ... */ }
```

A class without a document name in `[AsyncApi]` goes into every document.

## Filtering

A declared member (an `[AsyncApi]` class or `[Channel]` method) is in a document only when every filter keeps it:

| Option | Keeps |
| --- | --- |
| `[AsyncApi("name")]` | Classes declared for this document |
| `AddIncludedChannel("orders")` | Only the listed channels, when any are listed |
| `AddIncludedTag("billing")` / `AddExcludedTag("internal")` | Members with, or without, a tag (`[AsyncApiTags("billing")]` on the class, a `[Channel]` method, or a Wolverine message class) |
| `AddIncludedProtocol("kafka")` | Servers of the listed protocols and their channels |
| `AddMemberFilter((type, member) => ...)` | Members your predicate accepts |

```csharp
builder.Services.AddAsyncApi("public", options => options
    .AddExcludedTag("internal")
    .AddMemberFilter((type, member) => type.Type.Namespace?.EndsWith(".Internal") != true));
```

Channels that document transformers add, such as Wolverine's, are not members. `AddIncludedChannel` and `AddMemberFilter` do not apply to them. Wolverine applies the tag filters to its message classes, and `AddIncludedProtocol` runs after the transformers, so those two do. To narrow Wolverine's channels, use its `IncludeAssembly`/`IncludeSchemes` options or `[AsyncApiTags]` on the message class. To remove one named channel, use an overlay or a document transformer.

## Transformers

Change the generated document through transformers, not by editing the output:

| Interface | Register with | Runs on |
| --- | --- | --- |
| `IAsyncApiDocumentTransformer` | `options.AddDocumentTransformer<T>()` | the whole document, after generation |
| `IAsyncApiOperationTransformer` | `options.AddOperationTransformer<T>()` | each operation |
| `IAsyncApiSchemaTransformer` | `options.AddSchemaTransformer<T>()` | each generated JSON Schema |

```csharp
public class AddContactTransformer : IAsyncApiDocumentTransformer
{
    public Task TransformAsync(AsyncApiDocument document, AsyncApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Contact = new AsyncApiContact { Name = "Orders team" };
        return Task.CompletedTask;
    }
}
```

Transformers are resolved from DI, so they can take dependencies. Document transformers run in the order they are added.

## API versioning

With `Asp.Versioning`, `Bielu.AspNetCore.AsyncApi.Versioning` registers one document per API version, named after the API explorer's group names:

```csharp
builder.Services.AddApiVersioning().AddApiExplorer(options => options.GroupNameFormat = "'v'V");
builder.Services.AddAsyncApiForApiVersions();

app.MapAsyncApi(); // /asyncapi/v1.json, /asyncapi/v2.json, ...
```

Each document holds only the declarations of its version. Version-neutral (`[ApiVersionNeutral]`) and unversioned declarations are in every version's document. Channels that document transformers add, Wolverine's included, are not filtered by version.

## Wolverine

`Bielu.AspNetCore.AsyncApi.Wolverine` builds channels and operations from the running Wolverine routing (`ToKafkaTopic`, `ToSignalR`, `ListenToKafkaTopic`, ...) instead of attributes, so the document cannot drift from the routing. It needs WolverineFx 6.41.0 or later, and works with WolverineFx 6 and 7.

```csharp
builder.Services.AddAsyncApi("realtime", options =>
{
    options.AddServer("signalr", "localhost", "signalr");
    options.AddWolverine(wolverine => wolverine
        .IncludeAssemblyContaining<OrderShipped>()
        .IncludeSchemes("signalr"));
});
```

Keep attributes for messages Wolverine does not route. Wolverine's channels are added after generation, so only tag and protocol filters apply to them (see Filtering above).

## Overlays

`Bielu.AspNetCore.AsyncApi.Overlay` applies OpenAPI Overlay documents when the document is served, and to build-time output too. Use it for changes that belong outside the code: removing internal channels from a public copy, or rebranding.

```csharp
using Bielu.AspNetCore.AsyncApi.Overlay;

builder.Services.AddAsyncApi("public", options =>
{
    options.AddOverlay("overlays/strip-internal.yaml") // applied first
           .AddOverlay("overlays/rebrand.yaml");       // then this one
});
```

Writing and validating overlay documents: <https://apidescriptions.bielu.pl/articles/overlay/overview.html>.

## Native AOT

Native AOT disables the reflection scan. The source generator, shipped in the core package, records `[AsyncApi]`, `[Channel]`, and `[Message]` metadata at compile time:

```csharp
builder.Services.AddAsyncApi();
builder.Services.AddAsyncApiGeneratedMetadata(); // after AddAsyncApi; pass the name for a named document

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default));

[JsonSerializable(typeof(OrderCreated))]
internal partial class AppJsonContext : JsonSerializerContext { }
```

Every message type must be in a `JsonSerializerContext`.

The generator sees only the compilation it runs in, unlike the reflection scan:

- `[AsyncApi]` classes in a referenced library are not in the application's generated metadata. A library that references only the Attributes package generates nothing.
- A library that references the core package generates its own `AddAsyncApiGeneratedMetadata`. The application's call replaces it rather than adding to it, so the library's channels drop out when the application declares any of its own.

For AOT, keep the declarations in the project that calls `AddAsyncApiGeneratedMetadata()`. Then compare the AOT build's document with the reflection-based build's before relying on it.
