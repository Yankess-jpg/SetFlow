using SQLite;

namespace SetFlow.Core.Models;

[Table("Exercises")]
[Preserve(AllMembers = true)]
public sealed class ExerciseEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed, NotNull]
    public string Name { get; set; } = string.Empty;

    public MuscleGroup MuscleGroup { get; set; }

    public string? Notes { get; set; }

    [Indexed]
    public string? SeedKey { get; set; }

    public bool IsArchived { get; set; }
}

[Table("WorkoutPlans")]
[Preserve(AllMembers = true)]
public sealed class WorkoutPlanEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [NotNull]
    public string Name { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
}

[Table("PlanExercises")]
[Preserve(AllMembers = true)]
public sealed class PlanExerciseEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int PlanId { get; set; }

    [Indexed]
    public int ExerciseId { get; set; }

    public int SortOrder { get; set; }

    public int DefaultSets { get; set; } = 3;

    public int RestSeconds { get; set; } = 90;
}

[Table("WorkoutSessions")]
[Preserve(AllMembers = true)]
public sealed class WorkoutSessionEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int? PlanId { get; set; }

    [NotNull]
    public string PlanNameSnapshot { get; set; } = string.Empty;

    public DateTimeOffset StartedAtUtc { get; set; }

    public DateTimeOffset? FinishedAtUtc { get; set; }

    [Indexed]
    public bool IsCompleted { get; set; }

    public string? Notes { get; set; }
}

public enum EffortMode
{
    Off = 0,
    Rpe = 1,
    Rir = 2
}

[Table("WorkoutSets")]
[Preserve(AllMembers = true)]
public sealed class WorkoutSetEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int SessionId { get; set; }

    [Indexed]
    public int ExerciseId { get; set; }

    public int ExerciseOrder { get; set; }

    public int SetOrder { get; set; }

    public double WeightKg { get; set; }

    public int Reps { get; set; }

    public bool IsWarmup { get; set; }

    public bool IsCompleted { get; set; }

    public double? EffortValue { get; set; }

    public EffortMode? EffortMode { get; set; }

    public string? Note { get; set; }
}

[Table("BodyMeasurements")]
[Preserve(AllMembers = true)]
public sealed class BodyMeasurementEntity
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public DateTimeOffset MeasuredAtUtc { get; set; }

    public double? WeightKg { get; set; }

    public double? WaistCm { get; set; }

    public double? ChestCm { get; set; }

    public double? BicepCm { get; set; }

    public double? ThighCm { get; set; }

    public double? HipsCm { get; set; }

    public string? Note { get; set; }
}

[Table("AppMetadata")]
[Preserve(AllMembers = true)]
public sealed class AppMetadataEntity
{
    [PrimaryKey]
    public int Id { get; set; } = 1;

    public int SchemaVersion { get; set; }

    public bool SeedCompleted { get; set; }
}
