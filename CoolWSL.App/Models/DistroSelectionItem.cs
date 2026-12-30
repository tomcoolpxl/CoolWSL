using CoolWSL.Core.Helpers;
using CoolWSL.Core.Models;

namespace CoolWSL.App.Models;

public sealed record DistroSelectionItem(
    string Name,
    string StateLabel,
    string WslVersionLabel,
    string DefaultLabel,
    string ManagementLabel,
    string CapabilityMessage,
    bool IsDefault,
    bool IsRunning,
    bool IsSystemManaged,
    bool IsBusy)
{
    public bool CanOpenTerminal => true;

    public bool CanRunCommand => true;

    public bool CanStart => !IsRunning && !IsBusy;

    public bool CanTerminate => IsRunning && !IsSystemManaged;

    public bool CanSetDefault => !IsDefault && !IsSystemManaged;

    public bool HasManagementLabel => !string.IsNullOrWhiteSpace(ManagementLabel);

    public static DistroSelectionItem Create(WslDistro distro)
    {
        ArgumentNullException.ThrowIfNull(distro);

        return new(
            distro.Name,
            distro.StateLabel,
            FormatWslVersionLabel(distro.WslVersion),
            distro.IsDefault ? "Default distro" : "Not default",
            distro.IsSystemManaged ? "System-managed" : string.Empty,
            BuildCapabilityMessage(distro),
            distro.IsDefault,
            distro.IsRunning,
            distro.IsSystemManaged,
            distro.IsBusy);
    }

    private static string FormatWslVersionLabel(int? wslVersion)
        => wslVersion.HasValue ? $"WSL {wslVersion.Value}" : "WSL version not reported";

    private static string BuildCapabilityMessage(WslDistro distro)
        => DistroCapabilityHelper.BuildCapabilityMessage(distro);
}