using Microsoft.Extensions.DependencyInjection;
using Repbase.Core.Services;

namespace Repbase;

public partial class App : Application
{
    public static event EventHandler? AppResumed;

    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell());
        var services = activationState?.Context.Services;

        window.Resumed += (_, _) =>
        {
            services?.GetService<IRestTimerService>()?.OnResumed();
            AppResumed?.Invoke(null, EventArgs.Empty);
        };

        window.Stopped += (_, _) => DisableKeepScreenOn();

        return window;
    }

    private static void DisableKeepScreenOn()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                DeviceDisplay.Current.KeepScreenOn = false;
            }
            catch
            {
                // Ignoruj na platformach bez wsparcia
            }
        });
    }
}
