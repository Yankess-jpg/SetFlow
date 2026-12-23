using Android.App;
using Android.Content;
using AndroidX.Core.App;
using Java.Lang;

namespace SetFlow.Platforms.Android;

[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class RestTimerAlarmReceiver : BroadcastReceiver
{
    public const int NotificationId = 9001;
    public const string ExtraTitle = "extra_title";
    public const string ExtraBody = "extra_body";
    public const string ExtraChannelId = "extra_channel_id";

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent is null)
            return;

        var title = intent.GetStringExtra(ExtraTitle) ?? "Koniec przerwy";
        var body = intent.GetStringExtra(ExtraBody) ?? "Czas na kolejną serię.";
        var channelId = intent.GetStringExtra(ExtraChannelId) ?? "rest_s1_v1";

        var flags = OperatingSystem.IsAndroidVersionAtLeast(23)
            ? PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable
            : PendingIntentFlags.UpdateCurrent;

        var launchIntent = context.PackageManager?.GetLaunchIntentForPackage(context.PackageName ?? string.Empty);
        PendingIntent? contentIntent = null;
        if (launchIntent is not null)
        {
            launchIntent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
            contentIntent = PendingIntent.GetActivity(context, NotificationId, launchIntent, flags);
        }

        var iconRes = context.ApplicationInfo?.Icon ?? global::Android.Resource.Drawable.IcDialogInfo;

        var builder = new NotificationCompat.Builder(context, channelId);
        builder.SetSmallIcon(iconRes);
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
            NotificationManagerCompat.From(context)?.Notify(NotificationId, notification);
        }
        catch (SecurityException)
        {
            // Użytkownik mógł cofnąć uprawnienie POST_NOTIFICATIONS po zaplanowaniu alarmu
        }
    }
}
