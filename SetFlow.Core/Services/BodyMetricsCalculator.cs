using SetFlow.Core.Models;

namespace SetFlow.Core.Services;

public sealed class BodyMetricsCalculator
{
    public BodyMetricStatsDto CalculateStats(
        IReadOnlyList<BodyMeasurementEntity> measurements,
        BodyMetricType metric,
        DateRangeFilter range,
        DateTimeOffset? asOfUtc = null)
    {
        var allPoints = measurements
            .Select(m => new { Entity = m, Value = GetMetricValue(m, metric) })
            .Where(x => x.Value.HasValue && double.IsFinite(x.Value.Value) && x.Value.Value > 0)
            .OrderBy(x => x.Entity.MeasuredAtUtc)
            .ThenBy(x => x.Entity.Id)
            .Select(x => new MeasurementPointDto(x.Entity.MeasuredAtUtc, x.Entity.Id, x.Value!.Value))
            .ToList();

        if (allPoints.Count == 0)
            return new BodyMetricStatsDto(null, null, null, null, []);

        var latest = allPoints[^1];
        double? deltaFromPrevious = allPoints.Count >= 2
            ? latest.Value - allPoints[^2].Value
            : null;

        var cutoff = GetCutoffUtc(range, (asOfUtc ?? DateTimeOffset.UtcNow).ToUniversalTime());
        var periodPoints = cutoff.HasValue
            ? allPoints.Where(p => p.MeasuredAtUtc >= cutoff.Value).ToList()
            : allPoints;

        double? deltaInPeriod = periodPoints.Count >= 2
            ? periodPoints[^1].Value - periodPoints[0].Value
            : null;

        return new BodyMetricStatsDto(
            latest.Value,
            latest.MeasuredAtUtc,
            deltaFromPrevious,
            deltaInPeriod,
            periodPoints);
    }

    public static double? GetMetricValue(BodyMeasurementEntity entity, BodyMetricType metric) => metric switch
    {
        BodyMetricType.WeightKg => entity.WeightKg,
        BodyMetricType.WaistCm => entity.WaistCm,
        BodyMetricType.ChestCm => entity.ChestCm,
        BodyMetricType.BicepCm => entity.BicepCm,
        BodyMetricType.ThighCm => entity.ThighCm,
        BodyMetricType.HipsCm => entity.HipsCm,
        _ => null
    };

    public static string GetUnit(BodyMetricType metric) =>
        metric == BodyMetricType.WeightKg ? "kg" : "cm";

    public static string GetPolishLabel(BodyMetricType metric) => metric switch
    {
        BodyMetricType.WeightKg => "Waga",
        BodyMetricType.WaistCm => "Pas",
        BodyMetricType.ChestCm => "Klatka",
        BodyMetricType.BicepCm => "Biceps",
        BodyMetricType.ThighCm => "Udo",
        BodyMetricType.HipsCm => "Biodra",
        _ => metric.ToString()
    };

    private static DateTimeOffset? GetCutoffUtc(DateRangeFilter range, DateTimeOffset asOfUtc) => range switch
    {
        DateRangeFilter.OneMonth => asOfUtc.AddMonths(-1),
        DateRangeFilter.ThreeMonths => asOfUtc.AddMonths(-3),
        DateRangeFilter.SixMonths => asOfUtc.AddMonths(-6),
        DateRangeFilter.OneYear => asOfUtc.AddYears(-1),
        _ => null
    };
}
