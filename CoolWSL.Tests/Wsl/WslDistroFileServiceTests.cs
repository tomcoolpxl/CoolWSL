using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;
using CoolWSL.Wsl.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Text;

namespace CoolWSL.Tests.Wsl;

[TestClass]
public class WslDistroFileServiceTests
{
    [TestMethod]
    public async Task ReadTextAsync_Success_ReturnsContent()
    {
        var mockCommandService = new Mock<IWslCommandService>();
        mockCommandService.Setup(s => s.ExecuteAsync(It.IsAny<WslCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommandResult.Succeeded(new WslCommand("wsl.exe", Array.Empty<string>()), DateTimeOffset.Now, DateTimeOffset.Now, "hello", "", 0));

        var service = new WslDistroFileService(mockCommandService.Object);
        var result = await service.ReadTextAsync("Ubuntu", "/etc/wsl.conf");

        Assert.AreEqual(DistroFileStatus.Present, result.Status);
        Assert.AreEqual("hello", result.Content);
        Assert.IsNull(result.Error);
    }

    [TestMethod]
    public async Task ReadTextAsync_TextThatIsNotUtf8_IsRefused()
    {
        var service = new WslDistroFileService(CreateCommandService(new List<WslCommand>(), _ => Succeeded("# caf\uFFFD\n")).Object);

        var result = await service.ReadTextAsync("Ubuntu", "/etc/wsl.conf");

        Assert.AreEqual(DistroFileStatus.Failed, result.Status);
        Assert.AreEqual(string.Empty, result.Content);
        StringAssert.Contains(result.Error!.Summary, "UTF-8");
    }

    [TestMethod]
    public async Task WriteTextAsync_Success_UsesTee()
    {
        var mockCommandService = new Mock<IWslCommandService>();
        mockCommandService.Setup(s => s.ExecuteWithStdinAsync(It.IsAny<WslCommand>(), "newcontent", It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommandResult.Succeeded(new WslCommand("wsl.exe", Array.Empty<string>()), DateTimeOffset.Now, DateTimeOffset.Now, "", "", 0));

        var service = new WslDistroFileService(mockCommandService.Object);
        var result = await service.WriteTextAsync("Ubuntu", "/etc/wsl.conf", "newcontent");

        Assert.IsTrue(result.IsSuccess);
        Assert.IsNull(result.Error);
    }

    [TestMethod]
    public async Task FileCommands_UseExplicitTimeoutLongEnoughToStartTheDistro()
    {
        var commands = new List<WslCommand>();
        var mockCommandService = new Mock<IWslCommandService>();
        mockCommandService.Setup(s => s.ExecuteAsync(It.IsAny<WslCommand>(), It.IsAny<CancellationToken>()))
            .Callback<WslCommand, CancellationToken>((command, _) => commands.Add(command))
            .ReturnsAsync(CommandResult.Succeeded(new WslCommand("wsl.exe", Array.Empty<string>()), DateTimeOffset.Now, DateTimeOffset.Now, "", "", 0));
        mockCommandService.Setup(s => s.ExecuteWithStdinAsync(It.IsAny<WslCommand>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<WslCommand, string, CancellationToken>((command, _, _) => commands.Add(command))
            .ReturnsAsync(CommandResult.Succeeded(new WslCommand("wsl.exe", Array.Empty<string>()), DateTimeOffset.Now, DateTimeOffset.Now, "", "", 0));

        var service = new WslDistroFileService(mockCommandService.Object);
        await service.ReadTextAsync("Ubuntu", "/etc/wsl.conf");
        await service.WriteTextAsync("Ubuntu", "/etc/wsl.conf", "x");
        await service.DeleteAsync("Ubuntu", "/etc/wsl.conf");

        Assert.AreEqual(4, commands.Count);
        foreach (var command in commands)
        {
            Assert.IsNotNull(command.Timeout, command.CommandText);
            Assert.IsTrue(command.Timeout >= TimeSpan.FromSeconds(30), command.CommandText);
        }
    }

    [TestMethod]
    public async Task ReadTextAsync_AsRoot_RunsCatAsRoot()
    {
        var commands = new List<WslCommand>();
        var service = new WslDistroFileService(CreateCommandService(commands, _ => Succeeded("x")).Object);

        await service.ReadTextAsync("Ubuntu", "/etc/wsl.conf", readAsRoot: true);

        CollectionAssert.AreEqual(new[] { "-d", "Ubuntu", "-u", "root", "--exec", "cat", "--", "/etc/wsl.conf" }, commands.Single().Arguments.ToArray());
    }

    [TestMethod]
    public async Task ReadTextAsync_ExistenceCheckExitsOne_ReportsMissing()
    {
        var commands = new List<WslCommand>();
        var service = new WslDistroFileService(CreateCommandService(commands, command =>
            command.Arguments.Contains("cat") ? Failed(1, "cat: /etc/wsl.conf: No such file or directory") : Failed(1, string.Empty)).Object);

        var result = await service.ReadTextAsync("Ubuntu", "/etc/wsl.conf", readAsRoot: true);

        Assert.AreEqual(DistroFileStatus.Missing, result.Status);
        Assert.AreEqual(string.Empty, result.Content);
        Assert.IsNull(result.Error);
        CollectionAssert.AreEqual(new[] { "-d", "Ubuntu", "-u", "root", "--exec", "test", "-e", "/etc/wsl.conf" }, commands[1].Arguments.ToArray());
    }

    [TestMethod]
    public async Task ReadTextAsync_FileExistsButCatFails_ReportsFailedWithCatError()
    {
        var catFailure = Failed(1, "cat: /etc/wsl.conf: Permission denied");
        var service = new WslDistroFileService(CreateCommandService(new List<WslCommand>(), command =>
            command.Arguments.Contains("cat") ? catFailure : Succeeded(string.Empty)).Object);

        var result = await service.ReadTextAsync("Ubuntu", "/etc/wsl.conf");

        Assert.AreEqual(DistroFileStatus.Failed, result.Status);
        Assert.AreSame(catFailure.Error, result.Error);
    }

    [TestMethod]
    public async Task ReadTextAsync_ExistenceCheckFailsOtherwise_ReportsFailed()
    {
        foreach (var checkResult in new[] { Failed(-1, "The distribution failed to start."), TimedOut(), Failed(2, "test: syntax error") })
        {
            var service = new WslDistroFileService(CreateCommandService(new List<WslCommand>(), command =>
                command.Arguments.Contains("cat") ? Failed(-1, "The distribution failed to start.") : checkResult).Object);

            var result = await service.ReadTextAsync("Ubuntu", "/etc/wsl.conf");

            Assert.AreEqual(DistroFileStatus.Failed, result.Status, checkResult.Status.ToString());
            Assert.IsNotNull(result.Error);
        }
    }

    [TestMethod]
    public async Task ReadTextAsync_TimedOut_ReportsFailedWithoutAnotherCommand()
    {
        var commands = new List<WslCommand>();
        var service = new WslDistroFileService(CreateCommandService(commands, _ => TimedOut()).Object);

        var result = await service.ReadTextAsync("Ubuntu", "/etc/wsl.conf", readAsRoot: true);

        Assert.AreEqual(DistroFileStatus.Failed, result.Status);
        Assert.AreEqual(WslErrorKind.Timeout, result.Error!.Kind);
        Assert.AreEqual(1, commands.Count);
    }

    [TestMethod]
    public async Task ExistsAsync_MapsExitCodes()
    {
        var cases = new (CommandResult Result, DistroFileStatus Expected)[]
        {
            (Succeeded(string.Empty), DistroFileStatus.Present),
            (Failed(1, string.Empty), DistroFileStatus.Missing),
            (Failed(-1, "Error code: Wsl/Service/E_FAIL"), DistroFileStatus.Failed),
            (TimedOut(), DistroFileStatus.Failed),
        };

        foreach (var (commandResult, expected) in cases)
        {
            var commands = new List<WslCommand>();
            var service = new WslDistroFileService(CreateCommandService(commands, _ => commandResult).Object);

            var result = await service.ExistsAsync("Ubuntu", "/etc/wsl.conf");

            Assert.AreEqual(expected, result.Status, commandResult.Status.ToString());
            Assert.AreEqual(expected == DistroFileStatus.Failed, result.Error is not null);
            CollectionAssert.AreEqual(new[] { "-d", "Ubuntu", "-u", "root", "--exec", "test", "-e", "/etc/wsl.conf" }, commands.Single().Arguments.ToArray());
        }
    }

    [TestMethod]
    public async Task DeleteAsync_FailedExistenceCheck_ReportsFailureWithoutDeleting()
    {
        var commands = new List<WslCommand>();
        var service = new WslDistroFileService(CreateCommandService(commands, _ => Failed(-1, "The distribution failed to start.")).Object);

        var result = await service.DeleteAsync("Ubuntu", "/etc/wsl.conf");

        Assert.IsFalse(result.IsSuccess);
        Assert.IsNotNull(result.Error);
        Assert.AreEqual(1, commands.Count);
    }

    [TestMethod]
    public async Task DeleteAsync_MissingFile_SucceedsWithoutDeleting()
    {
        var commands = new List<WslCommand>();
        var service = new WslDistroFileService(CreateCommandService(commands, _ => Failed(1, string.Empty)).Object);

        var result = await service.DeleteAsync("Ubuntu", "/etc/wsl.conf");

        Assert.IsTrue(result.IsSuccess);
        Assert.IsFalse(result.DidExist);
        Assert.AreEqual(1, commands.Count);
    }

    [TestMethod]
    public async Task WriteTextAsync_PassesPathsAsPositionalArgumentsNotShellText()
    {
        WslCommand? captured = null;
        var mockCommandService = new Mock<IWslCommandService>();
        mockCommandService.Setup(s => s.ExecuteWithStdinAsync(It.IsAny<WslCommand>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<WslCommand, string, CancellationToken>((command, _, _) => captured = command)
            .ReturnsAsync(Succeeded(string.Empty));
        var path = "/etc/wsl.conf; touch /tmp/pwn";

        var service = new WslDistroFileService(mockCommandService.Object);
        await service.WriteTextAsync("Ubuntu", path, "x");

        var arguments = captured!.Arguments.ToList();
        var scriptIndex = arguments.IndexOf("-lc") + 1;
        Assert.IsFalse(arguments[scriptIndex].Contains(path), arguments[scriptIndex]);
        Assert.IsFalse(arguments[scriptIndex].Contains("/tmp/coolwsl-"), arguments[scriptIndex]);
        Assert.AreEqual("sh", arguments[scriptIndex + 1]);
        Assert.AreEqual(path, arguments[scriptIndex + 2]);
        StringAssert.StartsWith(arguments[scriptIndex + 3], "/tmp/coolwsl-");
        CollectionAssert.IsSubsetOf(new[] { "--user", "root" }, arguments);
    }

    private static Mock<IWslCommandService> CreateCommandService(List<WslCommand> commands, Func<WslCommand, CommandResult> respond)
    {
        var mockCommandService = new Mock<IWslCommandService>();
        mockCommandService.Setup(s => s.ExecuteAsync(It.IsAny<WslCommand>(), It.IsAny<CancellationToken>()))
            .Returns<WslCommand, CancellationToken>((command, _) =>
            {
                commands.Add(command);
                return Task.FromResult(respond(command));
            });
        return mockCommandService;
    }

    private static CommandResult Succeeded(string stdout)
        => CommandResult.Succeeded(new WslCommand("wsl.exe", Array.Empty<string>()), DateTimeOffset.Now, DateTimeOffset.Now, stdout, string.Empty, 0);

    private static CommandResult Failed(int exitCode, string stderr)
        => CommandResult.Failed(new WslCommand("wsl.exe", Array.Empty<string>()), DateTimeOffset.Now, DateTimeOffset.Now, string.Empty, stderr, exitCode, new WslCommandError(WslErrorKind.Unknown, "The WSL command failed."));

    private static CommandResult TimedOut()
        => CommandResult.TimedOut(new WslCommand("wsl.exe", Array.Empty<string>()), DateTimeOffset.Now, DateTimeOffset.Now, string.Empty, string.Empty, null, new WslCommandError(WslErrorKind.Timeout, "The WSL command timed out."));
}
