using Bielu.AspNetCore.AsyncApi.Helpers;
using Shouldly;
using Xunit;

namespace Bielu.AspNetCore.AsyncApi.Tests.Unit;

/// <summary>
/// <see cref="AsyncApiLocalReference"/> reads local <c>$ref</c> values as decoded JSON Pointers.
/// </summary>
public class AsyncApiLocalReferenceTests
{
    [Theory]
    [InlineData("#/channels/queue", "queue")]
    [InlineData("#/channels/%71ueue", "queue")]
    [InlineData("#/channels/a~1b", "a/b")]
    [InlineData("#/channels/a~0b", "a~b")]
    [InlineData("#/channels/a~01b", "a~1b")]
    [InlineData("#/channels/a%7E1b", "a/b")]
    public void TryGetKey_LocalReference_ReturnsTheDecodedKey(string reference, string expected)
    {
        // Act
        var found = AsyncApiLocalReference.TryGetKey(reference, "channels", out var key);

        // Assert
        found.ShouldBeTrue();
        key.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("other.yaml#/channels/queue")]
    [InlineData("#channels/queue")]
    [InlineData("#/servers/queue")]
    [InlineData("#/channels/queue/messages/m")]
    [InlineData("#/channels")]
    public void TryGetKey_NotAKeyOfTheSection_ReturnsFalse(string? reference)
    {
        // Act
        var found = AsyncApiLocalReference.TryGetKey(reference, "channels", out var key);

        // Assert
        found.ShouldBeFalse();
        key.ShouldBeEmpty();
    }

    [Fact]
    public void TryGetChannelMessage_EncodedReference_ReturnsBothKeys()
    {
        // Act
        var found = AsyncApiLocalReference.TryGetChannelMessage("#/channels/%71ueue/messages/a~1b", out var channel, out var message);

        // Assert
        found.ShouldBeTrue();
        channel.ShouldBe("queue");
        message.ShouldBe("a/b");
    }

    [Theory]
    [InlineData("#/channels/queue")]
    [InlineData("#/components/messages/m")]
    [InlineData("#/channels/queue/operations/m")]
    public void TryGetChannelMessage_NotAChannelMessage_ReturnsFalse(string reference)
    {
        // Act & Assert
        AsyncApiLocalReference.TryGetChannelMessage(reference, out _, out _).ShouldBeFalse();
    }

    [Fact]
    public void Tokens_RootPointer_IsEmpty()
    {
        // Act & Assert
        AsyncApiLocalReference.Tokens("#").ShouldBeEmpty();
    }
}
