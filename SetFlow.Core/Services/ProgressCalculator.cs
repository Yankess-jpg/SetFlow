using SetFlow.Core.Models;

namespace SetFlow.Core.Services;

public sealed class ProgressCalculator
{
    public double CalculateEstimatedOneRepMax(double weightKg, int reps)
    {
        if (reps <= 0 || weightKg < 0 || double.IsNaN(weightKg) || double.IsInfinity(weightKg))
            return 0;

        if (reps == 1)
            return weightKg;

        return weightKg * (1.0 + reps / 30.0);
    }

    public double CalculateWorkingVolume(IEnumerable<WorkoutSetEntity> sets)
    {
        double total = 0;

        foreach (var set in sets)
        {
            if (!IsValidWorkingSet(set))
                continue;

            total += set.WeightKg * set.Reps;
        }

        return total;
    }

    public List<ProgressPointDto> BuildProgressSeries(
        IReadOnlyList<WorkoutSessionEntity> completedSessions,
        IReadOnlyList<WorkoutSetEntity> exerciseSets,
        ProgressMetric metric)
    {
        var setsBySession = exerciseSets
            .Where(IsValidWorkingSet)
            .GroupBy(s => s.SessionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var points = new List<ProgressPointDto>();

        foreach (var session in completedSessions
                     .Where(s => s.IsCompleted)
                     .OrderBy(s => s.FinishedAtUtc ?? s.StartedAtUtc))
        {
            if (!setsBySession.TryGetValue(session.Id, out var sessionSets) || sessionSets.Count == 0)
                continue;

            var value = metric switch
            {
                ProgressMetric.MaxWeight => sessionSets.Max(s => s.WeightKg),
                ProgressMetric.EstimatedOneRepMax => sessionSets.Max(s => CalculateEstimatedOneRepMax(s.WeightKg, s.Reps)),
                ProgressMetric.WorkingVolume => CalculateWorkingVolume(sessionSets),
                _ => 0
            };

            points.Add(new ProgressPointDto(
                session.FinishedAtUtc ?? session.StartedAtUtc,
                session.Id,
                value));
        }

        return points;
    }

    public PersonalRecordDto? CalculatePersonalRecords(
        IReadOnlyList<WorkoutSessionEntity> completedSessions,
        IReadOnlyList<WorkoutSetEntity> exerciseSets)
    {
        var completedIds = completedSessions
            .Where(s => s.IsCompleted)
            .Select(s => s.Id)
            .ToHashSet();

        var validSets = exerciseSets
            .Where(s => completedIds.Contains(s.SessionId) && IsValidWorkingSet(s))
            .ToList();

        if (validSets.Count == 0)
            return null;

        var heaviestSet = validSets
            .OrderByDescending(s => s.WeightKg)
            .ThenByDescending(s => s.Reps)
            .First();

        var best1Rm = validSets.Max(s => CalculateEstimatedOneRepMax(s.WeightKg, s.Reps));

        var bestSessionVolume = validSets
            .GroupBy(s => s.SessionId)
            .Max(g => CalculateWorkingVolume(g));

        return new PersonalRecordDto(
            heaviestSet.WeightKg,
            best1Rm,
            bestSessionVolume,
            heaviestSet.Reps);
    }

    public LastExerciseHintDto? GetLastExerciseHint(
        IReadOnlyList<WorkoutSessionEntity> completedSessions,
        IReadOnlyList<WorkoutSetEntity> exerciseSets,
        int? excludeSessionId = null)
    {
        var setsBySession = exerciseSets
            .Where(IsValidWorkingSet)
            .GroupBy(s => s.SessionId)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var session in completedSessions
                     .Where(s => s.IsCompleted && s.Id != excludeSessionId)
                     .OrderByDescending(s => s.FinishedAtUtc ?? s.StartedAtUtc))
        {
            if (!setsBySession.TryGetValue(session.Id, out var sessionSets) || sessionSets.Count == 0)
                continue;

            var bestSet = sessionSets
                .OrderByDescending(s => s.WeightKg)
                .ThenByDescending(s => s.Reps)
                .First();

            return new LastExerciseHintDto(
                session.Id,
                session.FinishedAtUtc ?? session.StartedAtUtc,
                bestSet.WeightKg,
                bestSet.Reps,
                bestSet.EffortValue,
                bestSet.EffortMode);
        }

        return null;
    }

    private static bool IsValidWorkingSet(WorkoutSetEntity set) =>
        set.IsCompleted
        && !set.IsWarmup
        && set.Reps > 0
        && set.WeightKg >= 0
        && !double.IsNaN(set.WeightKg)
        && !double.IsInfinity(set.WeightKg);
}
