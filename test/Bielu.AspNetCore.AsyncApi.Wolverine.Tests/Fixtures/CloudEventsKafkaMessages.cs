using Wolverine.Attributes;

namespace Bielu.AspNetCore.AsyncApi.Wolverine.Tests.Fixtures;

// The handler here is named outside Wolverine's handler conventions, so discovery leaves it out and only the
// Kafka CloudEvents test, which registers it (HandlerDiscovery.IncludeType), sees it.

/// <summary>A price published to Kafka as a CloudEvent.</summary>
/// <param name="Sku">The priced product.</param>
/// <param name="Price">The new price.</param>
/// <param name="Currency">The ISO 4217 currency of <paramref name="Price"/>.</param>
[MessageIdentity("pricing.price-changed")]
public sealed record PriceChanged(string Sku, decimal Price, string Currency);

/// <summary>The <see cref="PriceChanged"/> messages Wolverine handed to <see cref="PriceChangedRecorder"/>.</summary>
public sealed class ReceivedPriceChanges
{
    private readonly TaskCompletionSource<PriceChanged> _first = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The first message received.</summary>
    public Task<PriceChanged> First => _first.Task;

    public void Add(PriceChanged message) => _first.TrySetResult(message);
}

public static class PriceChangedRecorder
{
    public static void Handle(PriceChanged message, ReceivedPriceChanges received) => received.Add(message);
}
