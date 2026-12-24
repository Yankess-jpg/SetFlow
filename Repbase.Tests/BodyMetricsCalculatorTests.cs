using Repbase.Core.Models;
using Repbase.Core.Services;

namespace Repbase.Tests;

public class BodyMetricsCalculatorTests
{
    private readonly BodyMetricsCalculator _sut = new();

    [Fact]
    public void CalculateStats_EmptyMeasurements_ReturnsNullsAndEmptyPoints()
    {
        var stats = _sut.CalculateStats([], BodyMetricType.WeightKg, DateRangeFilter.ThreeMonths);

        Assert.Null(stats.LatestValue);
        Assert.Null(stats.LatestDateUtc);
        Assert.Null(stats.DeltaFromPrevious);
        Assert.Null(stats.DeltaInPeriod);
        Assert.Empty(stats.Points);
    }

    [Fact]
    public void CalculateStats_WeightOnlyEntries_DoNotPolluteWaistChart()
    {
        var t = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        var measurements = new[]
        {
            new BodyMeasurementEntity { Id = 1, MeasuredAtUtc = t, WeightKg = 82.0 },
            new BodyMeasurementEntity { Id = 2, MeasuredAtUtc = t.AddDays(3), WeightKg = 81.5 }
        };

        var waistStats = _sut.CalculateStats(measurements, BodyMetricType.WaistCm, DateRangeFilter.All, t.AddDays(5));

        Assert.Null(waistStats.LatestValue);
        Assert.Empty(waistStats.Points);
    }

    [Fact]
    public void CalculateStats_ComputesDeltasAndFiltersByDateRange()
    {
        var asOf = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
        var measurements = new[]
        {
            new BodyMeasurementEntity { Id = 1, MeasuredAtUtc = asOf.AddMonths(-4), WeightKg = 85.0 },
            new BodyMeasurementEntity { Id = 2, MeasuredAtUtc = asOf.AddDays(-20), WeightKg = 83.0 },
            new BodyMeasurementEntity { Id = 3, MeasuredAtUtc = asOf.AddDays(-5), WeightKg = 82.2 },
            new BodyMeasurementEntity { Id = 4, MeasuredAtUtc = asOf.AddDays(-1), WeightKg = 81.5 }
        };

        var oneMonth = _sut.CalculateStats(measurements, BodyMetricType.WeightKg, DateRangeFilter.OneMonth, asOf);
        var all = _sut.CalculateStats(measurements, BodyMetricType.WeightKg, DateRangeFilter.All, asOf);

        Assert.Equal(81.5, oneMonth.LatestValue);
        Assert.Equal(-0.7, oneMonth.DeltaFromPrevious!.Value, precision: 6);
        Assert.Equal(3, oneMonth.Points.Count);
        Assert.Equal(-1.5, oneMonth.DeltaInPeriod!.Value, precision: 6);

        Assert.Equal(4, all.Points.Count);
        Assert.Equal(-3.5, all.DeltaInPeriod!.Value, precision: 6);
    }

    [Fact]
    public void CalculateStats_IgnoresNonPositiveAndNonFiniteValues()
    {
        var t = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);
        var measurements = new[]
        {
            new BodyMeasurementEntity { Id = 1, MeasuredAtUtc = t, WeightKg = 0 },
            new BodyMeasurementEntity { Id = 2, MeasuredAtUtc = t.AddDays(1), WeightKg = -10 },
            new BodyMeasurementEntity { Id = 3, MeasuredAtUtc = t.AddDays(2), WeightKg = double.NaN },
            new BodyMeasurementEntity { Id = 4, MeasuredAtUtc = t.AddDays(3), WeightKg = 80.5 }
        };

        var stats = _sut.CalculateStats(measurements, BodyMetricType.WeightKg, DateRangeFilter.All, t.AddDays(4));

        Assert.Equal(80.5, stats.LatestValue);
        Assert.Single(stats.Points);
    }
}
