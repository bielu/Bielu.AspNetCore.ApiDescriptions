using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Bielu.Arazzo.Models;
using Bielu.AspNetCore.Arazzo.Services;
using Bielu.AspNetCore.AsyncApi.Attributes;
using Confluent.Kafka;
using Microsoft.AspNetCore.Mvc;

namespace ArazzoRunner;

internal sealed record Case(Guid CaseId, string Subject, string Status, string? Priority = null, decimal? Amount = null, string? Reason = null);

internal sealed record NewCase(string Subject);

internal sealed record CasePriorityChoice(string Priority);

internal sealed record CaseRejection(string? Reason);

internal sealed record CaseResolutionChoice(string Resolution);

internal sealed record CaseCreated(Guid CaseId, string Subject, DateTimeOffset CreatedAt);

internal sealed record CaseDetailsAdded(Guid CaseId, string Customer, decimal Amount, string Risk, DateTimeOffset AddedAt);

internal sealed record CaseClosed(Guid CaseId, string Status, string? Reason, DateTimeOffset ClosedAt);

/// <summary>The Kafka messages about cases, as described in the AsyncAPI document.</summary>
[AsyncApi]
internal sealed class CaseEvents
{
    private const string CaseId = "$message.payload#/caseId";

    [Channel(Topics.CaseCreated, Description = "Cases opened by users.", Servers = ["kafka"])]
    [Message(typeof(CaseCreated), Title = "Case created", ContentType = "application/json", CorrelationIdLocation = CaseId)]
    [SendOperation(typeof(CaseCreated), OperationId = "publishCaseCreated")]
    public void CaseCreatedEvent()
    {
    }

    [Channel(Topics.CaseDetailsAdded, Description = "What was found out about a case, for someone to decide on.", Servers = ["kafka"])]
    [Message(typeof(CaseDetailsAdded), Title = "Case details added", ContentType = "application/json", CorrelationIdLocation = CaseId)]
    [ReceiveOperation(typeof(CaseDetailsAdded), OperationId = "onCaseDetailsAdded")]
    public void CaseDetailsAddedEvent()
    {
    }

    [Channel(Topics.CaseClosed, Description = "Cases approved, rejected or resolved.", Servers = ["kafka"])]
    [Message(typeof(CaseClosed), Title = "Case closed", ContentType = "application/json", CorrelationIdLocation = CaseId)]
    [ReceiveOperation(typeof(CaseClosed), OperationId = "onCaseClosed")]
    public void CaseClosedEvent()
    {
    }
}

/// <summary>The cases, kept in memory: they are gone when the app restarts.</summary>
internal sealed class CaseStore
{
    public const string New = "New";
    public const string AwaitingDecision = "AwaitingDecision";

    private readonly ConcurrentDictionary<Guid, Case> _cases = new();

    public Case? Find(Guid caseId) => _cases.GetValueOrDefault(caseId);

    public void Add(Case created) => _cases[created.CaseId] = created;

    /// <summary>
    /// Changes a case, or returns <see langword="null" /> when it isn't there or no longer <paramref name="from" />:
    /// of two people deciding at once, one gets to.
    /// </summary>
    public Case? Change(Guid caseId, string? from, Func<Case, Case> change)
    {
        while (_cases.TryGetValue(caseId, out var current) && (from is null || current.Status == from))
        {
            var changed = change(current);
            if (_cases.TryUpdate(caseId, changed, current))
            {
                return changed;
            }
        }

        return null;
    }
}

/// <summary>Looks into every new case and announces what it found: from then on, someone can decide.</summary>
internal sealed class CaseWorker(
    string bootstrapServers, IProducer<string, string> producer, CaseStore cases, ILogger<CaseWorker> logger)
    : TopicWorker<CaseCreated>(bootstrapServers, Topics.CaseCreated, "case-worker", logger)
{
    protected override async Task HandleAsync(CaseCreated created, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);

        var amount = Random.Shared.Next(50, 5_000);
        // The message comes again when its answer couldn't be published: the case has its details by then, and they are
        // announced as they are.
        var found = cases.Change(created.CaseId, CaseStore.New, added => added with { Status = CaseStore.AwaitingDecision, Amount = amount })
            ?? cases.Find(created.CaseId);
        // Not there after a restart, when the message is older than the app, or decided on already.
        if (found is not { Status: CaseStore.AwaitingDecision, Amount: { } known })
        {
            return;
        }

        var details = new CaseDetailsAdded(created.CaseId, "Contoso Ltd", known, known > 2_000 ? "High" : "Low", DateTimeOffset.UtcNow);
        await producer.PublishAsync(Topics.CaseDetailsAdded, details.CaseId, details, cancellationToken);
    }
}

internal static class Cases
{
    private static readonly string[] Priorities = ["low", "normal", "urgent"];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <param name="app">The app to add the endpoints to.</param>
    /// <param name="userOf">Who an Authorization header is from, if anyone.</param>
    public static void MapCases(this WebApplication app, Func<string?, string?> userOf)
    {
        var cases = app.MapGroup("/cases")
            .AddEndpointFilter(async (context, next) =>
                userOf(context.HttpContext.Request.Headers.Authorization) is null ? Results.Unauthorized() : await next(context));

        cases.MapPost("/", async (NewCase request, CaseStore store, IProducer<string, string> producer, CancellationToken cancellationToken) =>
            {
                var created = new Case(Guid.NewGuid(), request.Subject, CaseStore.New);
                store.Add(created);
                await producer.PublishAsync(
                    Topics.CaseCreated, created.CaseId, new CaseCreated(created.CaseId, created.Subject, DateTimeOffset.UtcNow), cancellationToken);
                return Results.Created($"/cases/{created.CaseId}", created);
            })
            .WithName("createCase")
            .WithSummary("Open a case, which publishes case.created")
            .Produces<Case>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status401Unauthorized);

        cases.MapGet("/{caseId:guid}", (Guid caseId, CaseStore store) =>
                store.Find(caseId) is { } found ? Results.Ok(found) : Results.NotFound())
            .WithName("getCase")
            .WithSummary("Get a case")
            .Produces<Case>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        cases.MapPut("/{caseId:guid}/priority", (Guid caseId, CasePriorityChoice request, CaseStore store) =>
                !Priorities.Contains(request.Priority) ? Results.BadRequest()
                : store.Change(caseId, null, found => found with { Priority = request.Priority }) is { } changed ? Results.Ok(changed)
                : Results.NotFound())
            .WithName("setCasePriority")
            .WithSummary("Set a case's priority: low, normal or urgent")
            .Produces<Case>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        cases.MapPost("/{caseId:guid}/approval", (Guid caseId, CaseStore store, IProducer<string, string> producer, CancellationToken cancellationToken) =>
                CloseAsync(caseId, "Approved", null, store, producer, cancellationToken))
            .WithName("approveCase")
            .WithSummary("Approve a case, which publishes case.closed")
            .Produces<Case>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status409Conflict);

        cases.MapPost("/{caseId:guid}/rejection", (Guid caseId, [FromBody] CaseRejection request, CaseStore store, IProducer<string, string> producer, CancellationToken cancellationToken) =>
                CloseAsync(caseId, "Rejected", request.Reason, store, producer, cancellationToken))
            .WithName("rejectCase")
            .WithSummary("Reject a case, which publishes case.closed")
            .Produces<Case>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status409Conflict);

        cases.MapPost("/{caseId:guid}/resolution", async (Guid caseId, CaseResolutionChoice request, CaseStore store, IProducer<string, string> producer, CancellationToken cancellationToken) =>
                request.Resolution switch
                {
                    "refund" => await CloseAsync(caseId, "Refunded", null, store, producer, cancellationToken),
                    "replacement" => await CloseAsync(caseId, "Replaced", null, store, producer, cancellationToken),
                    "voucher" => await CloseAsync(caseId, "Compensated", null, store, producer, cancellationToken),
                    _ => Results.BadRequest(),
                })
            .WithName("resolveCase")
            .WithSummary("Resolve a case with a refund, a replacement or a voucher, which publishes case.closed")
            .Produces<Case>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status409Conflict);
    }

    // 409 before the details are in, and for a second decision.
    private static async Task<IResult> CloseAsync(
        Guid caseId, string status, string? reason, CaseStore store, IProducer<string, string> producer, CancellationToken cancellationToken)
    {
        if (store.Change(caseId, CaseStore.AwaitingDecision, found => found with { Status = status, Reason = reason }) is not { } closed)
        {
            return Results.Conflict();
        }

        await producer.PublishAsync(Topics.CaseClosed, caseId, new CaseClosed(caseId, status, reason, DateTimeOffset.UtcNow), cancellationToken);
        return Results.Ok(closed);
    }

    /// <summary>Workflows that stop to ask: the runner shows the question of a step's <c>x-ask</c> and waits for the answer.</summary>
    public static ArazzoOptions AddCaseWorkflows(this ArazzoOptions options)
    {
        options.AddWorkflow("reviewCase", workflow => workflow
            .WithSummary("Approve or reject a case")
            .WithDescription(
                "Opens a case and waits for its details to arrive over Kafka. Then **you** decide: the run goes on with the call for your answer.")
            .WithInputs<ReviewCaseInputs>(Json)
            .Step("signIn", Workflows.SignIn)
            .Step("createCase", CreateCase)
            .Step("detailsAdded", step => DetailsAdded(step, "decision", "reason")
                .OnSuccess(GoTo("approved", "approveCase", "$inputs.decision == 'approve'"))
                .OnSuccess(GoTo("rejected", "rejectCase", "$inputs.decision == 'reject'")))
            .Step("approveCase", step => step
                .Operation("approveCase")
                .WithDescription("Approve it.")
                .Parameter("caseId", "$steps.createCase.outputs.caseId", ArazzoParameterLocation.Path)
                .Parameter("Authorization", "Bearer {$steps.signIn.outputs.token}", ArazzoParameterLocation.Header)
                .SuccessCriteria("$statusCode == 200")
                // Past the other answer's step.
                .OnSuccess(GoTo("decided", "caseClosed")))
            .Step("rejectCase", step => step
                .Operation("rejectCase")
                .WithDescription("Reject it, with your reason.")
                .Parameter("caseId", "$steps.createCase.outputs.caseId", ArazzoParameterLocation.Path)
                .Parameter("Authorization", "Bearer {$steps.signIn.outputs.token}", ArazzoParameterLocation.Header)
                .Payload(new JsonObject { ["reason"] = null }, "application/json")
                .Replacement("/reason", "$inputs.reason")
                .SuccessCriteria("$statusCode == 200"))
            .Step("caseClosed", step => step
                .Channel("events", Topics.CaseClosed, ArazzoStepAction.Receive)
                .WithDescription("See the decision on Kafka.")
                .WithCorrelationId("$steps.createCase.outputs.caseId")
                .WithTimeout(15_000)
                .Output("status", "$message.payload#/status"))
            .Output("caseId", "$steps.createCase.outputs.caseId")
            .Output("status", "$steps.caseClosed.outputs.status"));

        options.AddWorkflow("prioritizeCase", workflow => workflow
            .WithSummary("Pick a case's priority")
            .WithDescription("Opens a case and asks how urgent it is. The button you click is sent with the next HTTP call.")
            .WithInputs<PrioritizeCaseInputs>(Json)
            .Step("signIn", Workflows.SignIn)
            .Step("createCase", step =>
            {
                CreateCase(step);
                step.WithExtension("x-ask", Ask("How urgent is “{$inputs.subject}”?", "priority"));
            })
            .Step("setPriority", step => step
                .Operation("setCasePriority")
                .WithDescription("Send the priority you picked.")
                .Parameter("caseId", "$steps.createCase.outputs.caseId", ArazzoParameterLocation.Path)
                .Parameter("Authorization", "Bearer {$steps.signIn.outputs.token}", ArazzoParameterLocation.Header)
                .Payload(new JsonObject { ["priority"] = null }, "application/json")
                .Replacement("/priority", "$inputs.priority")
                .SuccessCriteria("$statusCode == 200")
                .Output("priority", "$response.body#/priority"))
            .Output("caseId", "$steps.createCase.outputs.caseId")
            .Output("priority", "$steps.setPriority.outputs.priority"));

        options.AddWorkflow("resolveCase", workflow => workflow
            .WithSummary("Resolve a case")
            .WithDescription(
                "Opens a case over HTTP, waits for its details to arrive over Kafka, and asks how to resolve it. The button you click is sent with one HTTP call.")
            .WithInputs<ResolveCaseInputs>(Json)
            .Step("signIn", Workflows.SignIn)
            .Step("createCase", CreateCase)
            .Step("detailsAdded", step => DetailsAdded(step, "resolution"))
            .Step("resolve", step => step
                .Operation("resolveCase")
                .WithDescription("Send the resolution you picked.")
                .Parameter("caseId", "$steps.createCase.outputs.caseId", ArazzoParameterLocation.Path)
                .Parameter("Authorization", "Bearer {$steps.signIn.outputs.token}", ArazzoParameterLocation.Header)
                .Payload(new JsonObject { ["resolution"] = null }, "application/json")
                .Replacement("/resolution", "$inputs.resolution")
                .SuccessCriteria("$statusCode == 200")
                .Output("status", "$response.body#/status"))
            .Output("caseId", "$steps.createCase.outputs.caseId")
            .Output("status", "$steps.resolve.outputs.status"));

        return options;
    }

    private static ArazzoStepBuilder DetailsAdded(ArazzoStepBuilder step, params string[] askFor) => step
        .Channel("events", Topics.CaseDetailsAdded, ArazzoStepAction.Receive)
        .WithDescription("Wait for the case's details, then ask for a decision.")
        .WithCorrelationId("$steps.createCase.outputs.caseId")
        .WithTimeout(20_000)
        .Output("customer", "$message.payload#/customer")
        .Output("amount", "$message.payload#/amount")
        .Output("risk", "$message.payload#/risk")
        .WithExtension("x-ask", Ask(
            """
            New details for “{$inputs.subject}”:
            {$steps.detailsAdded.outputs.customer} asks for {$steps.detailsAdded.outputs.amount} EUR. Risk: {$steps.detailsAdded.outputs.risk}.
            """,
            askFor));

    private static void CreateCase(ArazzoStepBuilder step) => step
        .Operation("createCase")
        .WithDescription("Open the case.")
        .Parameter("Authorization", "Bearer {$steps.signIn.outputs.token}", ArazzoParameterLocation.Header)
        .Payload(new JsonObject { ["subject"] = null }, "application/json")
        .Replacement("/subject", "$inputs.subject")
        .SuccessCriteria("$statusCode == 201")
        .Output("caseId", "$response.body#/caseId");

    // The inputs are the workflow's own; the step's extension only says when to ask for them.
    private static JsonObject Ask(string message, params string[] inputs) => new()
    {
        ["message"] = message,
        ["inputs"] = new JsonArray([.. inputs.Select(input => JsonValue.Create(input))]),
    };

    private static ArazzoSuccessAction GoTo(string name, string stepId, string? condition = null) => new()
    {
        Name = name,
        Type = "goto",
        StepId = stepId,
        Criteria = condition is null ? [] : [new ArazzoCriterion { Condition = condition }],
    };
}

[JsonConverter(typeof(JsonStringEnumConverter<CaseDecision>))]
internal enum CaseDecision
{
    [JsonStringEnumMemberName("approve")]
    Approve,

    [JsonStringEnumMemberName("reject")]
    Reject,
}

[JsonConverter(typeof(JsonStringEnumConverter<CasePriority>))]
internal enum CasePriority
{
    [JsonStringEnumMemberName("low")]
    Low,

    [JsonStringEnumMemberName("normal")]
    Normal,

    [JsonStringEnumMemberName("urgent")]
    Urgent,
}

[JsonConverter(typeof(JsonStringEnumConverter<CaseResolution>))]
internal enum CaseResolution
{
    [JsonStringEnumMemberName("refund")]
    Refund,

    [JsonStringEnumMemberName("replacement")]
    Replacement,

    [JsonStringEnumMemberName("voucher")]
    Voucher,
}

// Decision, Priority and Resolution have no default, so a runner has to ask for them.
internal sealed record ReviewCaseInputs(
    CaseDecision Decision, string? Reason = null, string Subject = "Refund for order 1042", string UserName = "demo", string Password = "demo");

internal sealed record PrioritizeCaseInputs(
    CasePriority Priority, string Subject = "Broken login page", string UserName = "demo", string Password = "demo");

internal sealed record ResolveCaseInputs(
    CaseResolution Resolution, string Subject = "Damaged parcel", string UserName = "demo", string Password = "demo");
