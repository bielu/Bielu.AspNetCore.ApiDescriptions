# Bielu.AspNetCore.Arazzo.Scalar.Runner

Runs the [Arazzo](https://spec.openapis.org/arazzo/latest.html) workflows that
`Bielu.AspNetCore.Arazzo.Scalar` renders in the [Scalar](https://scalar.com/) API Reference: a **Run**
button with live progress on every workflow, and Scalar's **Authentication** section to sign in once for
all of them. Runs make real calls, so the button only appears in apps that add this package.

```csharp
app.MapScalarArazzoAssets();
app.MapScalarArazzoRunnerAssets();
app.MapScalarApiReference(options => options
    .AddDocument("v1")
    .AddArazzoDocument("v1", "Workflows")
    .WithArazzo()
    .WithArazzoRunner());
```

Steps on SignalR hubs work as they are. Steps on Kafka channels also need `Bielu.AspNetCore.AsyncApi.Scalar.Broker` and its Kafka driver.

In an Aspire AppHost, use `Bielu.AspNetCore.Arazzo.Scalar.Runner.Aspire` instead.
