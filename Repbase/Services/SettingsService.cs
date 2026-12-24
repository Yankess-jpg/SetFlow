using Repbase.Core.Models;

namespace Repbase.Services;

public sealed class SettingsService : ISettingsService
{
    private const string DefaultRestSecondsKey = "settings_default_rest_seconds";
    private const string VibrationEnabledKey = "settings_vibration_enabled";
    private const string SoundEnabledKey = "settings_sound_enabled";
    private const string BackgroundNotificationEnabledKey = "settings_background_notification_enabled";
    private const string KeepScreenOnEnabledKey = "settings_keep_screen_on";
    private const string EffortModeKey = "settings_effort_mode";
    private const string WeeklyWorkoutGoalKey = "settings_weekly_workout_goal";

    private const int FallbackRestSeconds = 90;
    private const int FallbackWeeklyGoal = 3;

    public int DefaultRestSeconds
    {
        get => Math.Max(0, Preferences.Default.Get(DefaultRestSecondsKey, FallbackRestSeconds));
        set => Preferences.Default.Set(DefaultRestSecondsKey, Math.Max(0, value));
    }

    public bool VibrationEnabled
    {
        get => Preferences.Default.Get(VibrationEnabledKey, true);
        set => Preferences.Default.Set(VibrationEnabledKey, value);
    }

    public bool SoundEnabled
    {
        get => Preferences.Default.Get(SoundEnabledKey, true);
        set => Preferences.Default.Set(SoundEnabledKey, value);
    }

    public bool BackgroundNotificationEnabled
    {
        get => Preferences.Default.Get(BackgroundNotificationEnabledKey, true);
        set => Preferences.Default.Set(BackgroundNotificationEnabledKey, value);
    }

    public bool KeepScreenOnEnabled
    {
        get => Preferences.Default.Get(KeepScreenOnEnabledKey, true);
        set => Preferences.Default.Set(KeepScreenOnEnabledKey, value);
    }

    public EffortMode EffortMode
    {
        get
        {
            var raw = Preferences.Default.Get(EffortModeKey, (int)EffortMode.Off);
            return Enum.IsDefined(typeof(EffortMode), raw) ? (EffortMode)raw : EffortMode.Off;
        }
        set => Preferences.Default.Set(EffortModeKey, (int)value);
    }

    public int WeeklyWorkoutGoal
    {
        get => Math.Clamp(Preferences.Default.Get(WeeklyWorkoutGoalKey, FallbackWeeklyGoal), 1, 14);
        set => Preferences.Default.Set(WeeklyWorkoutGoalKey, Math.Clamp(value, 1, 14));
    }
}
