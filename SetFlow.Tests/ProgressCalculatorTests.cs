using SetFlow.Core.Models;
using SetFlow.Core.Services;

namespace SetFlow.Tests;

public class ProgressCalculatorTests
{
    private readonly ProgressCalculator _sut = new();

    [Fact]
    public void OneRepMax_ZeroReps_ReturnsZero()
    {
        Assert.Equal(0, _sut.CalculateEstimatedOneRepMax(100, 0));
    }

    [Fact]
    public void OneRepMax_OneRep_ReturnsWeight()
    {
        Assert.Equal(100, _sut.CalculateEstimatedOneRepMax(100, 1));
    }

    [Fact]
    public void OneRepMax_MultipleReps_UsesEpleyFloatDivision()
    {
        var result = _sut.CalculateEstimatedOneRepMax(90, 10);
        Assert.Equal(120, result, precision: 6);
    }

    [Fact]
    public void OneRepMax_ZeroWeight_ReturnsZero()
    {
        Assert.Equal(0, _sut.CalculateEstimatedOneRepMax(0, 10));
    }

    [Fact]
    public void WorkingVolume_ExcludesWarmupAndUncompletedSets()
    {
        var sets = new[]
        {
            new WorkoutSetEntity { WeightKg = 40, Reps = 10, IsWarmup = true, IsCompleted = true },
            new WorkoutSetEntity { WeightKg = 80, Reps = 8, IsWarmup = false, IsCompleted = false },
            new WorkoutSetEntity { WeightKg = 80, Reps = 5, IsWarmup = false, IsCompleted = true },
            new WorkoutSetEntity { WeightKg = 85, Reps = 4, IsWarmup = false, IsCompleted = true }
        };

        Assert.Equal(80 * 5 + 85 * 4, _sut.CalculateWorkingVolume(sets));
    }

    [Fact]
    public void PersonalRecords_WarmupOnlyOrEmptyHistory_ReturnsNull()
    {
        var sessions = new[]
        {
            new WorkoutSessionEntity { Id = 1, IsCompleted = true, StartedAtUtc = DateTimeOffset.UtcNow }
        };

        var warmupSets = new[]
        {
            new WorkoutSetEntity { SessionId = 1, ExerciseId = 1, WeightKg = 60, Reps = 8, IsWarmup = true, IsCompleted = true }
        };

        Assert.Null(_sut.CalculatePersonalRecords([], []));
        Assert.Null(_sut.CalculatePersonalRecords(sessions, warmupSets));
    }

    [Fact]
    public void LastExerciseHint_PicksHeaviestWorkingSetFromMostRecentCompletedSession()
    {
        var t1 = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var t2 = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        var sessions = new[]
        {
            new WorkoutSessionEntity { Id = 1, IsCompleted = true, StartedAtUtc = t1, FinishedAtUtc = t1 },
            new WorkoutSessionEntity { Id = 2, IsCompleted = true, StartedAtUtc = t2, FinishedAtUtc = t2 },
            new WorkoutSessionEntity { Id = 3, IsCompleted = false, StartedAtUtc = t2.AddDays(1) }
        };

        var sets = new[]
        {
            new WorkoutSetEntity { SessionId = 1, ExerciseId = 10, WeightKg = 100, Reps = 5, IsCompleted = true },
            new WorkoutSetEntity { SessionId = 2, ExerciseId = 10, WeightKg = 90, Reps = 5, IsWarmup = true, IsCompleted = true },
            new WorkoutSetEntity { SessionId = 2, ExerciseId = 10, WeightKg = 80, Reps = 6, IsCompleted = true },
            new WorkoutSetEntity { SessionId = 2, ExerciseId = 10, WeightKg = 80, Reps = 8, IsCompleted = true },
            new WorkoutSetEntity { SessionId = 2, ExerciseId = 10, WeightKg = 70, Reps = 10, IsCompleted = true },
            new WorkoutSetEntity { SessionId = 3, ExerciseId = 10, WeightKg = 120, Reps = 3, IsCompleted = true }
        };

        var hint = _sut.GetLastExerciseHint(sessions, sets, excludeSessionId: 3);

        Assert.NotNull(hint);
        Assert.Equal(2, hint.SessionId);
        Assert.Equal(80, hint.WeightKg);
        Assert.Equal(8, hint.Reps);
        Assert.Equal("Ostatnio: 80 kg × 8", hint.DisplayText);
    }

    [Fact]
    public void BuildProgressSeries_SingleSession_ReturnsSinglePoint()
    {
        var t = new DateTimeOffset(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
        var sessions = new[]
        {
            new WorkoutSessionEntity { Id = 5, IsCompleted = true, StartedAtUtc = t, FinishedAtUtc = t }
        };
        var sets = new[]
        {
            new WorkoutSetEntity { SessionId = 5, ExerciseId = 1, WeightKg = 0, Reps = 12, IsCompleted = true }
        };

        var points = _sut.BuildProgressSeries(sessions, sets, ProgressMetric.MaxWeight);

        var point = Assert.Single(points);
        Assert.Equal(5, point.SessionId);
        Assert.Equal(0, point.Value);
    }
}
