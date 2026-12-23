using SetFlow.Core.Helpers;
using SetFlow.Core.Models;

namespace SetFlow.Tests;

public class EffortHelperTests
{
    [Theory]
    [InlineData(EffortMode.Rpe, "6", 6.0)]
    [InlineData(EffortMode.Rpe, "8,5", 8.5)]
    [InlineData(EffortMode.Rpe, "10.0", 10.0)]
    [InlineData(EffortMode.Rir, "0", 0.0)]
    [InlineData(EffortMode.Rir, "3", 3.0)]
    [InlineData(EffortMode.Rir, "5", 5.0)]
    public void TryParse_ValidValues_ReturnsTrue(EffortMode mode, string input, double expected)
    {
        var ok = EffortHelper.TryParse(mode, input, out var value);
        Assert.True(ok);
        Assert.Equal(expected, value, precision: 6);
    }

    [Theory]
    [InlineData(EffortMode.Off, "8")]
    [InlineData(EffortMode.Rpe, "5.5")]
    [InlineData(EffortMode.Rpe, "7.3")]
    [InlineData(EffortMode.Rpe, "10.5")]
    [InlineData(EffortMode.Rir, "-1")]
    [InlineData(EffortMode.Rir, "1.5")]
    [InlineData(EffortMode.Rir, "6")]
    public void TryParse_InvalidValues_ReturnsFalse(EffortMode mode, string input)
    {
        Assert.False(EffortHelper.TryParse(mode, input, out _));
    }

    [Fact]
    public void FormatBadgeAndIntensity_MatchDesignRules()
    {
        Assert.Equal("Trudność: 8,5", EffortHelper.FormatBadge(EffortMode.Rpe, 8.5));
        Assert.Equal("Trudność: 9", EffortHelper.FormatBadge(EffortMode.Rpe, 9.0));
        Assert.Equal("Zapas: 1", EffortHelper.FormatBadge(EffortMode.Rir, 1.0));
        Assert.Equal(string.Empty, EffortHelper.FormatBadge(EffortMode.Off, 8.0));

        Assert.True(EffortHelper.IsHighIntensity(EffortMode.Rpe, 9.0));
        Assert.False(EffortHelper.IsHighIntensity(EffortMode.Rpe, 8.5));
        Assert.True(EffortHelper.IsHighIntensity(EffortMode.Rir, 1.0));
        Assert.False(EffortHelper.IsHighIntensity(EffortMode.Rir, 2.0));
    }
}
