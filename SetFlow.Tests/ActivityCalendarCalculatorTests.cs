using SetFlow.Core.Models;
using SetFlow.Core.Services;

namespace SetFlow.Tests;

public class ActivityCalendarCalculatorTests
{
    private readonly ActivityCalendarCalculator _sut = new();

    [Fact]
    public void Calculate_EmptyHistory_ReturnsZeroStreaksAndFullGrids()
    {
        var now = new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero);
        var summary = _sut.Calculate([], [], weeklyGoal: 3, now, TimeZoneInfo.Utc, heatmapWeeks: 14);

        Assert.Equal(0, summary.CurrentDayStreak);
        Assert.Equal(0, summary.LongestDayStreak);
        Assert.Equal(0, summary.CurrentWeeklyStreak);
        Assert.Equal(0, summary.WorkoutsThisMonth);
        Assert.Equal(14 * 7, summary.HeatmapDays.Count);
        Assert.Equal(31, summary.MonthDays.Count);
        Assert.All(summary.HeatmapDays, d => Assert.Equal(0, d.IntensityLevel));
    }

    [Fact]
    public void Calculate_DayStreakGracePeriod_KeepsYesterdayStreakAlive()
    {
        var now = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
        var sessions = new[]
        {
            new WorkoutSessionEntity { Id = 1, IsCompleted = true, StartedAtUtc = now.AddDays(-5), FinishedAtUtc = now.AddDays(-5) },
            new WorkoutSessionEntity { Id = 2, IsCompleted = true, StartedAtUtc = now.AddDays(-3), FinishedAtUtc = now.AddDays(-3) },
            new WorkoutSessionEntity { Id = 3, IsCompleted = true, StartedAtUtc = now.AddDays(-2), FinishedAtUtc = now.AddDays(-2) },
            new WorkoutSessionEntity { Id = 4, IsCompleted = true, StartedAtUtc = now.AddDays(-1), FinishedAtUtc = now.AddDays(-1) }
        };

        var summary = _sut.Calculate(sessions, [], weeklyGoal: 3, now, TimeZoneInfo.Utc);

        Assert.Equal(3, summary.CurrentDayStreak);
        Assert.Equal(3, summary.LongestDayStreak);
        Assert.Equal(4, summary.WorkoutsThisMonth);
    }

    [Fact]
    public void Calculate_WeeklyStreakAcrossYearBoundary_UsesMondayToSundayWeeks()
    {
        // 2027-01-01 to piątek (tydzień zaczyna się 2026-12-28)
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var sessions = new[]
        {
            // Poprzedni tydzień (2026-12-21..27): 2 treningi -> cel 2 spełniony
            new WorkoutSessionEntity { Id = 1, IsCompleted = true, StartedAtUtc = new DateTimeOffset(2026, 12, 22, 18, 0, 0, TimeSpan.Zero), FinishedAtUtc = new DateTimeOffset(2026, 12, 22, 19, 0, 0, TimeSpan.Zero) },
            new WorkoutSessionEntity { Id = 2, IsCompleted = true, StartedAtUtc = new DateTimeOffset(2026, 12, 26, 18, 0, 0, TimeSpan.Zero), FinishedAtUtc = new DateTimeOffset(2026, 12, 26, 19, 0, 0, TimeSpan.Zero) },
            // Dwa tygodnie temu (2026-12-14..20): 2 treningi -> cel 2 spełniony
            new WorkoutSessionEntity { Id = 3, IsCompleted = true, StartedAtUtc = new DateTimeOffset(2026, 12, 15, 18, 0, 0, TimeSpan.Zero), FinishedAtUtc = new DateTimeOffset(2026, 12, 15, 19, 0, 0, TimeSpan.Zero) },
            new WorkoutSessionEntity { Id = 4, IsCompleted = true, StartedAtUtc = new DateTimeOffset(2026, 12, 18, 18, 0, 0, TimeSpan.Zero), FinishedAtUtc = new DateTimeOffset(2026, 12, 18, 19, 0, 0, TimeSpan.Zero) },
            // Bieżący tydzień (2026-12-28..2027-01-03): dopiero 1 trening (karencja trwa do niedzieli!)
            new WorkoutSessionEntity { Id = 5, IsCompleted = true, StartedAtUtc = new DateTimeOffset(2026, 12, 29, 18, 0, 0, TimeSpan.Zero), FinishedAtUtc = new DateTimeOffset(2026, 12, 29, 19, 0, 0, TimeSpan.Zero) }
        };

        var summary = _sut.Calculate(sessions, [], weeklyGoal: 2, now, TimeZoneInfo.Utc);

        Assert.Equal(2, summary.CurrentWeeklyStreak);
        Assert.Equal(0, summary.WorkoutsThisMonth); // Styczeń 2027 jeszcze bez treningu
    }

    [Fact]
    public void Calculate_RespectsTimeZoneAndExcludesWarmupFromIntensity()
    {
        var plusOne = TimeZoneInfo.CreateCustomTimeZone("UTC+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1");
        var utcLate = new DateTimeOffset(2026, 12, 22, 23, 30, 0, TimeSpan.Zero); // 2026-12-23 00:30 w UTC+1
        var now = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

        var sessions = new[]
        {
            new WorkoutSessionEntity { Id = 1, IsCompleted = true, StartedAtUtc = utcLate, FinishedAtUtc = utcLate }
        };

        var sets = Enumerable.Range(1, 10)
            .Select(i => new WorkoutSetEntity { Id = i, SessionId = 1, ExerciseId = 1, WeightKg = 60, Reps = 8, IsWarmup = true, IsCompleted = true })
            .Concat(Enumerable.Range(11, 2)
                .Select(i => new WorkoutSetEntity { Id = i, SessionId = 1, ExerciseId = 1, WeightKg = 80, Reps = 8, IsWarmup = false, IsCompleted = true }))
            .ToList();

        var summary = _sut.Calculate(sessions, sets, weeklyGoal: 1, now, plusOne);
        var localDay = summary.MonthDays.Single(d => d.Date == new DateOnly(2026, 12, 23));

        Assert.Equal(1, localDay.SessionCount);
        Assert.Equal(2, localDay.WorkingSetsCount);
        Assert.Equal(1, localDay.IntensityLevel); // 2 serie robocze -> poziom 1 (nie 2)
        Assert.Equal(1, summary.CurrentDayStreak);
    }
}
