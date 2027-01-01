// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Bielu.AspNetCore.AsyncApi.Merger.Merge;
using ByteBard.AsyncAPI.Models;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Tests.Unit;

/// <summary>
/// Unit tests for <see cref="AsyncApiDocumentMerger"/>.
/// </summary>
public class AsyncApiDocumentMergerTests
{
    private static AsyncApiDocument CreateDocument(string title, string version, Dictionary<string, AsyncApiChannel>? channels = null, Dictionary<string, AsyncApiServer>? servers = null, Dictionary<string, AsyncApiOperation>? operations = null, string? asyncapiSpecVersion = null)
    {
        return new AsyncApiDocument
        {
            Asyncapi = asyncapiSpecVersion ?? string.Empty,
            Info = new AsyncApiInfo { Title = title, Version = version },
            Channels = channels ?? new Dictionary<string, AsyncApiChannel>(),
            Servers = servers ?? new Dictionary<string, AsyncApiServer>(),
            Operations = operations ?? new Dictionary<string, AsyncApiOperation>(),
        };
    }

    [Fact]
    public void MergeDocuments_WithSingleDocument_ReturnsSameContent()
    {
        // Arrange
        var doc = CreateDocument("Service A", "1.0.0", channels: new Dictionary<string, AsyncApiChannel>
        {
            ["user/signedup"] = new AsyncApiChannel { Description = "User signup events" }
        });

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)> { (doc, null) };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Info.Title.ShouldBe("Service A");
        merged.Info.Version.ShouldBe("1.0.0");
        merged.Channels.ShouldContainKey("user/signedup");
        merged.Channels["user/signedup"].Description.ShouldBe("User signup events");
    }

    [Fact]
    public void MergeDocuments_WithMultipleDocuments_CombinesChannels()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0", channels: new Dictionary<string, AsyncApiChannel>
        {
            ["user/signedup"] = new AsyncApiChannel { Description = "User signup events" }
        });

        var doc2 = CreateDocument("Service B", "2.0.0", channels: new Dictionary<string, AsyncApiChannel>
        {
            ["order/placed"] = new AsyncApiChannel { Description = "Order placed events" }
        });

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Channels.Count.ShouldBe(2);
        merged.Channels.ShouldContainKey("user/signedup");
        merged.Channels.ShouldContainKey("order/placed");
    }

    [Fact]
    public void MergeDocuments_WithKeyPrefix_PrefixesKeys()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0", channels: new Dictionary<string, AsyncApiChannel>
        {
            ["events"] = new AsyncApiChannel { Description = "Service A events" }
        });

        var doc2 = CreateDocument("Service B", "2.0.0", channels: new Dictionary<string, AsyncApiChannel>
        {
            ["events"] = new AsyncApiChannel { Description = "Service B events" }
        });

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, "serviceA"),
            (doc2, "serviceB")
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Channels.Count.ShouldBe(2);
        merged.Channels.ShouldContainKey("serviceA_events");
        merged.Channels.ShouldContainKey("serviceB_events");
        merged.Channels["serviceA_events"].Description.ShouldBe("Service A events");
        merged.Channels["serviceB_events"].Description.ShouldBe("Service B events");
    }

    [Fact]
    public void MergeDocuments_CombinesServers()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0", servers: new Dictionary<string, AsyncApiServer>
        {
            ["production"] = new AsyncApiServer { Host = "broker1.example.com", Protocol = "amqp" }
        });

        var doc2 = CreateDocument("Service B", "2.0.0", servers: new Dictionary<string, AsyncApiServer>
        {
            ["staging"] = new AsyncApiServer { Host = "broker2.example.com", Protocol = "kafka" }
        });

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Servers.Count.ShouldBe(2);
        merged.Servers.ShouldContainKey("production");
        merged.Servers.ShouldContainKey("staging");
    }

    [Fact]
    public void MergeDocuments_CombinesOperations()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0", operations: new Dictionary<string, AsyncApiOperation>
        {
            ["sendUserSignedup"] = new AsyncApiOperation { Summary = "Send user signup" }
        });

        var doc2 = CreateDocument("Service B", "2.0.0", operations: new Dictionary<string, AsyncApiOperation>
        {
            ["sendOrderPlaced"] = new AsyncApiOperation { Summary = "Send order placed" }
        });

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Operations.Count.ShouldBe(2);
        merged.Operations.ShouldContainKey("sendUserSignedup");
        merged.Operations.ShouldContainKey("sendOrderPlaced");
    }

    [Fact]
    public void MergeDocuments_WithCustomInfo_UsesCustomInfo()
    {
        // Arrange
        var doc = CreateDocument("Service A", "1.0.0");
        var customInfo = new AsyncApiInfo { Title = "Microservices Hub", Version = "3.0.0" };

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)> { (doc, null) };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input, info: customInfo);

        // Assert
        merged.Info.Title.ShouldBe("Microservices Hub");
        merged.Info.Version.ShouldBe("3.0.0");
    }

    [Fact]
    public void MergeDocuments_WithoutCustomInfo_UsesFirstDocumentInfo()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0");
        var doc2 = CreateDocument("Service B", "2.0.0");

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Info.Title.ShouldBe("Service A");
        merged.Info.Version.ShouldBe("1.0.0");
    }

    [Fact]
    public void MergeDocuments_DuplicateKeysWithoutPrefix_FirstOneWins()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0", channels: new Dictionary<string, AsyncApiChannel>
        {
            ["shared/channel"] = new AsyncApiChannel { Description = "From Service A" }
        });

        var doc2 = CreateDocument("Service B", "2.0.0", channels: new Dictionary<string, AsyncApiChannel>
        {
            ["shared/channel"] = new AsyncApiChannel { Description = "From Service B" }
        });

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Channels.Count.ShouldBe(1);
        merged.Channels["shared/channel"].Description.ShouldBe("From Service A");
    }

    [Fact]
    public void MergeDocuments_WithEmptyDocuments_ReturnsEmptyMergedDocument()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0");
        var doc2 = CreateDocument("Service B", "2.0.0");

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Channels.ShouldBeEmpty();
        merged.Servers.ShouldBeEmpty();
        merged.Operations.ShouldBeEmpty();
    }

    [Fact]
    public void MergeDocuments_WithNoDocuments_ThrowsArgumentException()
    {
        // Arrange
        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>();

        // Act & Assert
        Should.Throw<ArgumentException>(() => AsyncApiDocumentMerger.MergeDocuments(input));
    }

    /// <summary>A regression overflows the stack, so it shows up as a crashed test host, not a failed assertion.</summary>
    [Theory]
    [InlineData("x-a: &x [*x]\\n")]
    [InlineData("x-a: [[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[[")]
    public async Task MergeAsync_SourceWithUnsafeYaml_SkipsThatSource(string extension)
    {
        // Arrange
        var directory = Directory.CreateTempSubdirectory("asyncapi_merger_alias_");
        try
        {
            var bad = Path.Combine(directory.FullName, "bad.yaml");
            var good = Path.Combine(directory.FullName, "good.yaml");
            await File.WriteAllTextAsync(bad, "asyncapi: 3.0.0\ninfo: { title: Bad, version: 1.0.0 }\n" + extension);
            await File.WriteAllTextAsync(good, "asyncapi: 3.0.0\ninfo: { title: Good, version: 1.0.0 }\n");
            var options = new AsyncApiMergeOptions();
            options.Sources.Add(new AsyncApiDocumentSource { Uri = bad });
            options.Sources.Add(new AsyncApiDocumentSource { Uri = good });
            using var httpClient = new HttpClient();

            // Act
            var merged = await new AsyncApiDocumentMerger(httpClient).MergeAsync(options);

            // Assert
            merged.Info.Title.ShouldBe("Good");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ParseDocument_ValidV3Json_ParsesSuccessfully()
    {
        // Arrange
        var json = """
        {
            "asyncapi": "3.0.0",
            "info": {
                "title": "Test API",
                "version": "1.0.0"
            },
            "channels": {
                "testChannel": {
                    "address": "test/topic",
                    "description": "A test channel"
                }
            }
        }
        """;

        // Act
        var document = AsyncApiDocumentMerger.ParseDocument(json, "test.json");

        // Assert
        document.ShouldNotBeNull();
        document.Info.Title.ShouldBe("Test API");
        document.Channels.ShouldContainKey("testChannel");
    }

    [Fact]
    public async Task MergeAsync_WithFileSource_LoadsAndMerges()
    {
        // Arrange
        var tempFile = Path.GetTempFileName();
        try
        {
            var json = """
            {
                "asyncapi": "3.0.0",
                "info": {
                    "title": "File API",
                    "version": "1.0.0"
                },
                "channels": {
                    "fileChannel": {
                        "address": "file/topic",
                        "description": "A file-based channel"
                    }
                }
            }
            """;
            await File.WriteAllTextAsync(tempFile, json);

            var options = new AsyncApiMergeOptions();
            options.AddSource(tempFile);

            using var httpClient = new HttpClient();
            var merger = new AsyncApiDocumentMerger(httpClient);

            // Act
            var merged = await merger.MergeAsync(options);

            // Assert
            merged.Info.Title.ShouldBe("File API");
            merged.Channels.ShouldContainKey("fileChannel");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task MergeAsync_WithMultipleFileSources_MergesAll()
    {
        // Arrange
        var tempFile1 = Path.GetTempFileName();
        var tempFile2 = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile1, """
            {
                "asyncapi": "3.0.0",
                "info": { "title": "API 1", "version": "1.0.0" },
                "channels": {
                    "channel1": { "address": "topic1", "description": "Channel 1" }
                }
            }
            """);
            await File.WriteAllTextAsync(tempFile2, """
            {
                "asyncapi": "3.0.0",
                "info": { "title": "API 2", "version": "2.0.0" },
                "channels": {
                    "channel2": { "address": "topic2", "description": "Channel 2" }
                }
            }
            """);

            var options = new AsyncApiMergeOptions();
            options.AddSource(tempFile1, "svc1");
            options.AddSource(tempFile2, "svc2");

            using var httpClient = new HttpClient();
            var merger = new AsyncApiDocumentMerger(httpClient);

            // Act
            var merged = await merger.MergeAsync(options);

            // Assert
            merged.Channels.Count.ShouldBe(2);
            merged.Channels.ShouldContainKey("svc1_channel1");
            merged.Channels.ShouldContainKey("svc2_channel2");
        }
        finally
        {
            File.Delete(tempFile1);
            File.Delete(tempFile2);
        }
    }

    [Fact]
    public async Task MergeAsync_WithNoSources_ThrowsArgumentException()
    {
        // Arrange
        var options = new AsyncApiMergeOptions();
        using var httpClient = new HttpClient();
        var merger = new AsyncApiDocumentMerger(httpClient);

        // Act & Assert
        await Should.ThrowAsync<ArgumentException>(() => merger.MergeAsync(options));
    }

    [Fact]
    public async Task MergeAsync_WithEverySourceUnavailable_ThrowsInvalidOperationException()
    {
        // Arrange
        // Unreadable sources are skipped so that one bad service does not fail the merge, but when
        // that leaves nothing to merge the caller has to be told, not handed an index exception.
        var options = new AsyncApiMergeOptions();
        options.AddSource(Path.Combine(Path.GetTempPath(), $"missing_asyncapi_{Guid.NewGuid():N}.json"));
        options.AddSource(Path.Combine(Path.GetTempPath(), $"missing_asyncapi_{Guid.NewGuid():N}.json"));
        using var httpClient = new HttpClient();
        var merger = new AsyncApiDocumentMerger(httpClient);

        // Act & Assert
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => merger.MergeAsync(options));
        exception.Message.ShouldContain("None of the 2 configured AsyncAPI document source(s) could be loaded");
    }

    [Fact]
    public async Task MergeAsync_WithOneSourceUnavailable_MergesTheRest()
    {
        // Arrange
        var tempFile = Path.GetTempFileName();
        try
        {
            var json = """
            {
                "asyncapi": "3.0.0",
                "info": {
                    "title": "Reachable API",
                    "version": "1.0.0"
                },
                "channels": {
                    "reachableChannel": {
                        "address": "reachable/topic"
                    }
                }
            }
            """;
            await File.WriteAllTextAsync(tempFile, json);

            var options = new AsyncApiMergeOptions();
            options.AddSource(Path.Combine(Path.GetTempPath(), $"missing_asyncapi_{Guid.NewGuid():N}.json"));
            options.AddSource(tempFile);
            using var httpClient = new HttpClient();
            var merger = new AsyncApiDocumentMerger(httpClient);

            // Act
            var merged = await merger.MergeAsync(options);

            // Assert
            merged.Channels.ShouldContainKey("reachableChannel");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    // [Fact]
    // public async Task MergeAsync_WithNonExistentFile_ThrowsFileNotFoundException()
    // {
    //     // Arrange
    //     var options = new AsyncApiMergeOptions();
    //     options.AddSource("/tmp/nonexistent_asyncapi_doc_12345.json");
    //     using var httpClient = new HttpClient();
    //     var merger = new AsyncApiDocumentMerger(httpClient);
    //
    //     // Act & Assert
    //     await Should.ThrowAsync<FileNotFoundException>(() => merger.MergeAsync(options));
    // }

    [Fact]
    public void MergeOptions_AddSource_AddsSourceCorrectly()
    {
        // Arrange
        var options = new AsyncApiMergeOptions();

        // Act
        options.AddSource("https://example.com/api.json", "svc1");
        options.AddSource("/path/to/local.json");

        // Assert
        options.Sources.Count.ShouldBe(2);
        options.Sources[0].Uri.ShouldBe("https://example.com/api.json");
        options.Sources[0].KeyPrefix.ShouldBe("svc1");
        options.Sources[1].Uri.ShouldBe("/path/to/local.json");
        options.Sources[1].KeyPrefix.ShouldBeNull();
    }

    [Fact]
    public void MergeOptions_DefaultValues_AreCorrect()
    {
        // Arrange & Act
        var options = new AsyncApiMergeOptions();

        // Assert
        options.CacheDuration.ShouldBe(TimeSpan.FromMinutes(5));
        options.HttpTimeout.ShouldBe(TimeSpan.FromSeconds(30));
        options.Sources.ShouldBeEmpty();
        options.Info.ShouldBeNull();
        options.DefaultContentType.ShouldBeNull();
    }

    [Fact]
    public void MergeDocuments_WithComponents_MergesComponents()
    {
        // Arrange
        var doc1 = new AsyncApiDocument
        {
            Info = new AsyncApiInfo { Title = "Service A", Version = "1.0.0" },
            Components = new AsyncApiComponents
            {
                Messages = new Dictionary<string, AsyncApiMessage>
                {
                    ["UserSignedUp"] = new AsyncApiMessage { Description = "User signed up event" }
                }
            }
        };

        var doc2 = new AsyncApiDocument
        {
            Info = new AsyncApiInfo { Title = "Service B", Version = "2.0.0" },
            Components = new AsyncApiComponents
            {
                Messages = new Dictionary<string, AsyncApiMessage>
                {
                    ["OrderPlaced"] = new AsyncApiMessage { Description = "Order placed event" }
                }
            }
        };

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Components.ShouldNotBeNull();
        merged.Components.Messages.ShouldNotBeNull();
        merged.Components.Messages.Count.ShouldBe(2);
        merged.Components.Messages.ShouldContainKey("UserSignedUp");
        merged.Components.Messages.ShouldContainKey("OrderPlaced");
    }

    [Fact]
    public void MergeDocuments_UsesHighestSpecVersionAcrossDocuments()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0", asyncapiSpecVersion: "2.6.0");
        var doc2 = CreateDocument("Service B", "2.0.0", asyncapiSpecVersion: "3.0.0");

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Asyncapi.ShouldBe("3.0.0");
    }

    [Fact]
    public void MergeDocuments_WithExplicitSpecVersion_UsesConfiguredVersion()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0", asyncapiSpecVersion: "3.0.0");
        var doc2 = CreateDocument("Service B", "2.0.0", asyncapiSpecVersion: "3.0.0");

        var sources = new List<(AsyncApiDocument, AsyncApiDocumentSource)>
        {
            (doc1, new AsyncApiDocumentSource { Uri = "" }),
            (doc2, new AsyncApiDocumentSource { Uri = "" })
        };
        var options = new AsyncApiMergeOptions { AsyncApiSpecVersion = "2.6.0" };

        // Act
        var merged = AsyncApiDocumentMerger.ResolveAsyncApiSpecVersion(sources, options);

        // Assert
        merged.ShouldBe("2.6.0");
    }

    [Fact]
    public void MergeDocuments_WithNoSpecVersions_FallsBackToDefault()
    {
        // Arrange - documents with no spec version set
        var doc1 = CreateDocument("Service A", "1.0.0");
        var doc2 = CreateDocument("Service B", "2.0.0");

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert - falls back to 3.0.0
        merged.Asyncapi.ShouldBe("3.0.0");
    }

    [Fact]
    public void MergeDocuments_HighestVersionFromMultipleV2Documents()
    {
        // Arrange
        var doc1 = CreateDocument("Service A", "1.0.0", asyncapiSpecVersion: "2.0.0");
        var doc2 = CreateDocument("Service B", "2.0.0", asyncapiSpecVersion: "2.6.0");
        var doc3 = CreateDocument("Service C", "3.0.0", asyncapiSpecVersion: "2.3.0");

        var input = new List<(AsyncApiDocument Document, string? KeyPrefix)>
        {
            (doc1, null),
            (doc2, null),
            (doc3, null)
        };

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments(input);

        // Assert
        merged.Asyncapi.ShouldBe("2.6.0");
    }

    private static string ToJson(AsyncApiDocument document)
    {
        using var writer = new StringWriter();
        document.SerializeV3(new ByteBard.AsyncAPI.Writers.AsyncApiJsonWriter(writer));
        return writer.ToString();
    }

    [Fact]
    public void MergeDocuments_SameBrokerUnderDifferentKeys_CollapsesItAndRewritesReferences()
    {
        // Arrange
        var orders = AsyncApiDocumentMerger.ParseDocument("""
            {
              "asyncapi": "3.0.0",
              "info": { "title": "Orders", "version": "1.0.0" },
              "servers": { "kafka": { "host": "broker:9092", "protocol": "kafka" } },
              "channels": { "placed": { "address": "orders.placed", "servers": [ { "$ref": "#/servers/kafka" } ] } }
            }
            """, "orders");
        var billing = AsyncApiDocumentMerger.ParseDocument("""
            {
              "asyncapi": "3.0.0",
              "info": { "title": "Billing", "version": "1.0.0" },
              "servers": { "broker": { "host": "BROKER:9092", "protocol": "KAFKA" } },
              "channels": { "charged": { "address": "billing.charged", "servers": [ { "$ref": "#/servers/broker" } ] } },
              "operations": {
                "onCharged": { "action": "receive", "channel": { "$ref": "#/channels/charged" } }
              }
            }
            """, "billing");

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments([(orders, null), (billing, "billing")]);

        // Assert
        merged.Servers.Keys.ShouldBe(["kafka"]);
        merged.Channels.Keys.ShouldBe(["placed", "billing_charged"], ignoreOrder: true);
        var json = ToJson(merged);
        json.ShouldNotContain("#/servers/broker");
        json.ShouldContain("#/channels/billing_charged");
    }

    [Fact]
    public void MergeDocuments_DifferentBrokers_KeepsBothServers()
    {
        // Arrange
        var first = CreateDocument("A", "1.0.0", servers: new Dictionary<string, AsyncApiServer>
        {
            ["kafka"] = new() { Host = "broker:9092", Protocol = "kafka", PathName = "/a" },
        });
        var second = CreateDocument("B", "1.0.0", servers: new Dictionary<string, AsyncApiServer>
        {
            ["kafka"] = new() { Host = "broker:9092", Protocol = "kafka", PathName = "/b" },
        });

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments([(first, null), (second, "b")]);

        // Assert
        merged.Servers.Keys.ShouldBe(["kafka", "b_kafka"], ignoreOrder: true);
    }

    [Fact]
    public void ParseDocument_DocumentWithErrors_StillReturnsWhatItCouldRead()
    {
        // Arrange
        // The binding is unknown, which the reader reports as an error; the merger is best-effort and keeps the rest.
        const string json = """
            {
              "asyncapi": "3.0.0",
              "info": { "title": "Partial", "version": "1.0.0" },
              "channels": { "events": { "address": "events", "bindings": { "carrier-pigeon": {} } } }
            }
            """;

        // Act
        var document = AsyncApiDocumentMerger.ParseDocument(json, "partial");

        // Assert
        document.Channels.ShouldContainKey("events");
    }

    [Fact]
    public async Task MergeAsync_HttpSources_LoadsReachableOnesAndSkipsFailures()
    {
        // Arrange
        var handler = new DocumentHandler();
        using var httpClient = new HttpClient(handler);
        var options = new AsyncApiMergeOptions()
            .AddSource("https://orders.example.com/asyncapi.json")
            .AddSource("https://gone.example.com/asyncapi.json");

        // Act
        var merged = await new AsyncApiDocumentMerger(httpClient).MergeAsync(options);

        // Assert
        merged.Channels.ShouldContainKey("placed");
        handler.RequestedHosts.ShouldBe(["orders.example.com", "gone.example.com"]);
    }

    [Fact]
    public async Task MergeAsync_Cancelled_ThrowsInsteadOfSkippingTheSource()
    {
        // Arrange
        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, """{ "asyncapi": "3.0.0", "info": { "title": "A", "version": "1.0.0" } }""");
            var options = new AsyncApiMergeOptions().AddSource(tempFile);
            using var httpClient = new HttpClient();
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            // Act & Assert
            await Should.ThrowAsync<OperationCanceledException>(
                () => new AsyncApiDocumentMerger(httpClient).MergeAsync(options, cancellation.Token));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void MergeDocuments_DocumentWithoutSections_IsMergedWithoutThem()
    {
        // Arrange
        var full = CreateDocument("Full", "1.0.0", channels: new Dictionary<string, AsyncApiChannel>
        {
            ["events"] = new() { Address = "events" },
        });
        var empty = CreateDocument("Empty", "1.0.0");
        empty.Servers = null!;
        empty.Channels = null!;
        empty.Operations = null!;
        empty.Components = null!;

        // Act
        var merged = AsyncApiDocumentMerger.MergeDocuments([(full, null), (empty, "e")]);

        // Assert
        merged.Channels.Keys.ShouldBe(["events"]);
        merged.Servers.ShouldBeEmpty();
    }

    private sealed class DocumentHandler : HttpMessageHandler
    {
        public List<string> RequestedHosts { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedHosts.Add(request.RequestUri!.Host);
            if (request.RequestUri.Host != "orders.example.com")
            {
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
            }

            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {
                      "asyncapi": "3.0.0",
                      "info": { "title": "Orders", "version": "1.0.0" },
                      "channels": { "placed": { "address": "orders.placed" } }
                    }
                    """),
            });
        }
    }
}
