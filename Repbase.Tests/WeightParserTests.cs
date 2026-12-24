using Repbase.Core.Helpers;

namespace Repbase.Tests;

public class WeightParserTests
{
    [Theory]
    [InlineData("80", 80)]
    [InlineData("82,5", 82.5)]
    [InlineData("82.5", 82.5)]
    [InlineData(" 0 ", 0)]
    [InlineData("102,25", 102.25)]
    public void TryParseKg_ValidInputs_ReturnsExpected(string input, double expected)
    {
        var ok = WeightParser.TryParseKg(input, out var result);
        Assert.True(ok);
        Assert.Equal(expected, result, precision: 6);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-10")]
    [InlineData("80,5.2")]
    [InlineData("abc")]
    public void TryParseKg_InvalidInputs_ReturnsFalse(string? input)
    {
        var ok = WeightParser.TryParseKg(input, out _);
        Assert.False(ok);
    }
}
