namespace Repbase.Core.Services;

public enum RestTimerState
{
    Idle = 0,
    Running = 1,
    Paused = 2,
    Finished = 3
}

public sealed record RestTimerStateSnapshot(
    RestTimerState State,
    DateTimeOffset? TargetEndTimeUtc,
    TimeSpan Remaining);

public interface IRestTimerStateStore
{
    RestTimerStateSnapshot Load();
    void Save(RestTimerStateSnapshot snapshot);
    void Clear();
}
