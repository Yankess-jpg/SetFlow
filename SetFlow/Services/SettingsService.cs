namespace SetFlow.Services;

public sealed class SettingsService : ISettingsService
{
    private const string DefaultRestSecondsKey = "settings_default_rest_seconds";
    private const string VibrationEnabledKey = "settings_vibration_enabled";
    private const string KeepScreenOnEnabledKey = "settings_keep_screen_on";

    private const int FallbackRestSeconds = 90;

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

    public bool KeepScreenOnEnabled
    {
        get => Preferences.Default.Get(KeepScreenOnEnabledKey, true);
        set => Preferences.Default.Set(KeepScreenOnEnabledKey, value);
    }
}
