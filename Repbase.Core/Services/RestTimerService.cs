namespace Repbase.Core.Services;

public sealed class RestTimerService : IRestTimerService
{
    public static readonly TimeSpan LateVibrationThreshold = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan DefaultVibrationDuration = TimeSpan.FromMilliseconds(350);

    private readonly TimeProvider _timeProvider;
    private readonly IVibrationService? _vibrationService;
    private readonly IRestTimerStateStore? _stateStore;
    private readonly Func<bool>? _isVibrationEnabled;
    private readonly ILocalNotificationService? _notificationService;
    private readonly Func<bool>? _isSoundEnabled;
    private readonly Func<bool>? _isBackgroundNotificationEnabled;

    private readonly SemaphoreSlim _notificationLock = new(1, 1);
    private long _notificationVersion;

    public RestTimerState State { get; private set; } = RestTimerState.Idle;
    public TimeSpan Remaining { get; private set; } = TimeSpan.Zero;
    public DateTimeOffset? TargetEndTimeUtc { get; private set; }

    public event EventHandler? StateChanged;

    public RestTimerService(
        TimeProvider? timeProvider = null,
        IVibrationService? vibrationService = null,
        IRestTimerStateStore? stateStore = null,
        Func<bool>? isVibrationEnabled = null,
        ILocalNotificationService? notificationService = null,
        Func<bool>? isSoundEnabled = null,
        Func<bool>? isBackgroundNotificationEnabled = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _vibrationService = vibrationService;
        _stateStore = stateStore;
        _isVibrationEnabled = isVibrationEnabled;
        _notificationService = notificationService;
        _isSoundEnabled = isSoundEnabled;
        _isBackgroundNotificationEnabled = isBackgroundNotificationEnabled;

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
        EnqueueSchedule(TargetEndTimeUtc.Value);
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
        EnqueueCancel();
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
        EnqueueSchedule(TargetEndTimeUtc.Value);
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
                EnqueueSchedule(TargetEndTimeUtc.Value);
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
        EnqueueCancel();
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

    public void RescheduleNotification()
    {
        if (State == RestTimerState.Running && TargetEndTimeUtc.HasValue)
            EnqueueSchedule(TargetEndTimeUtc.Value);
        else
            EnqueueCancel();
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
        EnqueueCancel();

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

    private void EnqueueSchedule(DateTimeOffset targetEndUtc)
    {
        if (_notificationService is null)
            return;

        var version = Interlocked.Increment(ref _notificationVersion);
        var backgroundEnabled = _isBackgroundNotificationEnabled?.Invoke() ?? true;
        var soundEnabled = _isSoundEnabled?.Invoke() ?? true;
        var vibrateEnabled = _isVibrationEnabled?.Invoke() ?? true;

        _ = RunNotificationOperationAsync(version, async () =>
        {
            if (!backgroundEnabled)
            {
                await _notificationService.CancelRestFinishedAsync().ConfigureAwait(false);
                return;
            }

            await _notificationService.ScheduleRestFinishedAsync(
                targetEndUtc,
                "Koniec przerwy",
                "Czas na kolejną serię.",
                soundEnabled,
                vibrateEnabled).ConfigureAwait(false);
        });
    }

    private void EnqueueCancel()
    {
        if (_notificationService is null)
            return;

        var version = Interlocked.Increment(ref _notificationVersion);

        _ = RunNotificationOperationAsync(
            version,
            () => _notificationService.CancelRestFinishedAsync());
    }

    private async Task RunNotificationOperationAsync(long version, Func<Task> operation)
    {
        await _notificationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // Pomijamy przestarzałe operacje, jeśli zdążyło przyjść nowsze polecenie (np. +30s -> Pomiń)
            if (Volatile.Read(ref _notificationVersion) != version)
                return;

            await operation().ConfigureAwait(false);
        }
        catch
        {
            // Powiadomienie w tle jest best-effort i nie może wywrócić aktywnego treningu
        }
        finally
        {
            _notificationLock.Release();
        }
    }
}
