using Microsoft.Extensions.DependencyInjection;

namespace SwimCoach;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();

#if ANDROID
        // Best-effort anonymous telemetry; never block startup or offline use.
        _ = StatisticsService.TrackLaunchAsync();
#endif
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell());
    }
}