using CoolWSL.App.DependencyInjection;
using CoolWSL.App.ViewModels;
using CoolWSL.Core.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace CoolWSL.App;

public partial class App : Application
{
    private const string SmokeTestEnabledVariable = "COOLWSL_SMOKE_TEST";
    private const string SmokeTestMarkerPathVariable = "COOLWSL_SMOKE_TEST_FILE";
    private Window? mainWindow;

    public App()
    {
        InitializeComponent();
        Services = AppServiceCollection.Build();
        UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        LogException("App.UnhandledException", e.Exception, e.Message);

        // Keep the app running where WinUI allows it, and tell the user in the status bar.
        e.Handled = true;
        Services.GetService<StatusBarViewModel>()?.ReportUnexpectedError(e.Exception?.Message ?? e.Message);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        // Raised on the finalizer thread, so it only logs; the UI is not touched from here.
        LogException("App.UnobservedTaskException", e.Exception, e.Exception.Message);
        e.SetObserved();
    }

    private static void LogException(string area, Exception? exception, string message)
    {
        Services.GetService<IAppLogger>()?.LogInfo(area, exception?.ToString() ?? message);
    }

    public static IServiceProvider Services { get; private set; } = default!;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (IsSmokeTestEnabled())
        {
            WriteSmokeTestMarker();
            Exit();
            return;
        }

        mainWindow ??= Services.GetRequiredService<MainWindow>();

        mainWindow.Activate();
    }

    private static bool IsSmokeTestEnabled()
    {
        return string.Equals(
            Environment.GetEnvironmentVariable(SmokeTestEnabledVariable),
            "1",
            StringComparison.Ordinal);
    }

    private static void WriteSmokeTestMarker()
    {
        var markerPath = Environment.GetEnvironmentVariable(SmokeTestMarkerPathVariable);

        if (string.IsNullOrWhiteSpace(markerPath))
        {
            return;
        }

        var directoryPath = Path.GetDirectoryName(markerPath);

        if (!string.IsNullOrWhiteSpace(directoryPath))
        {
            Directory.CreateDirectory(directoryPath);
        }

        File.WriteAllText(markerPath, DateTimeOffset.UtcNow.ToString("O"));
    }

}