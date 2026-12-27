using System.Text.Json;
using System.Text.Json.Nodes;
using Bielu.Arazzo.Models;
using Bielu.AspNetCore.Arazzo.Services;

namespace ArazzoRunner;

/// <summary>The workflows to run from Scalar. Their inputs are filled in, so they run without typing anything.</summary>
internal static class Workflows
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Signs in with the workflow's userName and password, and keeps the token.</summary>
    public static void SignIn(ArazzoStepBuilder step) => step
        .Operation("signIn")
        .WithDescription("Sign in and keep the access token.")
        .Payload(new JsonObject { ["userName"] = null, ["password"] = null }, "application/json")
        .Replacement("/userName", "$inputs.userName")
        .Replacement("/password", "$inputs.password")
        .SuccessCriteria("$statusCode == 200")
        .OnFailure(new ArazzoFailureAction
        {
            Name = "badCredentials",
            Type = "end",
            Criteria = [new ArazzoCriterion { Condition = "$statusCode == 401" }],
        })
        .Output("token", "$response.body#/accessToken");

    public static ArazzoOptions AddReportWorkflows(this ArazzoOptions options)
    {
        options.WithInfo("Report workflows", "1.0.0");
        options.AddOpenApiSource("shop", "v1");
        options.AddAsyncApiSource("events", "v1");

        options.AddWorkflow("viewReport", workflow => workflow
            .WithSummary("Open the sales report")
            .WithDescription(
                "Signs in and opens the page over HTTP, waits for the two Kafka messages that follow, and gets the finished report.")
            .WithInputs<ViewReportInputs>(Json)
            .Step("signIn", SignIn)
            .Step("openPage", step => step
                .Operation("openPage")
                .WithDescription("Open the page, which publishes `page.opened`.")
                .Parameter("Authorization", "Bearer {$steps.signIn.outputs.token}", ArazzoParameterLocation.Header)
                .SuccessCriteria("$statusCode == 200")
                .Output("visitId", "$response.body#/visitId"))
            .Step("pageOpened", step => step
                .Channel("events", Topics.PageOpened, ArazzoStepAction.Receive)
                .WithDescription("See this visit's message on Kafka.")
                .WithCorrelationId("$steps.openPage.outputs.visitId")
                .WithTimeout(15_000))
            .Step("reportReady", step => step
                .Channel("events", Topics.ReportReady, ArazzoStepAction.Receive)
                .WithDescription("Wait for the worker to finish the report.")
                .WithCorrelationId("$steps.openPage.outputs.visitId")
                .WithTimeout(20_000)
                .SuccessCriteria("$message.payload#/status == 'Ready'"))
            .Step("getReport", step => step
                .Operation("getReport")
                .WithDescription("Get the finished report.")
                .Parameter("visitId", "$steps.openPage.outputs.visitId", ArazzoParameterLocation.Path)
                .Parameter("Authorization", "Bearer {$steps.signIn.outputs.token}", ArazzoParameterLocation.Header)
                .SuccessCriteria("$statusCode == 200")
                .Output("rows", "$response.body#/rows"))
            .Output("visitId", "$steps.openPage.outputs.visitId")
            .Output("rows", "$steps.getReport.outputs.rows"));

        // No sign-in and no Authorization header: the calls get the credentials entered in the Authentication section.
        options.AddWorkflow("viewReportAuthorized", workflow => workflow
            .WithSummary("Open the sales report, already authorized")
            .WithDescription(
                "The same page without a sign-in step. Fill in **Authentication** above first: `demo` / `demo`, or single sign-on.")
            .Step("openPage", step => step
                .Operation("openPage")
                .WithDescription("Open the page, which publishes `page.opened`.")
                .SuccessCriteria("$statusCode == 200")
                .Output("visitId", "$response.body#/visitId"))
            .Step("reportReady", step => step
                .Channel("events", Topics.ReportReady, ArazzoStepAction.Receive)
                .WithDescription("Wait for the worker to finish the report.")
                .WithCorrelationId("$steps.openPage.outputs.visitId")
                .WithTimeout(20_000)
                .SuccessCriteria("$message.payload#/status == 'Ready'"))
            .Step("getReport", step => step
                .Operation("getReport")
                .WithDescription("Get the finished report.")
                .Parameter("visitId", "$steps.openPage.outputs.visitId", ArazzoParameterLocation.Path)
                .SuccessCriteria("$statusCode == 200")
                .Output("rows", "$response.body#/rows"))
            .Output("rows", "$steps.getReport.outputs.rows"));

        options.AddWorkflow("requestReport", workflow => workflow
            .WithSummary("Request a report over Kafka")
            .WithDescription("Publishes `page.opened` itself, without the HTTP API, and waits for the report.")
            .WithInputs<RequestReportInputs>(Json)
            .Step("requestReport", step => step
                .Channel("events", Topics.PageOpened, ArazzoStepAction.Send)
                .WithDescription("Publish the message the page would.")
                .Payload(
                    new JsonObject
                    {
                        ["visitId"] = null,
                        ["page"] = "sales-report",
                        ["userName"] = "demo",
                        ["openedAt"] = "2026-01-01T00:00:00Z",
                    },
                    "application/json")
                .Replacement("/visitId", "$inputs.visitId"))
            .Step("reportReady", step => step
                .Channel("events", Topics.ReportReady, ArazzoStepAction.Receive)
                .WithDescription("Wait for the worker to finish the report.")
                .WithCorrelationId("$inputs.visitId")
                .WithTimeout(20_000)
                .SuccessCriteria("$message.payload#/status == 'Ready'")
                .Output("rows", "$message.payload#/rows"))
            .Output("rows", "$steps.reportReady.outputs.rows"));

        // The schema generated from the record can't say that the password is one, so a form would show it.
        options.AddDocumentTransformer((document, _, _) =>
        {
            foreach (var workflow in document.Workflows)
            {
                if (workflow.Inputs?["properties"]?["password"] is JsonObject password)
                {
                    password["format"] = "password";
                }
            }

            return Task.CompletedTask;
        });

        return options;
    }
}

internal sealed record ViewReportInputs(string UserName = "demo", string Password = "demo");

// Without a default: the form fills in a new one for each run, which its reply is matched on.
internal sealed record RequestReportInputs(Guid VisitId);
