using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Services;
using CoolWSL.Core.Models;
using CoolWSL.Wsl.Commands;
using CoolWSL.Wsl.Errors;
using CoolWSL.Wsl.Parsing;
using CoolWSL.Wsl.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.Wsl;

[TestClass]
public sealed class WslDistroServiceTests
{
    [TestMethod]
    public async Task GetEnvironmentStatusAsync_UsesDegradedModeWhenVersionCommandIsUnsupported()
    {
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                ["wsl.exe --status"] = CommandResult.Succeeded(
                    new WslCommand("wsl.exe", new[] { "--status" }),
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch.AddSeconds(1),
                    "Default Distribution: Ubuntu\nDefault Version: 2\nKernel version: 5.15.153.1-2",
                    string.Empty,
                    0),
                ["wsl.exe --version"] = CommandResult.Failed(
                    new WslCommand("wsl.exe", new[] { "--version" }),
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch.AddSeconds(1),
                    string.Empty,
                    "Invalid command line option: --version",
                    1,
                    new WslCommandError(WslErrorKind.UnsupportedFeature, "This WSL installation does not support that command.")),
                ["wsl.exe --list --verbose"] = Succeeded("--list --verbose", "  NAME      STATE           VERSION\n* Ubuntu    Running         2\n"),
                ["wsl.exe --list --running --quiet"] = Succeeded("--list --running --quiet", "Ubuntu\n"),
            });
                var service = CreateService(commandService);

        var result = await service.GetEnvironmentStatusAsync();

        Assert.AreEqual(WslAvailability.Available, result.Availability);
        Assert.AreEqual("Ubuntu", result.DefaultDistroName);
        Assert.AreEqual(2, result.DefaultWslVersion);
        Assert.IsTrue(result.IsDegraded);
        Assert.IsNull(result.WslVersion);
    }

    [TestMethod]
    public async Task GetDistroInventoryAsync_ReturnsEmptyInventoryForNoDistributions()
    {
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                ["wsl.exe --list --verbose"] = CommandResult.Succeeded(
                    new WslCommand("wsl.exe", new[] { "--list", "--verbose" }),
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch.AddSeconds(1),
                    "Windows Subsystem for Linux has no installed distributions.",
                    string.Empty,
                    0),
                ["wsl.exe --list --running --quiet"] = CommandResult.Succeeded(
                    new WslCommand("wsl.exe", new[] { "--list", "--running", "--quiet" }),
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch.AddSeconds(1),
                    string.Empty,
                    string.Empty,
                    0),
            });
        var service = CreateService(commandService);

        var result = await service.GetDistroInventoryAsync();

        Assert.AreEqual(WslAvailability.Available, result.Availability);
        Assert.AreEqual(0, result.Distros.Count);
        Assert.IsFalse(result.IsDegraded);
    }

    [TestMethod]
    public async Task GetDistroInventoryAsync_InfersLocalizedRunningStateFromRunningList()
    {
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                ["wsl.exe --list --verbose"] = CommandResult.Succeeded(
                    new WslCommand("wsl.exe", new[] { "--list", "--verbose" }),
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch.AddSeconds(1),
                    "NOM              ETAT            VERSION\n* Ubuntu 22.04   En cours        2\n  Debian         Arrete          1\n",
                    string.Empty,
                    0),
                ["wsl.exe --list --running --quiet"] = CommandResult.Succeeded(
                    new WslCommand("wsl.exe", new[] { "--list", "--running", "--quiet" }),
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch.AddSeconds(1),
                    "Ubuntu 22.04\n",
                    string.Empty,
                    0),
            });
        var service = CreateService(commandService);

        var result = await service.GetDistroInventoryAsync();

        Assert.IsTrue(result.IsDegraded);
        Assert.AreEqual(WslDistroState.Running, result.Distros[0].State);
        Assert.AreEqual(WslDistroState.Stopped, result.Distros[1].State);
    }

    [TestMethod]
    public async Task TerminateDistroAsync_RunsTerminateCommand()
    {
        var command = WslCommandFactory.CreateTerminateDistroCommand("Ubuntu Dev");
        var expectedResult = CommandResult.Succeeded(
            command,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch.AddSeconds(1),
            string.Empty,
            string.Empty,
            0);
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                [command.CommandText] = expectedResult,
            });
        var service = CreateService(commandService);

        var result = await service.TerminateDistroAsync("Ubuntu Dev");

        Assert.AreSame(expectedResult, result);
    }

    [TestMethod]
    public async Task RunInDistroAsync_RunsShellCommandWithSelectedTimeout()
    {
        var timeout = TimeSpan.FromSeconds(45);
        var command = WslCommandFactory.CreateRunInDistroCommand("Ubuntu Dev", "echo hello", timeout);
        var expectedResult = CommandResult.Succeeded(
            command,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch.AddSeconds(1),
            "hello",
            string.Empty,
            0);
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                [command.CommandText] = expectedResult,
            });
        var service = CreateService(commandService);

        var result = await service.RunInDistroAsync("Ubuntu Dev", "echo hello", timeout);

        Assert.AreSame(expectedResult, result);
    }

    [TestMethod]
    public void CreateOpenDefaultDistroCommand_BuildsExpectedCommand()
    {
        var command = WslCommandFactory.CreateOpenDefaultDistroCommand();

        Assert.AreEqual("wsl.exe", command.FileName);
        Assert.AreEqual(0, command.Arguments.Count);
    }

    [TestMethod]
    public void CreateOpenDistroCommand_BuildsExpectedCommand()
    {
        var command = WslCommandFactory.CreateOpenDistroCommand("Ubuntu Dev");

        Assert.AreEqual("wsl.exe", command.FileName);
        Assert.IsTrue(command.Arguments.Contains("--distribution"));
        Assert.IsTrue(command.Arguments.Contains("Ubuntu Dev"));
    }

    private static WslDistroService CreateService(IWslCommandService commandService)
        => new(commandService, new WslErrorMapper(), new WslListParser(), new WslStatusParser(), new NullAppLogger(), TimeProvider.System);

    private sealed class StubWslCommandService : IWslCommandService
    {
        private readonly IReadOnlyDictionary<string, CommandResult> results;

        public StubWslCommandService(IReadOnlyDictionary<string, CommandResult> results)
        {
            this.results = results;
        }

        public Task<CommandResult> ExecuteAsync(WslCommand command, CancellationToken cancellationToken = default)
        {
            if (!results.TryGetValue(command.CommandText, out var result))
            {
                throw new AssertFailedException($"No stubbed result exists for {command.CommandText}.");
            }

            return Task.FromResult(result);
        }

        public Task<CommandResult> ExecuteWithStdinAsync(WslCommand command, string stdin, CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }

    [TestMethod]
    public async Task GetDistroInventoryAsync_VerboseListFailsButQuietListIsEmpty_ReturnsAvailableEmptyInventory()
    {
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                ["wsl.exe --list --verbose"] = NoDistroFailure("--list --verbose"),
                ["wsl.exe --list --running --quiet"] = Succeeded("--list --running --quiet", string.Empty),
                ["wsl.exe --list --quiet"] = Succeeded("--list --quiet", string.Empty),
            });
        var service = CreateService(commandService);

        var result = await service.GetDistroInventoryAsync();

        Assert.AreEqual(WslAvailability.Available, result.Availability);
        Assert.AreEqual(0, result.Distros.Count);
        Assert.IsFalse(result.IsDegraded);
    }

    [TestMethod]
    public async Task GetDistroInventoryAsync_VerboseAndQuietListFail_ReportsUnavailable()
    {
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                ["wsl.exe --list --verbose"] = NoDistroFailure("--list --verbose"),
                ["wsl.exe --list --running --quiet"] = NoDistroFailure("--list --running --quiet"),
                ["wsl.exe --list --quiet"] = NoDistroFailure("--list --quiet"),
            });
        var service = CreateService(commandService);

        var result = await service.GetDistroInventoryAsync();

        Assert.AreEqual(WslAvailability.Unavailable, result.Availability);
    }

    [TestMethod]
    public async Task GetDistroInventoryAsync_VerboseListFailsButQuietListHasNames_DoesNotReportEmpty()
    {
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                ["wsl.exe --list --verbose"] = NoDistroFailure("--list --verbose"),
                ["wsl.exe --list --running --quiet"] = Succeeded("--list --running --quiet", string.Empty),
                ["wsl.exe --list --quiet"] = Succeeded("--list --quiet", "Ubuntu\n"),
            });
        var service = CreateService(commandService);

        var result = await service.GetDistroInventoryAsync();

        Assert.AreNotEqual(WslAvailability.Available, result.Availability);
    }

    [TestMethod]
    public async Task GetEnvironmentStatusAsync_LocalizedStatusText_TakesDefaultFromInventory()
    {
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                ["wsl.exe --status"] = Succeeded("--status", "Standarddistribution: Ubuntu\nStandardversion: 2\n"),
                ["wsl.exe --version"] = Succeeded("--version", "WSL-Version: 2.7.3.0\nKernelversion: 6.6.114.1-1\nWSLg-Version: 1.0.73\nMSRDC-Version: 1.2.6676\nDirect3D-Version: 1.611.1-81528511\nDXCore-Version: 10.0.26100.1-240331-1435.ge-release\nWindows-Version: 10.0.26300.1\n"),
                ["wsl.exe --list --verbose"] = Succeeded("--list --verbose", "  NAME      STATUS          VERSION\n  Debian    Beendet         2\n* Ubuntu    Wird ausgeführt 2\n"),
                ["wsl.exe --list --running --quiet"] = Succeeded("--list --running --quiet", "Ubuntu\n"),
            });
        var service = CreateService(commandService);

        var result = await service.GetEnvironmentStatusAsync();

        Assert.AreEqual("Ubuntu", result.DefaultDistroName);
        Assert.IsFalse(result.IsDegraded, result.DegradedReason);
        Assert.AreEqual("2.7.3.0", result.WslVersion);
    }

    [TestMethod]
    public async Task GetEnvironmentStatusAsync_NoDistrosOnLocalizedWindows_IsNotDegraded()
    {
        var commandService = new StubWslCommandService(
            new Dictionary<string, CommandResult>(StringComparer.Ordinal)
            {
                ["wsl.exe --status"] = Succeeded("--status", "Standardversion: 2\n"),
                ["wsl.exe --version"] = Succeeded("--version", "WSL version: 2.7.3.0\nKernel version: 6.6.114.1-1\nWindows version: 10.0.26300.1\n"),
                ["wsl.exe --list --verbose"] = NoDistroFailure("--list --verbose"),
                ["wsl.exe --list --running --quiet"] = Succeeded("--list --running --quiet", string.Empty),
                ["wsl.exe --list --quiet"] = Succeeded("--list --quiet", string.Empty),
            });
        var service = CreateService(commandService);

        var result = await service.GetEnvironmentStatusAsync();

        Assert.IsNull(result.DefaultDistroName);
        Assert.IsFalse(result.IsDegraded, result.DegradedReason);
    }

    private static CommandResult Succeeded(string arguments, string stdout)
        => CommandResult.Succeeded(new WslCommand("wsl.exe", arguments.Split(' ')), DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddSeconds(1), stdout, string.Empty, 0);

    // WSL throws WSL_E_DEFAULT_DISTRO_NOT_FOUND for an empty list and wsl.exe then exits with -1 and a localized message.
    private static CommandResult NoDistroFailure(string arguments)
        => CommandResult.Failed(
            new WslCommand("wsl.exe", arguments.Split(' ')),
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch.AddSeconds(1),
            string.Empty,
            "Windows-Subsystem für Linux verfügt über keine installierten Distributionen.",
            -1,
            new WslCommandError(WslErrorKind.Unknown, "The WSL command failed."));
}
