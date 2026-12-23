namespace SetFlow.Core.Services;

public sealed class RestTimerService : IRestTimerService
{
    public static readonly TimeSpan LateVibrationThreshold = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan DefaultVibrationDuration = TimeSpan.FromMilliseconds(350);

    private readonly TimeProvider _timeProvider;
    private readonly IVibrationService? _vibrationService;
    private readonly IRestTimerStateStore? _stateStore;
    private readonly Func<bool>? _isVibrationEnabled;

    public RestTimerState State { get; private set; } = RestTimerState.Idle;
    public TimeSpan Remaining { get; private set; } = TimeSpan.Zero;
    public DateTimeOffset? TargetEndTimeUtc { get; private set; }

    public event EventHandler? StateChanged;

    public RestTimerService(
        TimeProvider? timeProvider = null,
        IVibrationService? vibrationService = null,
        IRestTimerStateStore? stateStore = null,
        Func<bool>? isVibrationEnabled = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _vibrationService = vibrationService;
        _stateStore = stateStore;
        _isVibrationEnabled = isVibrationEnabled;

        RestoreState();
    }

    public void Start(int durationSeconds)
    {
        if (durationSeconds <= 0)
            return;

        var now = _timeProvider.GetUtcNow();
        var duration = TimeSpan.FromSeconds(durationSeconds);

        State = RestTimerState.Running;
        Remaining = duration;
        TargetEndTimeUtc = now + duration;

        PersistState();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Pause()
    {
        if (State != RestTimerState.Running || TargetEndTimeUtc is null)
            return;

        var now = _timeProvider.GetUtcNow();
        var remaining = TargetEndTimeUtc.Value - now;

        if (remaining <= TimeSpan.Zero)
        {
            Finish(vibrate: false);
            return;
        }

        State = RestTimerState.Paused;
        Remaining = remaining;
        TargetEndTimeUtc = null;

        PersistState();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Resume()
    {
        if (State != RestTimerState.Paused || Remaining <= TimeSpan.Zero)
            return;

        var now = _timeProvider.GetUtcNow();

        State = RestTimerState.Running;
        TargetEndTimeUtc = now + Remaining;

        PersistState();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Adjust(int deltaSeconds)
    {
        if (deltaSeconds == 0)
            return;

        var delta = TimeSpan.FromSeconds(deltaSeconds);

        switch (State)
        {
            case RestTimerState.Running when TargetEndTimeUtc is not null:
            {
                var now = _timeProvider.GetUtcNow();
                var updated = (TargetEndTimeUtc.Value - now) + delta;
                if (updated <= TimeSpan.Zero)
                {
                    Finish(vibrate: false);
                    return;
                }

                Remaining = updated;
                TargetEndTimeUtc = now + updated;
                PersistState();
                StateChanged?.Invoke(this, EventArgs.Empty);
                break;
            }
            case RestTimerState.Paused:
            {
                var updated = Remaining + delta;
                if (updated <= TimeSpan.Zero)
                {
                    Finish(vibrate: false);
                    return;
                }

                Remaining = updated;
                PersistState();
                StateChanged?.Invoke(this, EventArgs.Empty);
                break;
            }
            case RestTimerState.Idle:
            case RestTimerState.Finished:
            {
                if (deltaSeconds > 0)
                    Start(deltaSeconds);
                break;
            }
        }
    }

    public void Skip()
    {
        State = RestTimerState.Idle;
        Remaining = TimeSpan.Zero;
        TargetEndTimeUtc = null;

        _stateStore?.Clear();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Tick()
    {
        if (State != RestTimerState.Running || TargetEndTimeUtc is null)
            return;

        ReconcileRunning(_timeProvider.GetUtcNow());
    }

    public void OnResumed()
    {
        if (State != RestTimerState.Running || TargetEndTimeUtc is null)
            return;

        ReconcileRunning(_timeProvider.GetUtcNow());
    }

    private void ReconcileRunning(DateTimeOffset now)
    {
        if (TargetEndTimeUtc is null)
            return;

        var remaining = TargetEndTimeUtc.Value - now;
        if (remaining <= TimeSpan.Zero)
        {
            var overdue = now - TargetEndTimeUtc.Value;
            Finish(vibrate: overdue <= LateVibrationThreshold);
            return;
        }

        Remaining = remaining;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Finish(bool vibrate)
    {
        State = RestTimerState.Finished;
        Remaining = TimeSpan.Zero;
        TargetEndTimeUtc = null;

        _stateStore?.Clear();

        if (vibrate && (_isVibrationEnabled?.Invoke() ?? true) && (_vibrationService?.IsSupported ?? false))
            _vibrationService.Vibrate(DefaultVibrationDuration);

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void PersistState()
    {
        _stateStore?.Save(new RestTimerStateSnapshot(State, TargetEndTimeUtc, Remaining));
    }

    private void RestoreState()
    {
        if (_stateStore is null)
            return;

        var snapshot = _stateStore.Load();

        switch (snapshot.State)
        {
            case RestTimerState.Running when snapshot.TargetEndTimeUtc is not null:
                State = RestTimerState.Running;
                TargetEndTimeUtc = snapshot.TargetEndTimeUtc;
                ReconcileRunning(_timeProvider.GetUtcNow());
                break;

            case RestTimerState.Paused when snapshot.Remaining > TimeSpan.Zero:
                State = RestTimerState.Paused;
                Remaining = snapshot.Remaining;
                TargetEndTimeUtc = null;
                break;

            default:
                State = RestTimerState.Idle;
                Remaining = TimeSpan.Zero;
                TargetEndTimeUtc = null;
                break;
        }
    }
}
