using CoolWSL.App.ViewModels;
using CoolWSL.App.Services;
using CoolWSL.App.Views;
using CoolWSL.Configuration.DependencyInjection;
using CoolWSL.Core.Abstractions;
using CoolWSL.Core.DependencyInjection;
using CoolWSL.Diagnostics.DependencyInjection;
using CoolWSL.Diagnostics.Status;
using CoolWSL.Wsl.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CoolWSL.App.DependencyInjection;

public static class AppServiceCollection
{
    public static IServiceProvider Build()
    {
        var services = new ServiceCollection();

        services
            .AddCoolWslCore()
            .AddCoolWslWsl()
            .AddCoolWslConfiguration()
            .AddCoolWslDiagnostics();

        // Every status request goes through the feed, so each refresh publishes the latest inventory to the pane and status bar.
        services.AddSingleton(static serviceProvider => new DashboardStatusFeed(
            new DashboardStatusService(serviceProvider.GetRequiredService<IWslDistroService>())));
        services.Replace(ServiceDescriptor.Singleton<IDashboardStatusService>(
            static serviceProvider => serviceProvider.GetRequiredService<DashboardStatusFeed>()));

        services.AddSingleton<IThemePreferenceService, ThemePreferenceService>();
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<DistroSettingsViewModel>();
        services.AddSingleton<DistroPageDiagnosticsViewModel>();
        services.AddSingleton<DistroViewModel>();
        services.AddSingleton<LogsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<StatusBarViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddTransient<ShellPage>();
        services.AddTransient<Views.StatusBar>();
        services.AddTransient<Views.DashboardPage>();
        services.AddTransient<Views.DistroPage>();
        services.AddTransient<Views.LogsPage>();
        services.AddTransient<Views.SettingsPage>();

        return services.BuildServiceProvider();
    }
}
