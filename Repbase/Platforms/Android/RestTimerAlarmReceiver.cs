using Android.App;
using Android.Content;
using AndroidX.Core.App;
using Java.Lang;

namespace Repbase.Platforms.Android;

[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class RestTimerAlarmReceiver : BroadcastReceiver
{
    public const int NotificationId = 9001;
    public const string ChannelPrefix = "repbase_rest_";
    public const string ExtraTitle = "extra_title";
    public const string ExtraBody = "extra_body";
    public const string ExtraChannelId = "extra_channel_id";

    public static string GetChannelId(bool playSound, bool vibrate) =>
        $"{ChannelPrefix}s{(playSound ? 1 : 0)}_v{(vibrate ? 1 : 0)}";

    public static void EnsureChannels(Context context)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            return;

        var manager = context.GetSystemService(Context.NotificationService) as NotificationManager;
        if (manager is null)
            return;

        // Na Android 8+ dźwięk i wibracja są niemutowalne w kanale — 4 stałe kanały dla kombinacji ustawień
        CreateChannel(manager, playSound: false, vibrate: false, "Repbase — przerwa (ciche)");
        CreateChannel(manager, playSound: false, vibrate: true, "Repbase — przerwa (wibracja)");
        CreateChannel(manager, playSound: true, vibrate: false, "Repbase — przerwa (dźwięk)");
        CreateChannel(manager, playSound: true, vibrate: true, "Repbase — przerwa (dźwięk i wibracja)");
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

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent is null)
            return;

        EnsureChannels(context);

        var manager = NotificationManagerCompat.From(context);
        if (manager is null || !manager.AreNotificationsEnabled())
            return;

        var title = intent.GetStringExtra(ExtraTitle) ?? "Koniec przerwy";
        var body = intent.GetStringExtra(ExtraBody) ?? "Czas na kolejną serię.";
        var channelId = intent.GetStringExtra(ExtraChannelId) ?? GetChannelId(playSound: true, vibrate: true);

        var flags = OperatingSystem.IsAndroidVersionAtLeast(23)
            ? PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable
            : PendingIntentFlags.UpdateCurrent;

        var launchIntent = context.PackageManager?.GetLaunchIntentForPackage(context.PackageName ?? string.Empty);
        PendingIntent? contentIntent = null;
        if (launchIntent is not null)
        {
            launchIntent.AddFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
            contentIntent = PendingIntent.GetActivity(context, NotificationId, launchIntent, flags);
        }

        var builder = new NotificationCompat.Builder(context, channelId);
        builder.SetSmallIcon(Resource.Drawable.ic_stat_repbase);
        builder.SetContentTitle(title);
        builder.SetContentText(body);
        builder.SetPriority(NotificationCompat.PriorityHigh);
        builder.SetCategory(NotificationCompat.CategoryAlarm);
        builder.SetAutoCancel(true);

        if (contentIntent is not null)
            builder.SetContentIntent(contentIntent);

        var notification = builder.Build();
        if (notification is null)
            return;

        try
        {
            manager.Notify(NotificationId, notification);
        }
        catch (SecurityException)
        {
            // Użytkownik mógł cofnąć uprawnienie POST_NOTIFICATIONS po zaplanowaniu alarmu
        }
    }
}
