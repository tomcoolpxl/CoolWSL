namespace CoolWSL.Core.Models;

public sealed record WslDistro(string Name, WslDistroState State, string StateLabel, int? WslVersion, bool IsDefault)
{
    public bool IsRunning => State == WslDistroState.Running;

    /// <summary>True while WSL exports or converts the distro, which cannot start until that finishes.</summary>
    public bool IsBusy => State is WslDistroState.Exporting or WslDistroState.Converting;

    public bool IsSystemManaged =>
        Name.StartsWith("docker-desktop", StringComparison.OrdinalIgnoreCase);
}