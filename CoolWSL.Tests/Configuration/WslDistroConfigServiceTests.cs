using CoolWSL.Configuration.Services;
using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;
using CoolWSL.Core.Models.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace CoolWSL.Tests.Configuration;

[TestClass]
public class WslDistroConfigServiceTests
{
    [TestMethod]
    public async Task ReadAsync_MissingFile_ReturnsEmptyDocumentWithExistedFalse()
    {
        var mockFileService = new Mock<IWslDistroFileService>();
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Missing, "", null));

        var mockDistroService = new Mock<IWslDistroService>();
        var service = new WslDistroConfigService(mockFileService.Object, mockDistroService.Object);
        var result = await service.ReadAsync("Ubuntu");

        Assert.IsFalse(result.Existed);
        Assert.IsNull(result.ReadError);
        Assert.IsFalse(result.ReadFailed);
        Assert.AreEqual(0, result.Document.Sections.Count);
    }

    [TestMethod]
    public async Task SaveAsync_NewFile_WritesNoBackupAndReturnsSuccess()
    {
        var mockFileService = new Mock<IWslDistroFileService>();
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Missing, "", null));
        mockFileService.Setup(f => f.WriteTextAsync("Ubuntu", "/etc/wsl.conf", It.IsAny<string>(), true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileWriteResult(true, null));

        var mockDistroService = new Mock<IWslDistroService>();
        var service = new WslDistroConfigService(mockFileService.Object, mockDistroService.Object);
        var doc = IniParser.Parse("[boot]\nsystemd=true\n");
        var capabilities = new WslDistroCapabilityContext(26100, "2.0.0", 2, false, Array.Empty<string>());

        var result = await service.SaveAsync("Ubuntu", doc, capabilities);

        Assert.IsNull(result.BackupPath);
        Assert.AreEqual("Ubuntu", result.DistroName);
        mockFileService.Verify(f => f.WriteTextAsync("Ubuntu", "/etc/wsl.conf", "[boot]\nsystemd=true\n", true, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static readonly WslCommandError ReadError = new(WslErrorKind.AccessDenied, "WSL denied access to the requested operation.");

    [TestMethod]
    public async Task ReadAsync_ReadsAsRootAndKeepsContent()
    {
        var mockFileService = new Mock<IWslDistroFileService>(MockBehavior.Strict);
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Present, "[boot]\nsystemd=true\n", null));
        var service = new WslDistroConfigService(mockFileService.Object, new Mock<IWslDistroService>().Object);

        var result = await service.ReadAsync("Ubuntu");

        Assert.IsTrue(result.Existed);
        Assert.IsFalse(result.ReadFailed);
        Assert.AreEqual("true", result.Document.Entry("boot", "systemd")!.EffectiveValue);
    }

    [TestMethod]
    public async Task ReadAsync_FailedRead_CarriesTheErrorAndIsNotReportedAsMissing()
    {
        var mockFileService = new Mock<IWslDistroFileService>();
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Failed, "", ReadError));
        var service = new WslDistroConfigService(mockFileService.Object, new Mock<IWslDistroService>().Object);

        var result = await service.ReadAsync("Ubuntu");

        Assert.IsTrue(result.ReadFailed);
        Assert.AreSame(ReadError, result.ReadError);
    }

    [TestMethod]
    public async Task SaveAsync_CurrentFileCannotBeRead_RefusesToWrite()
    {
        var mockFileService = new Mock<IWslDistroFileService>();
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Failed, "", ReadError));
        var service = new WslDistroConfigService(mockFileService.Object, new Mock<IWslDistroService>().Object);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            service.SaveAsync("Ubuntu", IniParser.Parse("[boot]\nsystemd=true\n"), CreateCapabilities()));

        StringAssert.Contains(exception.Message, ReadError.Summary);
        mockFileService.Verify(f => f.WriteTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SaveAsync_ExistingFile_WritesBackupBeforeOverwriting()
    {
        var backupRoot = Path.Combine(Path.GetTempPath(), "coolwsl-tests", Guid.NewGuid().ToString("N"));
        string? backupAtWrite = null;
        var mockFileService = new Mock<IWslDistroFileService>();
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Present, "[boot]\nsystemd=false\n", null));
        mockFileService.Setup(f => f.WriteTextAsync("Ubuntu", "/etc/wsl.conf", It.IsAny<string>(), true, It.IsAny<CancellationToken>()))
            .Callback(() => backupAtWrite = Directory.GetFiles(Path.Combine(backupRoot, "Ubuntu")).Select(File.ReadAllText).Single())
            .ReturnsAsync(new DistroFileWriteResult(true, null));
        var service = new WslDistroConfigService(mockFileService.Object, new Mock<IWslDistroService>().Object, backupRoot);

        try
        {
            var result = await service.SaveAsync("Ubuntu", IniParser.Parse("[boot]\nsystemd=true\n"), CreateCapabilities());

            Assert.AreEqual("[boot]\nsystemd=false\n", backupAtWrite);
            Assert.IsNotNull(result.BackupPath);
        }
        finally
        {
            Directory.Delete(backupRoot, true);
        }
    }

    [TestMethod]
    public async Task SaveAsync_BackupCannotBeWritten_DoesNotOverwrite()
    {
        var blockingFile = Path.Combine(Path.GetTempPath(), "coolwsl-tests-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(blockingFile, "not a directory");
        var mockFileService = new Mock<IWslDistroFileService>();
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Present, "[boot]\nsystemd=false\n", null));
        var service = new WslDistroConfigService(mockFileService.Object, new Mock<IWslDistroService>().Object, blockingFile);

        try
        {
            await Assert.ThrowsAsync<IOException>(() =>
                service.SaveAsync("Ubuntu", IniParser.Parse("[boot]\nsystemd=true\n"), CreateCapabilities()));

            mockFileService.Verify(f => f.WriteTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
        }
        finally
        {
            File.Delete(blockingFile);
        }
    }

    [TestMethod]
    public async Task RestoreDefaultsAsync_CurrentFileCannotBeRead_FailsWithoutDeleting()
    {
        var mockFileService = new Mock<IWslDistroFileService>();
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Failed, "", ReadError));
        var service = new WslDistroConfigService(mockFileService.Object, new Mock<IWslDistroService>().Object);

        var result = await service.RestoreDefaultsAsync("Ubuntu");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.ErrorMessage, ReadError.Summary);
        Assert.IsNull(result.BackupPath);
        mockFileService.Verify(f => f.DeleteAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task ProbeAsync_PassesUserValueAsArgumentNotShellText()
    {
        var mockDistroService = new Mock<IWslDistroService>();
        var calls = new List<(string Script, IReadOnlyList<string> Arguments)>();
        mockDistroService.Setup(d => d.RunInDistroAsync("Ubuntu", It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .Callback<string, string, IReadOnlyList<string>, TimeSpan?, CancellationToken>((_, script, arguments, _, _) => calls.Add((script, arguments)))
            .ReturnsAsync(CommandResult.Succeeded(new WslCommand("wsl.exe", new[] { "x" }), DateTimeOffset.Now, DateTimeOffset.Now, "uid=1000(debian)", "", 0));
        var service = new WslDistroConfigService(new Mock<IWslDistroFileService>().Object, mockDistroService.Object);

        await service.ProbeAsync("Ubuntu", IniParser.Parse("[user]\ndefault=debian\n"));

        Assert.AreEqual(1, calls.Count);
        Assert.IsFalse(calls[0].Script.Contains("debian"), calls[0].Script);
        CollectionAssert.AreEqual(new[] { "debian" }, calls[0].Arguments.ToArray());
    }

    [TestMethod]
    public async Task ProbeAsync_InvalidValue_IsSkippedWithoutRunningAnything()
    {
        var mockDistroService = new Mock<IWslDistroService>(MockBehavior.Strict);
        var service = new WslDistroConfigService(new Mock<IWslDistroFileService>().Object, mockDistroService.Object);

        var results = await service.ProbeAsync("Ubuntu", IniParser.Parse("[user]\ndefault=x; touch /tmp/pwn\n"));

        Assert.AreEqual(WslConfigProbeStatus.Skipped, results.Single().Status);
        Assert.AreEqual("user.default", results.Single().KeyId);
    }

    [TestMethod]
    public async Task ProbeAsync_FindsKeyInRepeatedSection()
    {
        var mockDistroService = new Mock<IWslDistroService>();
        mockDistroService.Setup(d => d.RunInDistroAsync("Ubuntu", It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CommandResult.Succeeded(new WslCommand("wsl.exe", new[] { "x" }), DateTimeOffset.Now, DateTimeOffset.Now, "ok", "", 0));
        var service = new WslDistroConfigService(new Mock<IWslDistroFileService>().Object, mockDistroService.Object);

        var results = await service.ProbeAsync("Ubuntu", IniParser.Parse("[network]\ngenerateHosts=true\n[time]\nuseWindowsTimezone=true\n[network]\nhostname=dev\n"));

        CollectionAssert.AreEquivalent(new[] { "network.generateHosts", "network.hostname", "time.useWindowsTimezone" }, results.Select(r => r.KeyId).ToArray());
    }

    [TestMethod]
    [DataRow("[boot]\nsystemd=true\n", 0, WslConfigProbeStatus.Effective)]
    [DataRow("[boot]\nsystemd=true\n", 1, WslConfigProbeStatus.NotEffective)]
    [DataRow("[boot]\nsystemd=false\n", 0, WslConfigProbeStatus.NotEffective)]
    [DataRow("[boot]\nsystemd=0\n", 1, WslConfigProbeStatus.Effective)]
    [DataRow("[network]\nhostname=wanted\n", 0, WslConfigProbeStatus.Effective)]
    [DataRow("[network]\nhostname=wanted\n", 1, WslConfigProbeStatus.NotEffective)]
    [DataRow("[network]\nhostname=my_host\n", 2, WslConfigProbeStatus.Unknown)]
    public async Task ProbeAsync_ComparesTheResultWithTheConfiguredValue(string content, int exitCode, WslConfigProbeStatus expected)
    {
        var command = new WslCommand("wsl.exe", new[] { "x" });
        var mockDistroService = new Mock<IWslDistroService>();
        mockDistroService.Setup(d => d.RunInDistroAsync("Ubuntu", It.IsAny<string>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<TimeSpan?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(exitCode == 0
                ? CommandResult.Succeeded(command, DateTimeOffset.Now, DateTimeOffset.Now, "", "", 0)
                : CommandResult.Failed(command, DateTimeOffset.Now, DateTimeOffset.Now, "", "", exitCode, ReadError));
        var service = new WslDistroConfigService(new Mock<IWslDistroFileService>().Object, mockDistroService.Object);

        var results = await service.ProbeAsync("Ubuntu", IniParser.Parse(content));

        Assert.AreEqual(expected, results.Single().Status);
    }

    [TestMethod]
    public async Task SaveAsync_FileChangedSinceLoad_RefusesToWrite()
    {
        var mockFileService = new Mock<IWslDistroFileService>();
        mockFileService.Setup(f => f.ReadTextAsync("Ubuntu", "/etc/wsl.conf", true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistroFileReadResult(DistroFileStatus.Present, "[boot]\ncommand=new\n", null));
        var service = new WslDistroConfigService(mockFileService.Object, new Mock<IWslDistroService>().Object);

        await Assert.ThrowsExactlyAsync<WslDistroConfigChangedException>(() =>
            service.SaveAsync("Ubuntu", IniParser.Parse("[boot]\nsystemd=true\n"), CreateCapabilities(), loadedContent: "[boot]\n"));

        mockFileService.Verify(f => f.WriteTextAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static WslDistroCapabilityContext CreateCapabilities()
        => new(26100, "2.0.0", 2, false, Array.Empty<string>());
}
