using SetFlow.Core.Helpers;

namespace SetFlow.Core.Models;

public enum ProgressMetric
{
    MaxWeight = 0,
    EstimatedOneRepMax = 1,
    WorkingVolume = 2
}

public sealed record ProgressPointDto(
    DateTimeOffset DateUtc,
    int SessionId,
    double Value);

public sealed record PersonalRecordDto(
    double MaxWeightKg,
    double BestEstimatedOneRepMaxKg,
    double BestSessionVolumeKg,
    int BestRepsAtMaxWeight);

public sealed record LastExerciseHintDto(
    int SessionId,
    DateTimeOffset DateUtc,
    double WeightKg,
    int Reps)
{
    public string DisplayText => $"Ostatnio: {WeightParser.FormatKg(WeightKg)} kg x {Reps}";
}
