using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using ArazzoRunner;
using Bielu.AspNetCore.Arazzo.Extensions;
using Bielu.AspNetCore.Arazzo.Scalar;
using Bielu.AspNetCore.Arazzo.Scalar.Runner;
using Bielu.AspNetCore.AsyncApi.Extensions;
using Bielu.AspNetCore.AsyncApi.Scalar.Broker;
using Bielu.AspNetCore.AsyncApi.Scalar.Broker.Kafka;
using ByteBard.AsyncAPI.Bindings.Kafka;
using Confluent.Kafka;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var kafka = builder.Configuration["Kafka:BootstrapServers"] ?? "localhost:9092";
var page = builder.Configuration["Sso:Page"] ?? "http://localhost:5291/scalar";
var issuer = builder.Configuration["Sso:Issuer"] ?? $"http://localhost:5292{SingleSignOn.Path}";

builder.Services.AddSingleton<IProducer<string, string>>(_ =>
    new ProducerBuilder<string, string>(new ProducerConfig
    {
        BootstrapServers = kafka,
        BrokerAddressFamily = Topics.AddressFamily,
    }).Build());
builder.Services.AddSingleton<ReportStore>();
builder.Services.AddSingleton<CaseStore>();
builder.Services.AddCors();
// Worker:Enabled=false leaves the pages' and the cases' messages unanswered, to see a workflow step time out.
if (builder.Configuration.GetValue("Worker:Enabled", true))
{
    builder.Services.AddHostedService(services => new ReportWorker(
        kafka,
        services.GetRequiredService<IProducer<string, string>>(),
        services.GetRequiredService<ReportStore>(),
        services.GetRequiredService<ILogger<ReportWorker>>()));
    builder.Services.AddHostedService(services => new CaseWorker(
        kafka,
        services.GetRequiredService<IProducer<string, string>>(),
        services.GetRequiredService<CaseStore>(),
        services.GetRequiredService<ILogger<CaseWorker>>()));
}

builder.Services.AddOpenApi(options =>
{
    // Any of the three lets a caller in. Declared, they show up in Scalar's Authentication section.
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["basic"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "basic", Description = "demo / demo" },
            ["bearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", Description = "The token signIn returns" },
            ["sso"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OpenIdConnect,
                OpenIdConnectUrl = new Uri($"{issuer}/.well-known/openid-configuration"),
                Description = $"Single sign-on: client ID `{SingleSignOn.ClientId}`, no secret, then demo / demo",
            },
        };
        document.Security =
        [
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("basic", document)] = [] },
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("bearer", document)] = [] },
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("sso", document)] = [] },
        ];
        return Task.CompletedTask;
    });
    // Signing in takes no credentials: an empty list, where leaving it out would mean the document's.
    options.AddOperationTransformer((operation, _, _) =>
    {
        if (operation.OperationId == "signIn")
        {
            operation.Security = [];
        }

        return Task.CompletedTask;
    });
});
builder.Services.AddAsyncApi(options =>
{
    options.AddServer("kafka", kafka, "kafka");
    options.WithInfo("Report events", "1.0.0").WithDefaultContentType("application/json");
    // Registered under the channel's name, a binding is attached to that channel.
    foreach (var topic in Topics.All)
    {
        options.AddChannelBinding(topic, new KafkaChannelBinding { Topic = topic, Partitions = 1, Replicas = 1 });
    }
});
builder.Services.AddArazzo(options => options.AddReportWorkflows().AddCaseWorkflows());

// Lets the Scalar page publish to and tail these topics, and no others.
builder.Services.AddScalarBrokerBridge(broker => broker
    .AllowChannels(Topics.All)
    .AddKafkaConnection("kafka", kafka, connection =>
    {
        connection.ConfigureProducer = producer => producer.BrokerAddressFamily = Topics.AddressFamily;
        // The bridge answers a tail request before its consumer has joined the topic, so with Latest (its default)
        // a message published right after the tail opens would be lost. Reading from the start can't miss it; the
        // reader sees older messages too, and picks its own by visitId.
        connection.ConfigureConsumer = consumer =>
        {
            consumer.BrokerAddressFamily = Topics.AddressFamily;
            consumer.AutoOffsetReset = AutoOffsetReset.Earliest;
        };
    }));

var app = builder.Build();

// Before the app takes requests: tailing a topic that doesn't exist ends the stream with an error.
await Topics.EnsureCreatedAsync(kafka);

app.UseCors();
app.MapOpenApi();
app.MapAsyncApi();
app.MapArazzo();
app.MapScalarArazzoAssets();
// Its own package: without it (and WithArazzoRunner below) the workflows are only shown.
app.MapScalarArazzoRunnerAssets();
// No authorization: the bridge allows anonymous callers in Development only. A real app would chain
// RequireAuthorization here, as the bridge can publish to the broker.
app.MapScalarBrokerAssets();
app.MapScalarApiReference(options => options
    // First and default: the workflows are what this example is about.
    .AddArazzoDocument("v1", "Workflows", isDefault: true)
    .AddDocument("v1", "Shop")
    .AddAsyncApiDocument("v1", "Events")
    .WithArazzo()
    .WithArazzoRunner()
    .WithBrokerClient());

// The issued tokens, kept in memory: they are gone when the app restarts.
var tokens = new ConcurrentDictionary<string, string>();

string IssueToken(string userName)
{
    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    tokens[token] = userName;
    return token;
}

app.MapSingleSignOn(issuer, page, IssueToken);

string? UserOf(string? authorization) => authorization?.Split(' ', 2) switch
{
    [var scheme, var token] when scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) => tokens.GetValueOrDefault(token),
    [var scheme, var pair] when scheme.Equals("Basic", StringComparison.OrdinalIgnoreCase)
        && pair == Convert.ToBase64String(Encoding.UTF8.GetBytes("demo:demo")) => "demo",
    _ => null,
};

app.MapPost("/sign-in", (SignInRequest request) =>
    {
        if (request is not { UserName: "demo", Password: "demo" })
        {
            return Results.Unauthorized();
        }

        return Results.Ok(new SignInResponse(IssueToken(request.UserName)));
    })
    .WithName("signIn")
    .WithSummary("Sign in (demo / demo)")
    .Produces<SignInResponse>()
    .Produces(StatusCodes.Status401Unauthorized);

app.MapGet("/pages/sales-report", async (
        [FromHeader(Name = "Authorization")] string? authorization,
        IProducer<string, string> producer,
        CancellationToken cancellationToken) =>
    {
        if (UserOf(authorization) is not { } userName)
        {
            return Results.Unauthorized();
        }

        // Opening the page is what asks for the report: the worker answers with a report.ready message.
        var opened = new PageOpened(Guid.NewGuid(), "sales-report", userName, DateTimeOffset.UtcNow);
        await producer.PublishAsync(Topics.PageOpened, opened.VisitId, opened, cancellationToken);
        return Results.Ok(new Page(opened.VisitId, "Sales report"));
    })
    .WithName("openPage")
    .WithSummary("Open the sales report page")
    .Produces<Page>()
    .Produces(StatusCodes.Status401Unauthorized);

app.MapGet("/reports/{visitId:guid}", (
        Guid visitId,
        [FromHeader(Name = "Authorization")] string? authorization,
        ReportStore reports) =>
    UserOf(authorization) is null ? Results.Unauthorized()
        : reports.Find(visitId) is { } report ? Results.Ok(report)
        : Results.NotFound())
    .WithName("getReport")
    .WithSummary("Get the report of a page visit")
    .Produces<ReportReady>()
    .Produces(StatusCodes.Status401Unauthorized)
    .Produces(StatusCodes.Status404NotFound);

app.MapCases(UserOf);

app.MapGet("/", () => Results.Redirect("/scalar")).ExcludeFromDescription();

app.Run();

internal sealed record SignInRequest(string UserName, string Password);

internal sealed record SignInResponse(string AccessToken);

internal sealed record Page(Guid VisitId, string Title);
