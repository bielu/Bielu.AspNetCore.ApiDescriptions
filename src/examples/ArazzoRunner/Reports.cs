using System.Collections.Concurrent;
using System.Text.Json;
using Bielu.AspNetCore.AsyncApi.Attributes;
using Confluent.Kafka;
using Confluent.Kafka.Admin;

namespace ArazzoRunner;

internal sealed record PageOpened(Guid VisitId, string Page, string UserName, DateTimeOffset OpenedAt);

internal sealed record ReportReady(Guid VisitId, string Status, int Rows, DateTimeOffset ReadyAt);

/// <summary>The app's Kafka topics, as described in its AsyncAPI document.</summary>
[AsyncApi]
internal sealed class ReportEvents
{
    // Where a message carries the value a workflow step's correlationId is compared with.
    private const string VisitId = "$message.payload#/visitId";

    [Channel(Topics.PageOpened, Description = "Pages opened by signed-in users.", Servers = ["kafka"])]
    [Message(typeof(PageOpened), Title = "Page opened", ContentType = "application/json", CorrelationIdLocation = VisitId)]
    [SendOperation(typeof(PageOpened), OperationId = "publishPageOpened")]
    public void PageOpenedEvent()
    {
    }

    [Channel(Topics.ReportReady, Description = "Reports made for an opened page.", Servers = ["kafka"])]
    [Message(typeof(ReportReady), Title = "Report ready", ContentType = "application/json", CorrelationIdLocation = VisitId)]
    [ReceiveOperation(typeof(ReportReady), OperationId = "onReportReady")]
    public void ReportReadyEvent()
    {
    }
}

internal static class Topics
{
    public const string PageOpened = "page.opened";
    public const string ReportReady = "report.ready";
    public const string CaseCreated = "case.created";
    public const string CaseDetailsAdded = "case.details-added";
    public const string CaseClosed = "case.closed";

    public static readonly string[] All = [PageOpened, ReportReady, CaseCreated, CaseDetailsAdded, CaseClosed];

    // Windows resolves localhost to ::1 first, and a container published on 127.0.0.1 only doesn't answer there:
    // every new connection would lose two seconds before trying IPv4.
    public const BrokerAddressFamily AddressFamily = BrokerAddressFamily.V4;

    /// <summary>Creates the topics that don't exist yet, or fails with how to start a broker.</summary>
    public static async Task EnsureCreatedAsync(string bootstrapServers)
    {
        using var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrapServers, BrokerAddressFamily = AddressFamily }).Build();
        try
        {
            // Fails within seconds when there is no broker, where creating a topic would wait for a minute.
            admin.GetMetadata(TimeSpan.FromSeconds(5));
            await admin.CreateTopicsAsync(
                All.Select(topic => new TopicSpecification { Name = topic, NumPartitions = 1, ReplicationFactor = 1 }),
                new CreateTopicsOptions { OperationTimeout = TimeSpan.FromSeconds(10) });
        }
        catch (CreateTopicsException exception) when (
            exception.Results.All(result => result.Error.Code is ErrorCode.NoError or ErrorCode.TopicAlreadyExists))
        {
        }
        catch (KafkaException exception) when (exception is not CreateTopicsException)
        {
            throw new InvalidOperationException(
                $"Kafka is not reachable at {bootstrapServers} ({exception.Error.Reason}). "
                + "Start a broker with: docker run -d -p 127.0.0.1:9092:9092 apache/kafka:4.4.0",
                exception);
        }
    }
}

internal static class KafkaJson
{
    // camelCase, like the payload schemas in the AsyncAPI document.
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static Task PublishAsync<T>(
        this IProducer<string, string> producer, string topic, Guid id, T message, CancellationToken cancellationToken) =>
        producer.ProduceAsync(
            topic,
            new Message<string, string> { Key = id.ToString(), Value = JsonSerializer.Serialize(message, Options) },
            cancellationToken);
}

/// <summary>The finished reports, by visit.</summary>
internal sealed class ReportStore
{
    private readonly ConcurrentDictionary<Guid, ReportReady> _reports = new();

    public ReportReady? Find(Guid visitId) => _reports.GetValueOrDefault(visitId);

    // Overwrites: the requestReport workflow asks for the same visit's report every time it runs.
    public void Save(ReportReady report) => _reports[report.VisitId] = report;
}

/// <summary>Handles every message of a topic, one after the other.</summary>
internal abstract class TopicWorker<TMessage>(string bootstrapServers, string topic, string groupId, ILogger logger) : BackgroundService
    where TMessage : class
{
    protected abstract Task HandleAsync(TMessage message, CancellationToken cancellationToken);

    // Consume blocks, so the loop gets a thread of its own instead of holding up the app's start.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.Run(() => RunAsync(stoppingToken), stoppingToken);

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        using var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig
        {
            BootstrapServers = bootstrapServers,
            BrokerAddressFamily = Topics.AddressFamily,
            GroupId = groupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            // A message counts as read once it is handled, so one the app was stopped at comes again.
            EnableAutoOffsetStore = false,
            // After the app is killed (a debugger's stop), the group waits for the lost worker this long before a
            // new one gets messages; the default 45 s is longer than the workflow's steps wait.
            SessionTimeoutMs = 6_000,
            HeartbeatIntervalMs = 2_000,
        }).Build();
        consumer.Subscribe(topic);

        try
        {
            while (true)
            {
                ConsumeResult<string, string>? received = null;
                try
                {
                    received = consumer.Consume(stoppingToken);
                    if (received.Message.Value is { } json
                        && JsonSerializer.Deserialize<TMessage>(json, KafkaJson.Options) is { } message)
                    {
                        await HandleAsync(message, stoppingToken);
                    }

                    consumer.StoreOffset(received);
                }
                catch (ProduceException<string, string> exception)
                {
                    // Someone waits for the answer, so handle the message again rather than go on to the next.
                    logger.LogWarning(
                        exception, "Could not publish {Id} to {AnswerTopic} for a {Topic} message; trying again",
                        // Of the answer: a message published from the browser may have no key.
                        exception.DeliveryResult.Message.Key, exception.DeliveryResult.Topic, topic);
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                    consumer.Seek(received!.TopicPartitionOffset);
                }
                catch (Exception exception) when (exception is JsonException or KafkaException)
                {
                    // Anything can be published from the browser: one bad message must not stop the worker.
                    logger.LogWarning(exception, "Skipped a {Topic} message", topic);
                    if (received is not null)
                    {
                        consumer.StoreOffset(received);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            consumer.Close();
        }
    }
}

/// <summary>Makes a report for every page.opened message and announces it with report.ready.</summary>
internal sealed class ReportWorker(
    string bootstrapServers, IProducer<string, string> producer, ReportStore reports, ILogger<ReportWorker> logger)
    : TopicWorker<PageOpened>(bootstrapServers, Topics.PageOpened, "report-worker", logger)
{
    protected override async Task HandleAsync(PageOpened opened, CancellationToken cancellationToken)
    {
        // Making the report takes a while, so the running workflow can be seen waiting for it.
        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);

        var report = new ReportReady(opened.VisitId, "Ready", Random.Shared.Next(100, 1_000), DateTimeOffset.UtcNow);
        // Saved before it is announced: whoever gets the message may ask for the report right away.
        reports.Save(report);
        await producer.PublishAsync(Topics.ReportReady, report.VisitId, report, cancellationToken);
    }
}
