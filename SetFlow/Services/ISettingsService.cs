using SetFlow.Core.Models;

namespace SetFlow.Services;

public interface ISettingsService
{
    int DefaultRestSeconds { get; set; }
    bool VibrationEnabled { get; set; }
    bool SoundEnabled { get; set; }
    bool BackgroundNotificationEnabled { get; set; }
    bool KeepScreenOnEnabled { get; set; }
    EffortMode EffortMode { get; set; }
    int WeeklyWorkoutGoal { get; set; }
}
