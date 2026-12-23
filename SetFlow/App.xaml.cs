using Microsoft.Extensions.DependencyInjection;
using SetFlow.Core.Services;

namespace SetFlow;

public partial class App : Application
{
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
        };

        return window;
    }
}
