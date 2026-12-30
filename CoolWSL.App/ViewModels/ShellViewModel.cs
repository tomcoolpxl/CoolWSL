using CoolWSL.Core.Models;
using CoolWSL.Diagnostics.Status;

namespace CoolWSL.App.ViewModels;

public sealed class ShellViewModel
{
    public ShellViewModel()
    {
        Sections =
        [
            new NavigationItem(AppSection.Dashboard, "Dashboard", "Global WSL status, distro inventory, and lifecycle actions."),
            new NavigationItem(AppSection.Distros, "Distros", "Per-distro overview, command runner, and targeted diagnostics."),
            new NavigationItem(AppSection.Diagnostics, "Diagnostics", "Global WSL diagnostics with raw evidence and per-distro checks."),
            new NavigationItem(AppSection.Logs, "Logs", "Metadata-only activity history will appear here."),
            new NavigationItem(AppSection.Settings, "Settings", "Global app preferences will appear here."),
        ];
    }

    public string Title => "CoolWSL";

    public IReadOnlyList<NavigationItem> Sections { get; }

    /// <summary>
    /// The text the navigation pane shows instead of distro items, or null when there are distros to list.
    /// A null snapshot means the latest status request failed.
    /// </summary>
    public static string? GetDistroPlaceholderText(DashboardStatusSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return "WSL unavailable";
        }

        if (snapshot.DistroInventory.Distros.Count > 0)
        {
            return null;
        }

        if (snapshot.EnvironmentStatus.Availability == WslAvailability.NotInstalled)
        {
            return "WSL is not installed";
        }

        return snapshot.EnvironmentStatus.Availability == WslAvailability.Available &&
               snapshot.DistroInventory.Availability == WslAvailability.Available
            ? "No distros installed"
            : "WSL unavailable";
    }
}