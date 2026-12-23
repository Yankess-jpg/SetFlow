namespace SetFlow.Services;

public interface ISettingsService
{
    int DefaultRestSeconds { get; set; }
    bool VibrationEnabled { get; set; }
    bool KeepScreenOnEnabled { get; set; }
}
