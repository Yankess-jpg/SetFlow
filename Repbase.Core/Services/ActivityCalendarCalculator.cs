using Repbase.Core.Models;

namespace Repbase.Core.Services;

public sealed class ActivityCalendarCalculator
{
    public ActivitySummaryDto Calculate(
        IReadOnlyList<WorkoutSessionEntity> completedSessions,
        IReadOnlyList<WorkoutSetEntity> allSets,
        int weeklyGoal,
        DateTimeOffset nowUtc,
        TimeZoneInfo? timeZone = null,
        int heatmapWeeks = 14,
        int? displayYear = null,
        int? displayMonth = null)
    {
        var tz = timeZone ?? TimeZoneInfo.Local;
        var today = ToLocalDate(nowUtc, tz);
        var normalizedGoal = Math.Max(1, weeklyGoal);
        var normalizedWeeks = Math.Clamp(heatmapWeeks, 4, 24);

        var workingSetsBySession = allSets
            .Where(s => s.IsCompleted && !s.IsWarmup && s.Reps > 0 && s.WeightKg >= 0 && double.IsFinite(s.WeightKg))
            .GroupBy(s => s.SessionId)
            .ToDictionary(g => g.Key, g => g.Count());

        var validSessions = completedSessions
            .Where(s => s.IsCompleted)
            .Select(s => new
            {
                Session = s,
                LocalDate = ToLocalDate(s.FinishedAtUtc ?? s.StartedAtUtc, tz),
                WorkingSets = workingSetsBySession.TryGetValue(s.Id, out var c) ? c : 0
            })
            .ToList();

        var dayMap = validSessions
            .GroupBy(x => x.LocalDate)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var sessionIds = g.Select(x => x.Session.Id).ToList();
                    var workingSets = g.Sum(x => x.WorkingSets);
                    var level = GetIntensityLevel(sessionIds.Count, workingSets);
                    return new ActivityDayDto(g.Key, sessionIds.Count, workingSets, level, sessionIds);
                });

        var activeDates = dayMap.Keys.OrderBy(d => d).ToList();
        var currentDayStreak = CalculateCurrentDayStreak(dayMap.Keys, today);
        var longestDayStreak = CalculateLongestDayStreak(activeDates);

        var sessionsPerWeek = validSessions
            .GroupBy(x => GetWeekStartMonday(x.LocalDate))
            .ToDictionary(g => g.Key, g => g.Count());

        var currentWeeklyStreak = CalculateCurrentWeeklyStreak(sessionsPerWeek, today, normalizedGoal);

        var workoutsThisMonth = validSessions.Count(x =>
            x.LocalDate.Year == today.Year && x.LocalDate.Month == today.Month);

        // Siatka heatmapy wyrównana do pełnych tygodni (Poniedziałek–Niedziela)
        var currentWeekStart = GetWeekStartMonday(today);
        var heatmapStart = currentWeekStart.AddDays(-7 * (normalizedWeeks - 1));
        var heatmapTotalDays = normalizedWeeks * 7;
        var heatmapDays = new List<ActivityDayDto>(heatmapTotalDays);

        for (var i = 0; i < heatmapTotalDays; i++)
        {
            var date = heatmapStart.AddDays(i);
            heatmapDays.Add(dayMap.TryGetValue(date, out var day)
                ? day
                : new ActivityDayDto(date, 0, 0, 0, []));
        }

        // Siatka wybranego miesiąca
        var monthYear = displayYear ?? today.Year;
        var monthNum = Math.Clamp(displayMonth ?? today.Month, 1, 12);
        var daysInMonth = DateTime.DaysInMonth(monthYear, monthNum);
        var monthDays = new List<ActivityDayDto>(daysInMonth);

        for (var d = 1; d <= daysInMonth; d++)
        {
            var date = new DateOnly(monthYear, monthNum, d);
            monthDays.Add(dayMap.TryGetValue(date, out var day)
                ? day
                : new ActivityDayDto(date, 0, 0, 0, []));
        }

        return new ActivitySummaryDto(
            currentDayStreak,
            longestDayStreak,
            currentWeeklyStreak,
            normalizedGoal,
            workoutsThisMonth,
            heatmapDays,
            monthDays);
    }

    public static int GetIntensityLevel(int sessionCount, int workingSetsCount)
    {
        if (sessionCount <= 0 && workingSetsCount <= 0)
            return 0;

        return workingSetsCount switch
        {
            <= 8 => 1,
            <= 16 => 2,
            <= 24 => 3,
            _ => 4
        };
    }

    public static DateOnly GetWeekStartMonday(DateOnly date)
    {
        var daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-daysSinceMonday);
    }

    private static DateOnly ToLocalDate(DateTimeOffset utc, TimeZoneInfo tz) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc, tz).DateTime);

    private static int CalculateCurrentDayStreak(ICollection<DateOnly> activeDates, DateOnly today)
    {
        DateOnly cursor;
        if (activeDates.Contains(today))
            cursor = today;
        else if (activeDates.Contains(today.AddDays(-1)))
            cursor = today.AddDays(-1);
        else
            return 0;

        var streak = 0;
        while (activeDates.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }

    private static int CalculateLongestDayStreak(IReadOnlyList<DateOnly> sortedActiveDates)
    {
        if (sortedActiveDates.Count == 0)
            return 0;

        var longest = 1;
        var current = 1;

        for (var i = 1; i < sortedActiveDates.Count; i++)
        {
            if (sortedActiveDates[i] == sortedActiveDates[i - 1].AddDays(1))
            {
                current++;
                if (current > longest)
                    longest = current;
            }
            else
            {
                current = 1;
            }
        }

        return longest;
    }

    private static int CalculateCurrentWeeklyStreak(
        IReadOnlyDictionary<DateOnly, int> sessionsPerWeek,
        DateOnly today,
        int weeklyGoal)
    {
        var thisWeek = GetWeekStartMonday(today);
        var thisWeekCount = sessionsPerWeek.TryGetValue(thisWeek, out var c) ? c : 0;

        var cursor = thisWeekCount >= weeklyGoal
            ? thisWeek
            : thisWeek.AddDays(-7);

        var streak = 0;
        while (sessionsPerWeek.TryGetValue(cursor, out var count) && count >= weeklyGoal)
        {
            streak++;
            cursor = cursor.AddDays(-7);
        }

        return streak;
    }
}
