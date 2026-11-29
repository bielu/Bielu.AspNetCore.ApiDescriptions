# Bielu.AspNetCore.LikeC4.Scalar

Draws the views of a [LikeC4](https://likec4.dev) architecture model in the [Scalar](https://scalar.com/) API
Reference in ASP.NET Core, next to the API documents they describe. Each view gets a sidebar entry and is drawn
as LikeC4 laid it out, in Scalar's theme. Dynamic views can be drawn as sequence diagrams, and an element or step
that opens another view links to it.

## Installation

```sh
dotnet add package Bielu.AspNetCore.LikeC4.Scalar
dotnet add package Scalar.AspNetCore
```

## Usage

Export the model, already laid out, to a file the app serves:

```sh
npx likec4 export json -o wwwroot/architecture.likec4.json architecture
```

```csharp
app.MapStaticAssets();                                          // serves wwwroot/architecture.likec4.json
app.MapScalarLikeC4Assets();

app.MapScalarApiReference(options =>
{
    options.AddAsyncApiDocument("v1", "Events");                // the API documents the model describes
    options.AddLikeC4Document("architecture", "Architecture");  // /{documentName}.likec4.json by default
    options.WithLikeC4();
});
```

### From a custom path

`routePattern:` sets the URL the model is fetched from; `{documentName}` in it is replaced with the model's name.
Serve the file at that URL however you like, and give `MapScalarLikeC4Assets` and `WithLikeC4` the same path to
move the plugin bundle:

```csharp
// architecture/architecture.json, in the project folder, served at /docs/architecture.json
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(Path.Combine(app.Environment.ContentRootPath, "architecture")),
    RequestPath = "/docs",
});
app.MapScalarLikeC4Assets("/assets/likec4");

app.MapScalarApiReference(options => options
    .AddLikeC4Document("architecture", "Architecture", routePattern: "/docs/{documentName}.json")
    .WithLikeC4("/assets/likec4"));
```

> **Requires `Scalar.AspNetCore` 3.0.1 or later**, the first release bundling plugin document types
> (`@scalar/api-reference` 1.80.0, [scalar/scalar#10816](https://github.com/scalar/scalar/pull/10816)).

For the Scalar resource of a .NET Aspire AppHost, use
[Bielu.AspNetCore.LikeC4.Scalar.Aspire](https://www.nuget.org/packages/Bielu.AspNetCore.LikeC4.Scalar.Aspire).

## Documentation

- [LikeC4 for Scalar](https://apidescriptions.bielu.pl/articles/npm/scalar-likec4.html)
- [Full documentation](https://apidescriptions.bielu.pl/)

Copyright (c) 2025 Arkadiusz Biel. Released under the [MIT license](https://licenses.nuget.org/MIT).
