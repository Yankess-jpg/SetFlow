namespace Repbase.Core.Services;

public interface ILocalNotificationService
{
    Task<bool> RequestPermissionAsync();
    Task ScheduleRestFinishedAsync(
        DateTimeOffset triggerAtUtc,
        string title,
        string body,
        bool playSound,
        bool vibrate);
    Task CancelRestFinishedAsync();
}
