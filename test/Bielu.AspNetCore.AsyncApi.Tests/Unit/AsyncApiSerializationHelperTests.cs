using System.Text.Json.Nodes;
using Bielu.AspNetCore.AsyncApi.Services;
using ByteBard.AsyncAPI.Models;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Tests.Unit;

/// <summary>
/// Unit tests for AsyncApiSerializationHelper.
/// Validates that serialization methods produce correct output format.
/// </summary>
public class AsyncApiSerializationHelperTests
{
    private static AsyncApiDocument CreateSimpleDocument()
    {
        return new AsyncApiDocument
        {
            Info = new AsyncApiInfo
            {
                Title = "Test API",
                Version = "1.0.0"
            }
        };
    }

    [Fact]
    public void SerializeV2ToJson_NonAsciiAndHtmlCharacters_AreWrittenUnescaped()
    {
        // Arrange
        var document = new AsyncApiDocument { Info = new AsyncApiInfo { Title = "Café <lights> + more", Version = "1.0.0" } };

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        result.ShouldContain("Café <lights> + more");
    }

    [Fact]
    public void SerializeV2ToJson_IsIndentedLikeV3()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert: ByteBard's writer indents, as for 3.x; 2.x used to be re-minified onto one line.
        result.Split('\n').Length.ShouldBeGreaterThan(3);
    }

    [Fact]
    public void SerializeV2ToJson_ProducesNonEmptyJson()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        result.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void SerializeV2ToJson_ContainsAsyncApiVersionField()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        result.ShouldContain("asyncapi");
    }

    [Fact]
    public void SerializeV2ToJson_ContainsInfoSection()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        result.ShouldContain("info");
        result.ShouldContain("Test API");
    }

    [Fact]
    public void SerializeV3ToJson_ProducesNonEmptyJson()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV3ToJson(document);

        // Assert
        result.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void SerializeV3ToJson_ContainsAsyncApiVersionField()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV3ToJson(document);

        // Assert
        result.ShouldContain("asyncapi");
    }

    [Fact]
    public void SerializeV2ToYaml_ProducesNonEmptyOutput()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToYaml(document);

        // Assert
        result.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void SerializeV3ToYaml_ProducesNonEmptyOutput()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV3ToYaml(document);

        // Assert
        result.ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("json")]
    [InlineData("yaml")]
    public void SerializeV3_ModelDeclaresAnotherVersion_WritesTheWritersVersion(string format)
    {
        // Arrange: a merged document keeps the version of a source document.
        var document = CreateSimpleDocument();
        document.Asyncapi = "2.6.0";

        // Act
        var result = format == "json"
            ? AsyncApiSerializationHelper.SerializeV3ToJson(document)
            : AsyncApiSerializationHelper.SerializeV3ToYaml(document);

        // Assert
        result.ShouldContain("3.1.0");
        result.ShouldNotContain("2.6.0");
    }

    [Fact]
    public void SerializeV3ToJson_DeclaredVersion_ReplacesTheWritersVersion()
    {
        // Act
        var result = AsyncApiSerializationHelper.SerializeV3ToJson(CreateSimpleDocument(), "3.0.0");

        // Assert
        result.ShouldContain("\"asyncapi\": \"3.0.0\"");
        result.ShouldNotContain("3.1.0");
    }

    [Fact]
    public void SerializeV3ToYaml_ContainsAsyncApiField()
    {
        // Arrange
        var document = CreateSimpleDocument();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV3ToYaml(document);

        // Assert
        result.ShouldContain("asyncapi");
    }

    /// <summary>
    /// A channel carrying <paramref name="messageKeys"/>, each sent (or received) by an operation of its own, as
    /// generators that document one operation per route (Wolverine's) build it.
    /// </summary>
    private static AsyncApiDocument CreateDocumentWithOperationPerMessage(
        AsyncApiAction action, params (string MessageKey, string? Summary)[] messageKeys)
    {
        var document = CreateSimpleDocument();
        var channel = new AsyncApiChannel { Address = "orders" };
        document.Channels["orders"] = channel;
        foreach (var (messageKey, summary) in messageKeys)
        {
            document.Components.Messages[messageKey] = new AsyncApiMessage { Name = messageKey };
            channel.Messages[messageKey] = new AsyncApiMessageReference($"#/components/messages/{messageKey}");
            document.Operations[$"{action}.{messageKey}"] = new AsyncApiOperation
            {
                Action = action,
                Summary = summary,
                Channel = new AsyncApiChannelReference("#/channels/orders"),
                Messages = [new AsyncApiMessageReference($"#/channels/orders/messages/{messageKey}")],
            };
        }

        return document;
    }

    private static JsonNode V2Operation(string json, string operation) =>
        JsonNode.Parse(json)!["channels"]!["orders"]![operation]!;

    private static List<string> OneOfReferences(JsonNode operation) =>
        operation["message"]!["oneOf"]!.AsArray().Select(message => message!["$ref"]!.GetValue<string>()).ToList();

    [Theory]
    [InlineData(AsyncApiAction.Send, "subscribe")]
    [InlineData(AsyncApiAction.Receive, "publish")]
    public void SerializeV2ToJson_ChannelWithOperationPerMessage_WritesEveryMessageAsOneOf(AsyncApiAction action, string v2Operation)
    {
        // Arrange
        var document = CreateDocumentWithOperationPerMessage(action, ("placed", null), ("cancelled", null), ("shipped", null));

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        OneOfReferences(V2Operation(result, v2Operation)).ShouldBe(
        [
            "#/components/messages/placed",
            "#/components/messages/cancelled",
            "#/components/messages/shipped",
        ]);
    }

    [Fact]
    public void SerializeV2ToYaml_ChannelWithOperationPerMessage_WritesEveryMessageAsOneOf()
    {
        // Arrange
        var document = CreateDocumentWithOperationPerMessage(AsyncApiAction.Send, ("placed", null), ("cancelled", null));

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToYaml(document);

        // Assert
        result.ShouldContain("oneOf:");
        result.ShouldContain("#/components/messages/placed");
        result.ShouldContain("#/components/messages/cancelled");
    }

    [Fact]
    public void SerializeV2ToJson_ChannelWithOneOperation_WritesItsMessageAsAReference()
    {
        // Arrange
        var document = CreateDocumentWithOperationPerMessage(AsyncApiAction.Send, ("placed", "An order was placed."));

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        var subscribe = V2Operation(result, "subscribe");
        subscribe["summary"]!.GetValue<string>().ShouldBe("An order was placed.");
        subscribe["message"]!["$ref"]!.GetValue<string>().ShouldBe("#/components/messages/placed");
    }

    [Fact]
    public void SerializeV2ToJson_OperationsWithDifferentSummaries_LeavesTheSummaryOut()
    {
        // Arrange: the summary of one message's operation would describe all of them.
        var document = CreateDocumentWithOperationPerMessage(
            AsyncApiAction.Send, ("placed", "An order was placed."), ("cancelled", "An order was cancelled."));

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        V2Operation(result, "subscribe").AsObject().ContainsKey("summary").ShouldBeFalse();
    }

    [Fact]
    public void SerializeV2ToJson_OperationsWithTheSameSummary_KeepsTheSummary()
    {
        // Arrange
        var document = CreateDocumentWithOperationPerMessage(
            AsyncApiAction.Send, ("placed", "Order events."), ("cancelled", "Order events."));

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        V2Operation(result, "subscribe")["summary"]!.GetValue<string>().ShouldBe("Order events.");
    }

    [Fact]
    public void SerializeV2ToJson_OperationWithoutMessages_WritesEveryChannelMessage()
    {
        // Arrange: an operation without messages carries all of its channel's.
        var document = CreateDocumentWithOperationPerMessage(AsyncApiAction.Send, ("placed", null), ("cancelled", null));
        document.Operations[$"{AsyncApiAction.Send}.cancelled"].Messages.Clear();

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        OneOfReferences(V2Operation(result, "subscribe")).ShouldBe(
            ["#/components/messages/placed", "#/components/messages/cancelled"]);
    }

    [Fact]
    public void SerializeV2ToJson_OperationReferenceAheadOfTheOperations_WritesItsTargetsAndTheirMessages()
    {
        // Arrange: a reference on the same channel and action comes first, which the 2.x writer would pick
        var document = CreateDocumentWithOperationPerMessage(AsyncApiAction.Send, ("placed", null), ("cancelled", null));
        var channel = document.Channels["orders"];
        document.Components.Messages["shipped"] = new AsyncApiMessage { Name = "shipped" };
        channel.Messages["shipped"] = new AsyncApiMessageReference("#/components/messages/shipped");
        document.Components.Operations["shipShipment"] = new AsyncApiOperation
        {
            Action = AsyncApiAction.Send,
            Channel = new AsyncApiChannelReference("#/channels/orders"),
            Messages = [new AsyncApiMessageReference("#/channels/orders/messages/shipped")],
        };
        var operations = document.Operations.ToList();
        document.Operations.Clear();
        document.Operations["shipped"] = new AsyncApiOperationReference("#/components/operations/shipShipment");
        foreach (var (key, operation) in operations)
        {
            document.Operations[key] = operation;
        }

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        OneOfReferences(V2Operation(result, "subscribe")).ShouldBe(
        [
            "#/components/messages/shipped",
            "#/components/messages/placed",
            "#/components/messages/cancelled",
        ]);
    }

    /// <summary>Requires <paramref name="scheme"/> on the operation sending <paramref name="messageKey"/>.</summary>
    private static void RequireSecurity(AsyncApiDocument document, string messageKey, string scheme)
    {
        document.Components.SecuritySchemes[scheme] = new AsyncApiSecurityScheme
        {
            Type = SecuritySchemeType.HttpApiKey,
            Name = scheme,
            In = ParameterLocation.Header,
        };
        document.Operations[$"{AsyncApiAction.Send}.{messageKey}"].Security =
            [new AsyncApiSecuritySchemeReference($"#/components/securitySchemes/{scheme}")];
    }

    [Fact]
    public void SerializeV2ToJson_OperationsWithDifferentSecurity_DoesNotListAMessageUnderAnotherOperationsSecurity()
    {
        // Arrange
        var document = CreateDocumentWithOperationPerMessage(AsyncApiAction.Send, ("placed", null), ("cancelled", null), ("shipped", null));
        RequireSecurity(document, "placed", "orderKey");
        RequireSecurity(document, "cancelled", "adminKey");
        RequireSecurity(document, "shipped", "orderKey");

        // Act
        var subscribe = V2Operation(AsyncApiSerializationHelper.SerializeV2ToJson(document), "subscribe");

        // Assert: only the messages whose operations require what the first one does
        OneOfReferences(subscribe).ShouldBe(["#/components/messages/placed", "#/components/messages/shipped"]);
        subscribe["security"]!.ToJsonString().ShouldContain("orderKey");
        subscribe["security"]!.ToJsonString().ShouldNotContain("adminKey");
    }

    [Fact]
    public void SerializeV2ToJson_OperationsWithTheSameSecurity_WritesEveryMessageWithIt()
    {
        // Arrange
        var document = CreateDocumentWithOperationPerMessage(AsyncApiAction.Send, ("placed", null), ("cancelled", null));
        RequireSecurity(document, "placed", "orderKey");
        RequireSecurity(document, "cancelled", "orderKey");

        // Act
        var subscribe = V2Operation(AsyncApiSerializationHelper.SerializeV2ToJson(document), "subscribe");

        // Assert
        OneOfReferences(subscribe).ShouldBe(["#/components/messages/placed", "#/components/messages/cancelled"]);
        subscribe["security"]!.ToJsonString().ShouldContain("orderKey");
    }

    [Fact]
    public void SerializeV2ToJson_OperationsSharingAMessage_WritesItOnce()
    {
        // Arrange
        var document = CreateDocumentWithOperationPerMessage(AsyncApiAction.Send, ("placed", null), ("cancelled", null));
        document.Operations["again.placed"] = new AsyncApiOperation
        {
            Action = AsyncApiAction.Send,
            Channel = new AsyncApiChannelReference("#/channels/orders"),
            Messages = [new AsyncApiMessageReference("#/channels/orders/messages/placed")],
        };

        // Act
        var result = AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        OneOfReferences(V2Operation(result, "subscribe")).ShouldBe(
            ["#/components/messages/placed", "#/components/messages/cancelled"]);
    }

    [Fact]
    public void SerializeV2ToJson_ChannelWithOperationPerMessage_LeavesTheDocumentUnchanged()
    {
        // Arrange
        var document = CreateDocumentWithOperationPerMessage(AsyncApiAction.Send, ("placed", "Placed."), ("cancelled", "Cancelled."));
        var operations = document.Operations.ToList();

        // Act
        AsyncApiSerializationHelper.SerializeV2ToJson(document);

        // Assert
        document.Operations.ToList().ShouldBe(operations);
        var first = document.Operations[$"{AsyncApiAction.Send}.placed"];
        first.Summary.ShouldBe("Placed.");
        first.Messages.Count.ShouldBe(1);
    }
}
