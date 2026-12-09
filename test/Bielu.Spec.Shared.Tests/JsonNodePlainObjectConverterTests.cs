using System.Globalization;
using System.Text.Json.Nodes;
using Bielu.Spec.Shared;
using Shouldly;
using Xunit;

namespace Bielu.Spec.Shared.Tests;

public class JsonNodePlainObjectConverterTests
{
    [Fact]
    public void ToPlainObject_KeepsEveryJsonValueKind()
    {
        // Arrange
        var node = JsonNode.Parse("""{ "a": [1, 1.5, "s", true, false, null, 18446744073709551615], "o": {} }""");

        // Act
        var plain = (Dictionary<string, object?>)JsonNodePlainObjectConverter.ToPlainObject(node, JsonFractionPreference.Double)!;

        // Assert
        ((List<object?>)plain["a"]!).ShouldBe([1L, 1.5, "s", true, false, null, ulong.MaxValue]);
        ((List<object?>)plain["a"]!)[6].ShouldBeOfType<ulong>();
        ((Dictionary<string, object?>)plain["o"]!).ShouldBeEmpty();
    }

    [Fact]
    public void ToPlainObject_Null_ReturnsNull()
    {
        // Act
        var plain = JsonNodePlainObjectConverter.ToPlainObject(null);

        // Assert
        plain.ShouldBeNull();
    }

    [Fact]
    public void ToPlainObject_InMemoryValues_AreReadFromTheirJsonText()
    {
        // Arrange
        // Values created in memory only answer TryGetValue for the exact type they wrap, unlike parsed ones.
        var node = new JsonObject
        {
            ["int"] = 42,
            ["decimal"] = 1.5m,
            ["guid"] = JsonValue.Create(Guid.Parse("6f9619ff-8b86-d011-b42d-00c04fc964ff")),
        };

        // Act
        var plain = (Dictionary<string, object?>)JsonNodePlainObjectConverter.ToPlainObject(node, JsonFractionPreference.Double)!;

        // Assert
        plain["int"].ShouldBe(42L);
        plain["decimal"].ShouldBe(1.5);
        plain["guid"].ShouldBe("6f9619ff-8b86-d011-b42d-00c04fc964ff");
    }

    [Theory]
    [InlineData("1.5", typeof(double))]
    [InlineData("0.1", typeof(double))]
    [InlineData("3.0", typeof(double))]
    [InlineData("1e400", typeof(string))]
    [InlineData("-1E+400", typeof(string))]
    [InlineData("1e-400", typeof(string))]
    [InlineData("-1e-2147483649", typeof(string))]
    [InlineData("1e2147483648", typeof(string))]
    [InlineData("0.0", typeof(double))]
    [InlineData("5e-324", typeof(double))]
    [InlineData("-2.50E-3", typeof(double))]
    [InlineData("0.1234567890123456789012345678", typeof(decimal))]
    [InlineData("-1234567890.123456789", typeof(decimal))]
    [InlineData("0.12345678901234567890123456789012345", typeof(double))]
    public void ToPlainObject_PreferDouble_UsesDecimalOnlyWhereDoubleChangesTheValue(string json, Type expected)
    {
        // Act
        var plain = JsonNodePlainObjectConverter.ToPlainObject(JsonNode.Parse(json), JsonFractionPreference.Double);

        // Assert
        AssertNumber(plain, json, expected);
    }

    [Theory]
    [InlineData("1.5", typeof(decimal))]
    [InlineData("3.0", typeof(decimal))]
    [InlineData("1.50", typeof(decimal))]
    [InlineData("0.00", typeof(decimal))]
    [InlineData("-0.0", typeof(decimal))]
    [InlineData("-2.50E-3", typeof(decimal))]
    [InlineData("1E+300", typeof(double))]
    [InlineData("5e-324", typeof(double))]
    [InlineData("1e400", typeof(string))]
    [InlineData("1e-400", typeof(string))]
    [InlineData("0.12345678901234567890123456789012345", typeof(decimal))]
    public void ToPlainObject_PreferDecimal_UsesDoubleOnlyWhereDecimalChangesTheValue(string json, Type expected)
    {
        // Act
        var plain = JsonNodePlainObjectConverter.ToPlainObject(JsonNode.Parse(json));

        // Assert
        AssertNumber(plain, json, expected);
    }

    private static void AssertNumber(object? plain, string json, Type expected)
    {
        plain.ShouldBeOfType(expected);
        if (expected == typeof(decimal))
        {
            ((decimal)plain!).ShouldBe(decimal.Parse(json, NumberStyles.Float, CultureInfo.InvariantCulture));
        }
        else if (expected == typeof(string))
        {
            plain.ShouldBe(json);
        }
    }
}
