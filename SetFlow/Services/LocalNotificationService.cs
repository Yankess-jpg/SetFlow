using SetFlow.Core.Services;

#if ANDROID
using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;
using SetFlow.Platforms.Android;
#elif IOS
using Foundation;
using UserNotifications;
#endif

namespace SetFlow.Services;

public sealed class LocalNotificationService : ILocalNotificationService
{
#if ANDROID
    private const string ChannelPrefix = "rest_";
    private const int AlarmRequestCode = RestTimerAlarmReceiver.NotificationId;

    private static string GetChannelId(bool playSound, bool vibrate) =>
        $"{ChannelPrefix}s{(playSound ? 1 : 0)}_v{(vibrate ? 1 : 0)}";

    private static PendingIntentFlags GetUpdateFlags() =>
        OperatingSystem.IsAndroidVersionAtLeast(23)
            ? PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable
            : PendingIntentFlags.UpdateCurrent;

    private static PendingIntentFlags GetNoCreateFlags() =>
        OperatingSystem.IsAndroidVersionAtLeast(23)
            ? PendingIntentFlags.NoCreate | PendingIntentFlags.Immutable
            : PendingIntentFlags.NoCreate;

    private static void EnsureChannels(Context context)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;

        var manager = context.GetSystemService(Context.NotificationService) as NotificationManager;
        if (manager is null)
            return;

        // Na Android 8+ dźwięk i wibracja są niemutowalne w kanale — 4 stałe kanały dla kombinacji ustawień
        CreateChannel(manager, playSound: false, vibrate: false, "Przerwa (ciche)");
        CreateChannel(manager, playSound: false, vibrate: true, "Przerwa (wibracja)");
        CreateChannel(manager, playSound: true, vibrate: false, "Przerwa (dźwięk)");
        CreateChannel(manager, playSound: true, vibrate: true, "Przerwa (dźwięk i wibracja)");
    }

    private static void CreateChannel(NotificationManager manager, bool playSound, bool vibrate, string name)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;

        var id = GetChannelId(playSound, vibrate);
        if (manager.GetNotificationChannel(id) is not null)
            return;

        var channel = new NotificationChannel(id, name, NotificationImportance.High);
        channel.EnableVibration(vibrate);

        if (!playSound)
            channel.SetSound(null, null);

        manager.CreateNotificationChannel(channel);
    }

    public async Task<bool> RequestPermissionAsync()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            return true;

        var status = await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var current = await Permissions.CheckStatusAsync<Permissions.PostNotifications>();
            if (current == PermissionStatus.Granted)
                return current;

            return await Permissions.RequestAsync<Permissions.PostNotifications>();
        });

        return status == PermissionStatus.Granted;
    }

    public Task ScheduleRestFinishedAsync(
        DateTimeOffset triggerAtUtc,
        string title,
        string body,
        bool playSound,
        bool vibrate)
    {
        var context = global::Android.App.Application.Context;
        EnsureChannels(context);

        var remainingMs = (long)(triggerAtUtc - DateTimeOffset.UtcNow).TotalMilliseconds;
        if (remainingMs <= 0)
            return Task.CompletedTask;

        var alarmManager = context.GetSystemService(Context.AlarmService) as AlarmManager;
        if (alarmManager is null)
            return Task.CompletedTask;

        var intent = new Intent(context, typeof(RestTimerAlarmReceiver));
        intent.PutExtra(RestTimerAlarmReceiver.ExtraTitle, title);
        intent.PutExtra(RestTimerAlarmReceiver.ExtraBody, body);
        intent.PutExtra(RestTimerAlarmReceiver.ExtraChannelId, GetChannelId(playSound, vibrate));

        var pendingIntent = PendingIntent.GetBroadcast(context, AlarmRequestCode, intent, GetUpdateFlags());
        if (pendingIntent is null)
            return Task.CompletedTask;

        var triggerAtMillis = Java.Lang.JavaSystem.CurrentTimeMillis() + remainingMs;

        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(23))
            {
                var canUseExact = !OperatingSystem.IsAndroidVersionAtLeast(31) || alarmManager.CanScheduleExactAlarms();
                if (canUseExact)
                    alarmManager.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, triggerAtMillis, pendingIntent);
                else
                    alarmManager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, triggerAtMillis, pendingIntent);
            }
            else
            {
                alarmManager.SetExact(AlarmType.RtcWakeup, triggerAtMillis, pendingIntent);
            }
        }
        catch (Java.Lang.SecurityException)
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(23))
                alarmManager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, triggerAtMillis, pendingIntent);
            else
                alarmManager.Set(AlarmType.RtcWakeup, triggerAtMillis, pendingIntent);
        }

        return Task.CompletedTask;
    }

    public Task CancelRestFinishedAsync()
    {
        var context = global::Android.App.Application.Context;
        var alarmManager = context.GetSystemService(Context.AlarmService) as AlarmManager;

        var intent = new Intent(context, typeof(RestTimerAlarmReceiver));
        var pendingIntent = PendingIntent.GetBroadcast(context, AlarmRequestCode, intent, GetNoCreateFlags());

        if (pendingIntent is not null)
        {
            alarmManager?.Cancel(pendingIntent);
            pendingIntent.Cancel();
        }

        NotificationManagerCompat.From(context)?.Cancel(RestTimerAlarmReceiver.NotificationId);
        return Task.CompletedTask;
    }

#elif IOS
    private const string RequestId = "setflow_rest_finished";

    public async Task<bool> RequestPermissionAsync()
    {
        var (granted, _) = await UNUserNotificationCenter.Current.RequestAuthorizationAsync(
            UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound);
        return granted;
    }

    public async Task ScheduleRestFinishedAsync(
        DateTimeOffset triggerAtUtc,
        string title,
        string body,
        bool playSound,
        bool vibrate)
    {
        await CancelRestFinishedAsync();

        var seconds = (triggerAtUtc - DateTimeOffset.UtcNow).TotalSeconds;
        if (seconds <= 0.1)
            return;

        var content = new UNMutableNotificationContent
        {
            Title = title,
            Body = body,
            Sound = playSound ? UNNotificationSound.Default : null
        };

        var trigger = UNTimeIntervalNotificationTrigger.CreateTrigger(seconds, repeats: false);
        var request = UNNotificationRequest.FromIdentifier(RequestId, content, trigger);

        await UNUserNotificationCenter.Current.AddNotificationRequestAsync(request);
    }

    public Task CancelRestFinishedAsync()
    {
        var ids = new[] { RequestId };
        UNUserNotificationCenter.Current.RemovePendingNotificationRequests(ids);
        UNUserNotificationCenter.Current.RemoveDeliveredNotifications(ids);
        return Task.CompletedTask;
    }

#else
    public Task<bool> RequestPermissionAsync() => Task.FromResult(false);

    public Task ScheduleRestFinishedAsync(
        DateTimeOffset triggerAtUtc,
        string title,
        string body,
        bool playSound,
        bool vibrate) => Task.CompletedTask;

    public Task CancelRestFinishedAsync() => Task.CompletedTask;
#endif
}
