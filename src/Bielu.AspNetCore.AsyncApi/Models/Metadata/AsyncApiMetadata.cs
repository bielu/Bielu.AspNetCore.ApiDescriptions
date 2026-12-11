using System.Reflection;
using Bielu.AspNetCore.AsyncApi.Attributes;

namespace Bielu.AspNetCore.AsyncApi.Models.Metadata;

public record AsyncApiTypeMetadata(
    Type Type,
    AsyncApiAttribute AsyncApi,
    IReadOnlyList<AsyncApiMemberMetadata> Members
)
{
    /// <summary>The tags of the type's <see cref="AsyncApiTagsAttribute"/>s, which apply to all its members.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];
}

public record AsyncApiMemberMetadata(
    MemberInfo Member,
    ChannelAttribute? Channel,
    IReadOnlyList<ChannelParameterAttribute> Parameters,
    IReadOnlyList<MessageAttribute> Messages,
    IReadOnlyList<OperationAttribute> Operations,
    IReadOnlyList<MessageExampleAttribute> MessageExamples
)
{
    /// <summary>The tags of the member's own <see cref="AsyncApiTagsAttribute"/>s.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];
}
