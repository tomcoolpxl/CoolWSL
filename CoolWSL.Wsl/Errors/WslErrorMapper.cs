using CoolWSL.Core.Models;
using System.ComponentModel;
using System.Globalization;

namespace CoolWSL.Wsl.Errors;

public sealed class WslErrorMapper
{
    public WslCommandError CreateCancellationError()
        => new(
            WslErrorKind.Cancelled,
            "The WSL command was cancelled.",
            "Retry the command when you are ready to let it complete.");

    public WslCommandError CreateTimeoutError(TimeSpan timeout)
        => new(
            WslErrorKind.Timeout,
            FormattableString.Invariant($"The WSL command timed out after {timeout.TotalSeconds:0.#} seconds."),
            "Retry the command with a longer timeout if the operation is expected to take longer.");

    /// <summary>
    /// Windows ships a wsl.exe that, without WSL, prints an install prompt and waits 60 seconds for a key,
    /// so a command that timed out can mean that WSL is not installed.
    /// </summary>
    public WslCommandError MapTimeout(WslCommand command, string standardOutput, string standardError, TimeSpan timeout)
        => IsInstallPrompt(command, standardOutput) || IsInstallPrompt(command, standardError)
            ? CreateNotInstalledError()
            : CreateTimeoutError(timeout);

    // The command and the link in the prompt are the same in every language.
    private static bool IsInstallPrompt(WslCommand command, string output)
        => command.FileName.Equals("wsl.exe", StringComparison.OrdinalIgnoreCase) &&
           output.Contains("wsl.exe --install", StringComparison.OrdinalIgnoreCase) &&
           output.Contains("aka.ms/wslinstall", StringComparison.OrdinalIgnoreCase);

    private static WslCommandError CreateNotInstalledError()
        => new(
            WslErrorKind.NotInstalled,
            "WSL is not installed or wsl.exe is not available.",
            "Install or repair WSL, then retry the command.");

    public WslCommandError MapFailure(
        WslCommand command,
        string standardOutput,
        string standardError,
        int? exitCode,
        Exception? launchException = null)
    {
        ArgumentNullException.ThrowIfNull(command);

        if ((launchException is Win32Exception win32Exception && win32Exception.NativeErrorCode == 2) ||
            IsInstallPrompt(command, standardOutput) ||
            IsInstallPrompt(command, standardError))
        {
            return CreateNotInstalledError();
        }

        if (launchException is not null)
        {
            return new(
                WslErrorKind.LaunchFailed,
                "CoolWSL could not start the requested WSL command.",
                "Verify that WSL is installed and try again.");
        }

        var combinedOutput = string.Join(
            Environment.NewLine,
            new[] { standardError, standardOutput }.Where(static value => !string.IsNullOrWhiteSpace(value)))
            .ToLowerInvariant();

        if (combinedOutput.Contains("invalid command line option", StringComparison.Ordinal) ||
            combinedOutput.Contains("unrecognized option", StringComparison.Ordinal))
        {
            return new(
                WslErrorKind.UnsupportedFeature,
                "This WSL installation does not support that command.",
                "Update WSL to a newer Microsoft Store release and try again.");
        }

        // WSL translates its sentences but not the "Error code: Wsl/..." line, so the codes come first.
        if (combinedOutput.Contains("wsl_e_distro_not_found", StringComparison.Ordinal) ||
            combinedOutput.Contains("there is no distribution with the supplied name", StringComparison.Ordinal) ||
            combinedOutput.Contains("distribution was not found", StringComparison.Ordinal))
        {
            return new(
                WslErrorKind.DistroNotFound,
                "The selected Linux distribution was not found.",
                "Refresh the distro list and verify the distribution name before retrying.");
        }

        if (combinedOutput.Contains("e_accessdenied", StringComparison.Ordinal) ||
            combinedOutput.Contains("access is denied", StringComparison.Ordinal) ||
            combinedOutput.Contains("permission denied", StringComparison.Ordinal))
        {
            return new(
                WslErrorKind.AccessDenied,
                "WSL denied access to the requested operation.",
                "Retry the command with a supported target or adjust permissions manually outside the app.");
        }

        if (combinedOutput.Contains("already running", StringComparison.Ordinal))
        {
            return new(
                WslErrorKind.AlreadyRunning,
                "The selected Linux distribution is already running.",
                "Refresh the distro state and retry only if another action is still needed.");
        }

        if (combinedOutput.Contains("is not running", StringComparison.Ordinal))
        {
            return new(
                WslErrorKind.AlreadyStopped,
                "The selected Linux distribution is already stopped.",
                "Refresh the distro state before retrying the action.");
        }

        if (combinedOutput.Contains("wsl_e_wsl_optional_component_required", StringComparison.Ordinal) ||
            combinedOutput.Contains("wsl_e_virtual_machine_platform_required", StringComparison.Ordinal) ||
            combinedOutput.Contains("has not been enabled", StringComparison.Ordinal) ||
            combinedOutput.Contains("optional component is not enabled", StringComparison.Ordinal) ||
            combinedOutput.Contains("not supported on this machine", StringComparison.Ordinal))
        {
            return new(
                WslErrorKind.Unavailable,
                "WSL is installed but not currently available on this machine.",
                "Enable the required Windows features or repair the WSL installation, then retry.");
        }

        var detail = exitCode is int code
            ? FormattableString.Invariant($"Review the command output and exit code {code.ToString(CultureInfo.InvariantCulture)} for more detail.")
            : "Review the command output for more detail.";

        return new(WslErrorKind.Unknown, "The WSL command failed.", detail);
    }
}