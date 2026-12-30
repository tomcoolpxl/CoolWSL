using CoolWSL.Core.Models;
using CoolWSL.Wsl.Errors;
using CoolWSL.Wsl.Parsing;

namespace CoolWSL.Wsl.Builders;

public static class WslDistroInventoryBuilder
{
    /// <param name="quietListResult">
    /// The result of <c>wsl --list --quiet</c>, run when the verbose list failed. WSL fails the verbose list with
    /// WSL_E_DEFAULT_DISTRO_NOT_FOUND when no distro is installed (exit code -1 and a localized message, like other
    /// failures), while the quiet list then succeeds with no output; that pair is the locale-independent "no distros" signal.
    /// </param>
    public static WslDistroInventory Build(CommandResult listResult, CommandResult? runningListResult, WslListParser listParser, WslErrorMapper errorMapper, CommandResult? quietListResult = null)
    {
        ArgumentNullException.ThrowIfNull(listResult);
        ArgumentNullException.ThrowIfNull(listParser);
        ArgumentNullException.ThrowIfNull(errorMapper);

        if (!listResult.IsSuccess)
        {
            if (quietListResult?.IsSuccess == true && string.IsNullOrWhiteSpace(quietListResult.StandardOutput))
            {
                return CreateNoDistributionsInventory();
            }

            return CreateUnavailableInventory(listResult.Error);
        }

        var parseResult = listParser.Parse(listResult.StandardOutput);
        if (parseResult.Distros.Any(static distro => distro.State == WslDistroState.Unknown) && runningListResult?.IsSuccess == true)
        {
            var runningDistros = listParser.ParseDistroNames(runningListResult.StandardOutput);
            parseResult = listParser.InferStatesFromRunningList(parseResult, runningDistros);
        }

        if (parseResult.HasNoDistributions)
        {
            return CreateNoDistributionsInventory();
        }

        if (parseResult.IsDegraded)
        {
            return new(
                WslAvailability.Available,
                parseResult.Distros,
                "WSL distro inventory is only partially available.",
                true,
                parseResult.DegradedReason,
                "Refresh the inventory after updating WSL if you need full distro details.");
        }

        return new(
            WslAvailability.Available,
            parseResult.Distros,
            "Loaded WSL distro inventory.");
    }

    private static WslDistroInventory CreateNoDistributionsInventory()
        => new(
            WslAvailability.Available,
            Array.Empty<WslDistro>(),
            "WSL is available, but no Linux distributions are installed.");

    private static WslDistroInventory CreateUnavailableInventory(WslCommandError? error)
    {
        if (error?.Kind == WslErrorKind.NotInstalled)
        {
            return new(WslAvailability.NotInstalled, Array.Empty<WslDistro>(), error.Summary, false, null, error.SuggestedNextStep);
        }

        if (error?.Kind == WslErrorKind.UnsupportedFeature)
        {
            return new(
                WslAvailability.Available,
                Array.Empty<WslDistro>(),
                "WSL is available, but this installation does not support verbose distro inventory.",
                true,
                error.Summary,
                error.SuggestedNextStep);
        }

        return new(
            WslAvailability.Unavailable,
            Array.Empty<WslDistro>(),
            error?.Summary ?? "WSL inventory could not be loaded.",
            false,
            null,
            error?.SuggestedNextStep);
    }
}
