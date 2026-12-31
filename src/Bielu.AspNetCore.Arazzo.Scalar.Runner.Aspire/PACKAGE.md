# Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire

Runs [Arazzo](https://spec.openapis.org/arazzo/latest.html) workflows from a
[Scalar.Aspire](https://www.nuget.org/packages/Scalar.Aspire) API Reference resource: a **Run** button with live
progress on every workflow `Bielu.AspNetCore.Arazzo.Scalar.Aspire` shows, which this package brings along.

## Installation

```sh
dotnet add package Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire
```

## Usage

```csharp
var api = builder.AddProject<Projects.MyApi>("api");

builder.AddScalarApiReference()
    .WithArazzo()
    .WithArazzoRunner()
    .WithApiReference(api, options => options
        .AddDocument("v1")
        .AddArazzoDocument("v1", "Workflows"));
```

`WithArazzoRunner` registers the `@bielu/scalar-arazzo-runner` plugin through Scalar's `PluginUrls` option. By default it
is loaded from jsDelivr, pinned to the exact npm version released alongside this package. Pass `pluginUrl:` to load it
from somewhere else.

Steps on Kafka channels go through the broker bridge of your app, which the Scalar container can't serve. Give its absolute
URL, and allow the page with CORS in the app:

```csharp
.WithArazzoRunnerOptions(runner => runner.BrokerPath = "http://localhost:5000/bielu/scalar/broker")
```

## Documentation

- [Running workflows](https://apidescriptions.bielu.pl/articles/arazzo/running-workflows.html)
- [Full documentation](https://apidescriptions.bielu.pl/)

## Feedback & Contributing

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
Bug reports and contributions are welcome at [the GitHub repository](https://github.com/bielu/Bielu.AspNetCore.ApiDescriptions).
