using Bielu.AspNetCore.AsyncApi.Attributes;
using Wolverine.Attributes;

namespace Bielu.AspNetCore.AsyncApi.Wolverine.Tests.Fixtures;

/// <summary>
/// Message classes carrying <see cref="AsyncApiTagsAttribute"/>. They have no route of their own: tests that need
/// them documented route them with <c>configureWolverine</c>, so the shared test app's routes are unchanged.
/// </summary>
/// <param name="RecommendationKey">The recommendation taken.</param>
[MessageIdentity("decisions.recommendation-accepted")]
[AsyncApiTags("recommendations")]
public sealed record RecommendationAccepted(Guid RecommendationKey);

/// <summary>Tagged twice, so an excluded tag wins over an included one.</summary>
/// <param name="RecommendationKey">The audited recommendation.</param>
[MessageIdentity("decisions.recommendation-audited")]
[AsyncApiTags("recommendations")]
[AsyncApiTags("internal")]
public sealed record RecommendationAudited(Guid RecommendationKey);

/// <summary>Read from Kafka; tagged so the listener is filtered like a route.</summary>
/// <param name="PublicationVersion">The publication's version.</param>
[MessageIdentity("recommendations.recommendations-published")]
[AsyncApiTags("recommendations")]
public sealed record RecommendationsPublished(long PublicationVersion);

public static class RecommendationsPublishedHandler
{
    public static void Handle(RecommendationsPublished message)
    {
    }
}

/// <summary>
/// Routed to two topics, so its second route gets an id qualified by the channel. Its type name sorts before
/// <see cref="PartnerRouteMessage"/>'s, so its routes are met first.
/// </summary>
/// <param name="Value">Any value.</param>
[MessageIdentity("review.route")]
public sealed record AuditRouteMessage(string Value);

/// <summary>
/// Its plain operation id, <c>send.review.route.second</c>, is the id <see cref="AuditRouteMessage"/>'s second route
/// takes first, so without filters its own route is numbered past it.
/// </summary>
/// <param name="Value">Any value.</param>
[MessageIdentity("review.route.second")]
[AsyncApiTags("partner")]
public sealed record PartnerRouteMessage(string Value);
