// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Bielu.Spec.Shared;
using Shouldly;
using Xunit;
using YamlDotNet.Core;

namespace Bielu.Spec.Shared.Tests;

/// <summary>
/// A regression in the cyclic cases overflows the stack, which cannot be caught: it shows up as a crashed
/// test host rather than as a failed assertion.
/// </summary>
public class YamlToJsonNodeConverterTests
{
    [Theory]
    [InlineData("a: &x [*x]")]
    [InlineData("a: &x {b: *x}")]
    [InlineData("a: &x [{b: [*x]}]")]
    public void Convert_ThrowsForAliasToContainingNode(string yaml)
    {
        // Act & Assert
        Should.Throw<YamlException>(() => YamlToJsonNodeConverter.Convert(new StringReader(yaml)));
    }

    [Fact]
    public void Convert_SelfAliasingMappingKey_DoesNotOverflowTheStack()
    {
        // Arrange: the document from GHSA-r5w3-c3gf-w53h, which crashed YamlDotNet before 18.1.2.
        const string yaml = "? &a [*a]\n: x\n";

        // Act
        var exception = Record.Exception(() => YamlToJsonNodeConverter.Convert(new StringReader(yaml)));

        // Assert: rejecting the document and converting it are both fine, as long as the process survives.
        (exception is null or YamlException).ShouldBeTrue(exception?.ToString());
    }

    [Fact]
    public void Convert_RepeatedAlias_CopiesTheNode()
    {
        // Act
        var result = YamlToJsonNodeConverter.Convert(new StringReader("a: &x [1]\nb: *x\nc: [*x, *x]\n"));

        // Assert
        result!.ToJsonString().ShouldBe("""{"a":[1],"b":[1],"c":[[1],[1]]}""");
    }
}
