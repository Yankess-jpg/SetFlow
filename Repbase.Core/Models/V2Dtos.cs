namespace Repbase.Core.Models;

public enum BodyMetricType
{
    WeightKg = 0,
    WaistCm = 1,
    ChestCm = 2,
    BicepCm = 3,
    ThighCm = 4,
    HipsCm = 5
}

public enum DateRangeFilter
{
    OneMonth = 0,
    ThreeMonths = 1,
    SixMonths = 2,
    OneYear = 3,
    All = 4
}

public sealed record MeasurementPointDto(
    DateTimeOffset MeasuredAtUtc,
    int MeasurementId,
    double Value);

public sealed record BodyMetricStatsDto(
    double? LatestValue,
    DateTimeOffset? LatestDateUtc,
    double? DeltaFromPrevious,
    double? DeltaInPeriod,
    IReadOnlyList<MeasurementPointDto> Points);

public sealed record ActivityDayDto(
    DateOnly Date,
    int SessionCount,
    int WorkingSetsCount,
    int IntensityLevel,
    IReadOnlyList<int> SessionIds);

public sealed record ActivitySummaryDto(
    int CurrentDayStreak,
    int LongestDayStreak,
    int CurrentWeeklyStreak,
    int WeeklyGoal,
    int WorkoutsThisMonth,
    IReadOnlyList<ActivityDayDto> HeatmapDays,
    IReadOnlyList<ActivityDayDto> MonthDays);
