namespace Repbase.Core.Services;

public interface IRestTimerService
{
    RestTimerState State { get; }
    TimeSpan Remaining { get; }
    DateTimeOffset? TargetEndTimeUtc { get; }

    event EventHandler? StateChanged;

    void Start(int durationSeconds);
    void Pause();
    void Resume();
    void Adjust(int deltaSeconds);
    void Skip();
    void Tick();
    void OnResumed();
    void RescheduleNotification();
}
