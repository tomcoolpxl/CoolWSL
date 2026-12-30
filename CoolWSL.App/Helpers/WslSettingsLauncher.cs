using System.ComponentModel;
using System.Diagnostics;

namespace CoolWSL.App.Helpers;

internal static class WslSettingsLauncher
{
    private const string RegisteredShellTarget = @"shell:AppsFolder\{6D809377-6AF0-444B-8957-A3773F02200E}\WSL\wslsettings\wslsettings.exe";
    // The file behind the shell target, and the only sign that the target exists: Explorer starts without an error either way.
    private static readonly string InstalledPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WSL", "wslsettings", "wslsettings.exe");

    public static void Open()
    {
        try
        {
            Process.Start(File.Exists(InstalledPath)
                ? new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = RegisteredShellTarget,
                    UseShellExecute = true,
                }
                : new ProcessStartInfo
                {
                    FileName = "wslsettings.exe",
                    UseShellExecute = true,
                });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            throw new InvalidOperationException("The official WSL Settings app could not be opened.", ex);
        }
    }
}