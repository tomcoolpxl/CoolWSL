using CoolWSL.Configuration.Services;
using CoolWSL.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.Configuration;

[TestClass]
public sealed class WslGlobalConfigServiceTests
{
    private string? tempRoot;

    [TestCleanup]
    public void Cleanup()
    {
        if (tempRoot is not null && Directory.Exists(tempRoot))
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    [TestMethod]
    public void Validate_AcceptsDocumentedGlobalConfig()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            # Settings apply to WSL 2 distros.
            [wsl2]
            memory=8GB
            processors=4
            localhostForwarding=true

            [experimental]
            sparseVhd=false
            """);

        Assert.IsFalse(result.HasErrors);
        Assert.AreEqual(0, result.Issues.Count);
    }

    [TestMethod]
    public void Validate_ReportsMalformedSyntaxAsBlockingError()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2
            memory=8GB
            processors
            """);

        Assert.IsTrue(result.HasErrors);
        StringAssert.Contains(string.Join('\n', result.Issues.Select(static issue => issue.Message)), "Section headers");
    }

    [TestMethod]
    public void Validate_PreservesUnknownKeysAsWarnings()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2]
            futureSetting=enabled
            """);

        Assert.IsFalse(result.HasErrors);
        Assert.IsTrue(result.HasWarnings);
        StringAssert.Contains(result.Issues.Single().Message, "will be preserved");
    }

    [TestMethod]
    public void Validate_AcceptsInlineCommentsAndQuotedValues()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2] # main
            memory=8GB # half
            localhostForwarding="true"
            processors=4
            """);

        Assert.AreEqual(0, result.Issues.Count, string.Join('\n', result.Issues.Select(static issue => issue.Message)));
    }

    [TestMethod]
    public void Validate_ReportsSemicolonLineAsNonBlockingWarning()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2]
            ; memory=8GB
            """);

        Assert.IsFalse(result.HasErrors);
        Assert.AreEqual(WslConfigValidationSeverity.Warning, result.Issues.Single().Severity);
        StringAssert.Contains(result.Issues.Single().Message, "';'");
    }

    [TestMethod]
    public void Validate_ReportsInvalidEscapeAsBlockingError()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2]
            kernel=C:\temp\kernel
            """);

        Assert.IsTrue(result.HasErrors);
    }

    [TestMethod]
    public void Validate_DuplicateKeySaysWslKeepsFirstValue()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2]
            memory=8GB
            memory=4GB
            """);

        var issue = result.Issues.Single();
        Assert.AreEqual(3, issue.LineNumber);
        StringAssert.Contains(issue.Message, "first");
    }

    [TestMethod]
    public async Task ReadAsync_WhenMissing_ReturnsEmptyDefaultDocument()
    {
        var service = CreateService(out var configPath, out _);

        var document = await service.ReadAsync();

        Assert.AreEqual(configPath, document.Path);
        Assert.IsFalse(document.Exists);
        Assert.AreEqual(string.Empty, document.Content);
        Assert.IsFalse(document.Validation.HasErrors);
    }

    [TestMethod]
    public async Task SaveAsync_WritesRawContentWithoutNormalizing()
    {
        var service = CreateService(out var configPath, out _);
        var content =
            """
            # Keep this comment.
            [wsl2]
            memory=4GB

            [unknown]
            custom=true
            """;

        await service.SaveAsync(content);

        Assert.AreEqual(content, await File.ReadAllTextAsync(configPath));
    }

    [TestMethod]
    public async Task SaveAsync_CreatesBackupBeforeOverwrite()
    {
        var service = CreateService(out var configPath, out var backupDirectory);
        await File.WriteAllTextAsync(configPath, "[wsl2]\nmemory=2GB\n");

        var result = await service.SaveAsync("[wsl2]\nmemory=4GB\n");

        Assert.IsNotNull(result.BackupPath);
        Assert.IsTrue(File.Exists(result.BackupPath));
        Assert.IsTrue(result.BackupPath.StartsWith(backupDirectory, StringComparison.Ordinal));
        Assert.AreEqual("[wsl2]\nmemory=2GB\n", await File.ReadAllTextAsync(result.BackupPath));
        Assert.AreEqual("[wsl2]\nmemory=4GB\n", await File.ReadAllTextAsync(configPath));
    }

    [TestMethod]
    public async Task SaveAsync_DoesNotWriteMalformedConfig()
    {
        var service = CreateService(out var configPath, out _);
        await File.WriteAllTextAsync(configPath, "[wsl2]\nmemory=2GB\n");

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => service.SaveAsync("[wsl2]\nmemory=nope\n"));

        Assert.AreEqual("[wsl2]\nmemory=2GB\n", await File.ReadAllTextAsync(configPath));
    }

    private WslGlobalConfigService CreateService(out string configPath, out string backupDirectory)
    {
        tempRoot = Path.Combine(Path.GetTempPath(), "CoolWSL.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        configPath = Path.Combine(tempRoot, ".wslconfig");
        backupDirectory = Path.Combine(tempRoot, "Backups");

        return new WslGlobalConfigService(new FixedTimeProvider(), configPath, backupDirectory);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
            => new(2026, 5, 2, 12, 34, 56, TimeSpan.Zero);
    }

    [TestMethod]
    public void Validate_AcceptsEveryKeyDocumentedOnTheWslConfigPage()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2]
            kernel=C:\\temp\\kernel
            kernelModules=C:\\temp\\modules.vhdx
            memory=8GB
            processors=4
            localhostForwarding=true
            kernelCommandLine=vsyscall=emulate
            safeMode=false
            swap=8GB
            swapFile=C:\\temp\\wsl-swap.vhdx
            guiApplications=true
            debugConsole=false
            maxCrashDumpCount=10
            nestedVirtualization=true
            vmIdleTimeout=60000
            dnsProxy=true
            networkingMode=mirrored
            firewall=true
            dnsTunneling=true
            autoProxy=true
            defaultVhdSize=1099511627776
            virtiofs=false
            kernelDebugPort=0
            gpuSupport=true
            systemDistro=C:\\temp\\system.vhd
            telemetry=true
            debugConsoleLogFile=C:\\temp\\console.log
            kernelBootTimeout=30000
            distributionStartTimeout=60000
            mountDeviceTimeout=5000
            crashDumpFolder=C:\\temp\\wsl-crashes
            loadDefaultKernelModules=true
            loadKernelModules=nf_tables,vxlan
            isolateDistroCgroup=true

            [general]
            instanceIdleTimeout=-1
            distributionInstallPath=C:\\wsl

            [experimental]
            autoMemoryReclaim=gradual
            sparseVhd=false
            bestEffortDnsParsing=false
            dnsTunnelingIpAddress=10.255.255.254
            initialAutoProxyTimeout=1000
            ignoredPorts=3000,9000,9090
            hostAddressLoopback=false
            """);

        Assert.AreEqual(0, result.Issues.Count, string.Join("; ", result.Issues.Select(static issue => issue.Message)));
    }

    [TestMethod]
    public void Validate_ChecksNewTypedKeys()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2]
            gpuSupport=maybe
            kernelBootTimeout=soon

            [general]
            instanceIdleTimeout=-2
            """);

        Assert.AreEqual(3, result.Issues.Count(static issue => issue.Severity == WslConfigValidationSeverity.Error), string.Join("; ", result.Issues.Select(static issue => issue.Message)));
    }

    [TestMethod]
    [DataRow("memory=8G", true)]
    [DataRow("memory=8GB", true)]
    [DataRow("memory=8589934592", true)]
    [DataRow("memory=8 GB", false)]
    [DataRow("memory=8gb", false)]
    [DataRow("firewall=1", true)]
    [DataRow("firewall=yes", false)]
    [DataRow("vmIdleTimeout=-1", true)]
    [DataRow("vmIdleTimeout=soon", false)]
    [DataRow("networkingMode=VirtioProxy", true)]
    public void Validate_FollowsWslsOwnValueRules(string setting, bool isAccepted)
    {
        var service = CreateService(out _, out _);

        var result = service.Validate("[wsl2]\n" + setting + "\n");

        Assert.AreEqual(isAccepted ? 0 : 1, result.Issues.Count, string.Join("; ", result.Issues.Select(static issue => issue.Message)));
    }

    [TestMethod]
    public void Validate_UndocumentedEnumerationValue_WarnsWithWslsFallback()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2]
            networkingMode=bridgedd

            [experimental]
            autoMemoryReclaim=sometimes
            """);

        Assert.IsFalse(result.HasErrors);
        Assert.AreEqual(2, result.Issues.Count);
        StringAssert.Contains(result.Issues[0].Message, "NAT");
        StringAssert.Contains(result.Issues[1].Message, "dropCache");
    }

    [TestMethod]
    public void Validate_DocumentedEnumerationValuesInAnyCase_AreAccepted()
    {
        var service = CreateService(out _, out _);

        var result = service.Validate(
            """
            [wsl2]
            networkingMode=NAT

            [experimental]
            autoMemoryReclaim=dropCache
            """);

        Assert.AreEqual(0, result.Issues.Count, string.Join("; ", result.Issues.Select(static issue => issue.Message)));
    }
}
