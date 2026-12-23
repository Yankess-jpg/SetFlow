using Foundation;
using UIKit;
using UserNotifications;

namespace SetFlow
{
    [Register("AppDelegate")]
    public class AppDelegate : MauiUIApplicationDelegate
    {
        private readonly ForegroundSilentNotificationDelegate _notificationDelegate = new();

        protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

        public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
        {
            UNUserNotificationCenter.Current.Delegate = _notificationDelegate;
            return base.FinishedLaunching(application, launchOptions);
        }

        private sealed class ForegroundSilentNotificationDelegate : UNUserNotificationCenterDelegate
        {
            public override void WillPresentNotification(
                UNUserNotificationCenter center,
                UNNotification notification,
                Action<UNNotificationPresentationOptions> completionHandler)
            {
                if (notification.Request.Identifier == Services.LocalNotificationService.RequestId)
                {
                    completionHandler(UNNotificationPresentationOptions.None);
                    return;
                }

                completionHandler(UNNotificationPresentationOptions.Banner | UNNotificationPresentationOptions.Sound);
            }
        }
    }
}
