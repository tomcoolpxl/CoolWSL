using CoolWSL.Core.Models;
using CoolWSL.Core.Services;
using CoolWSL.Wsl.Errors;
using CoolWSL.Wsl.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Text;

namespace CoolWSL.Tests.Wsl;

[TestClass]
public sealed class WslCommandServiceTests
{
    private static readonly TimeProvider TimeProvider = TimeProvider.System;

    [TestMethod]
    public async Task ExecuteAsync_CapturesOutputAndExitCode()
    {
        var service = CreateService();
        var command = new WslCommand(
            "cmd.exe",
            new[] { "/d", "/c", "echo hello & echo problem 1>&2 & exit 7" },
            TimeSpan.FromSeconds(10));

        var result = await service.ExecuteAsync(command);

        Assert.AreEqual(CommandExecutionStatus.Failed, result.Status);
        Assert.AreEqual(7, result.ExitCode);
        StringAssert.Contains(result.StandardOutput, "hello");
        StringAssert.Contains(result.StandardError, "problem");
    }

    [TestMethod]
    public async Task ExecuteAsync_TimesOutLongRunningProcess()
    {
        var service = CreateService();
        var command = new WslCommand(
            "cmd.exe",
            new[] { "/d", "/c", "ping 127.0.0.1 -n 20 > nul" },
            TimeSpan.FromMilliseconds(300));

        var result = await service.ExecuteAsync(command);

        Assert.AreEqual(CommandExecutionStatus.TimedOut, result.Status);
        Assert.AreEqual(WslErrorKind.Timeout, result.Error?.Kind);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelsLongRunningProcess()
    {
        var service = CreateService();
        var command = new WslCommand(
            "cmd.exe",
            new[] { "/d", "/c", "ping 127.0.0.1 -n 20 > nul" },
            TimeSpan.FromSeconds(10));
        using var cancellationTokenSource = new CancellationTokenSource(millisecondsDelay: 300);

        var result = await service.ExecuteAsync(command, cancellationTokenSource.Token);

        Assert.AreEqual(CommandExecutionStatus.Cancelled, result.Status);
        Assert.AreEqual(WslErrorKind.Cancelled, result.Error?.Kind);
    }

    [TestMethod]
    public async Task ExecuteAsync_DetectsUnicodeEncodingForRedirectedOutput()
    {
        var service = CreateService();
        var command = new WslCommand(
            "pwsh",
            [
                "-NoProfile",
                "-Command",
                "[Console]::OutputEncoding = [System.Text.Encoding]::Unicode; [Console]::Out.Write('Default Distribution: archlinux`r`nDefault Version: 2`r`n')"
            ],
            TimeSpan.FromSeconds(10));

        var result = await service.ExecuteAsync(command);

        Assert.AreEqual(CommandExecutionStatus.Succeeded, result.Status);
        StringAssert.Contains(result.StandardOutput, "Default Distribution: archlinux");
        StringAssert.Contains(result.StandardOutput, "Default Version: 2");
        Assert.IsFalse(result.StandardOutput.Contains('\0'));
    }

    [TestMethod]
    public async Task ExecuteWithStdinAsync_ReadsRedirectedOutputBeforeLargeStdinCompletes()
    {
        var service = CreateService();
        var line = new string('a', 256);
        var stdin = string.Concat(Enumerable.Repeat(line + "\n", 12000));
        var command = new WslCommand(
            "pwsh",
            new[]
            {
                "-NoProfile",
                "-Command",
                "$reader = [Console]::In; while (($line = $reader.ReadLine()) -ne $null) { [Console]::Out.WriteLine($line) }"
            },
            TimeSpan.FromSeconds(10));

        var result = await service.ExecuteWithStdinAsync(command, stdin);

        Assert.AreEqual(CommandExecutionStatus.Succeeded, result.Status);
        Assert.AreEqual(string.Empty, result.StandardError);
        Assert.IsTrue(result.StandardOutput.Length >= stdin.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_DecodesUtf8AndUtf16OutputByDetection()
    {
        var service = CreateService();
        var command = new WslCommand(
            "pwsh",
            [
                "-NoProfile",
                "-Command",
                "$o = [Console]::OpenStandardOutput(); $b = [Text.Encoding]::UTF8.GetBytes('héllo 中文'); $o.Write($b, 0, $b.Length); $o.Flush(); " +
                "$e = [Console]::OpenStandardError(); $c = [Text.Encoding]::Unicode.GetBytes('Erreur: 中文'); $e.Write($c, 0, $c.Length); $e.Flush()"
            ],
            TimeSpan.FromSeconds(10));

        var result = await service.ExecuteAsync(command);

        Assert.AreEqual(CommandExecutionStatus.Succeeded, result.Status, result.StandardError);
        Assert.AreEqual("héllo 中文", result.StandardOutput);
        Assert.AreEqual("Erreur: 中文", result.StandardError);
    }

    [TestMethod]
    public async Task ExecuteWithStdinAsync_WritesUtf8WithoutBom()
    {
        var service = CreateService();
        var stdin = "[boot]\ncommand=echo héllo 中文 €\n";
        var command = new WslCommand(
            "pwsh",
            [
                "-NoProfile",
                "-Command",
                "$i = [Console]::OpenStandardInput(); $m = [IO.MemoryStream]::new(); $i.CopyTo($m); $o = [Console]::OpenStandardOutput(); $o.Write($m.ToArray(), 0, [int]$m.Length); $o.Flush()"
            ],
            TimeSpan.FromSeconds(10));

        var result = await service.ExecuteWithStdinAsync(command, stdin);

        Assert.AreEqual(CommandExecutionStatus.Succeeded, result.Status, result.StandardError);
        Assert.AreEqual(stdin, result.StandardOutput);
    }

    [TestMethod]
    public async Task ExecuteAsync_AppliesDefaultTimeoutWhenCommandHasNone()
    {
        var service = new WslCommandService(new WslErrorMapper(), new NullAppLogger(), TimeProvider, TimeSpan.FromMilliseconds(300));
        var command = new WslCommand(
            "cmd.exe",
            new[] { "/d", "/c", "ping 127.0.0.1 -n 20 > nul" });

        var result = await service.ExecuteAsync(command);

        Assert.AreEqual(CommandExecutionStatus.TimedOut, result.Status);
        Assert.AreEqual(WslErrorKind.Timeout, result.Error?.Kind);
    }

    [TestMethod]
    public async Task ExecuteWithStdinAsync_ProcessExitsWithoutReadingStdin_ReturnsFailedResult()
    {
        var service = CreateService();
        var stdin = new string('a', 8 * 1024 * 1024);
        var command = new WslCommand(
            "cmd.exe",
            new[] { "/d", "/c", "exit 0" },
            TimeSpan.FromSeconds(10));

        var result = await service.ExecuteWithStdinAsync(command, stdin);

        Assert.AreEqual(CommandExecutionStatus.Failed, result.Status);
        Assert.IsNotNull(result.Error);
    }

    [TestMethod]
    public void CreateStartInfo_SetsWslUtf8OnlyForWslExe()
    {
        var wsl = WslCommandService.CreateStartInfo(new WslCommand("wsl.exe", new[] { "--status" }), redirectStandardInput: false);
        var wslFullPath = WslCommandService.CreateStartInfo(new WslCommand(@"C:\Windows\System32\WSL.EXE", new[] { "--status" }), redirectStandardInput: false);
        var other = WslCommandService.CreateStartInfo(new WslCommand("cmd.exe", new[] { "/c", "ver" }), redirectStandardInput: false);

        Assert.AreEqual("1", wsl.Environment["WSL_UTF8"]);
        Assert.AreEqual("1", wslFullPath.Environment["WSL_UTF8"]);
        Assert.AreEqual(Environment.GetEnvironmentVariable("WSL_UTF8"), other.Environment.TryGetValue("WSL_UTF8", out var value) ? value : null);
    }

    [TestMethod]
    public void CreateStartInfo_UsesUtf8WithoutBomForRedirectedStdin()
    {
        var startInfo = WslCommandService.CreateStartInfo(new WslCommand("wsl.exe", new[] { "--status" }), redirectStandardInput: true);

        Assert.IsTrue(startInfo.RedirectStandardInput);
        Assert.AreEqual(Encoding.UTF8.WebName, startInfo.StandardInputEncoding?.WebName);
        Assert.AreEqual(0, startInfo.StandardInputEncoding!.GetPreamble().Length);
    }

    private static WslCommandService CreateService()
        => new(new WslErrorMapper(), new NullAppLogger(), TimeProvider);
}