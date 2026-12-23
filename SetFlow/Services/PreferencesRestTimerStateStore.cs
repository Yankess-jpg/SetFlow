using SetFlow.Core.Services;

namespace SetFlow.Services;

public sealed class PreferencesRestTimerStateStore : IRestTimerStateStore
{
    private const string StateKey = "rest_timer_state";
    private const string TargetEndTicksKey = "rest_timer_target_end_ticks";
    private const string RemainingMsKey = "rest_timer_remaining_ms";

    public RestTimerStateSnapshot Load()
    {
        var rawState = Preferences.Default.Get(StateKey, (int)RestTimerState.Idle);
        var state = Enum.IsDefined(typeof(RestTimerState), rawState)
            ? (RestTimerState)rawState
            : RestTimerState.Idle;

        var targetTicks = Preferences.Default.Get(TargetEndTicksKey, 0L);
        DateTimeOffset? targetEndUtc = targetTicks > 0
            ? new DateTimeOffset(targetTicks, TimeSpan.Zero)
            : null;

        var remainingMs = Preferences.Default.Get(RemainingMsKey, 0L);
        var remaining = remainingMs > 0
            ? TimeSpan.FromMilliseconds(remainingMs)
            : TimeSpan.Zero;

        return new RestTimerStateSnapshot(state, targetEndUtc, remaining);
    }

    public void Save(RestTimerStateSnapshot snapshot)
    {
        Preferences.Default.Set(StateKey, (int)snapshot.State);
        Preferences.Default.Set(
            TargetEndTicksKey,
            snapshot.TargetEndTimeUtc?.ToUniversalTime().Ticks ?? 0L);
        Preferences.Default.Set(
            RemainingMsKey,
            snapshot.Remaining > TimeSpan.Zero ? (long)snapshot.Remaining.TotalMilliseconds : 0L);
    }

    public void Clear()
    {
        Preferences.Default.Remove(StateKey);
        Preferences.Default.Remove(TargetEndTicksKey);
        Preferences.Default.Remove(RemainingMsKey);
    }
}
