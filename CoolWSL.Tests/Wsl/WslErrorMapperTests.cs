using CoolWSL.Core.Models;
using CoolWSL.Wsl.Errors;
using System.ComponentModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.Wsl;

[TestClass]
public sealed class WslErrorMapperTests
{
    private readonly WslErrorMapper mapper = new();

    [TestMethod]
    public void MapFailure_MapsMissingExecutableToNotInstalled()
    {
        var error = mapper.MapFailure(new WslCommand("wsl.exe", Array.Empty<string>()), string.Empty, string.Empty, null, new Win32Exception(2));

        Assert.AreEqual(WslErrorKind.NotInstalled, error.Kind);
    }

    [TestMethod]
    public void MapFailure_MapsUnsupportedCommandLineOption()
    {
        var error = mapper.MapFailure(
            new WslCommand("wsl.exe", new[] { "--version" }),
            string.Empty,
            "Invalid command line option: --version",
            1);

        Assert.AreEqual(WslErrorKind.UnsupportedFeature, error.Kind);
    }

    [TestMethod]
    public void MapFailure_MapsMissingDistribution()
    {
        var error = mapper.MapFailure(
            new WslCommand("wsl.exe", new[] { "--terminate", "Missing" }),
            string.Empty,
            "There is no distribution with the supplied name.",
            1);

        Assert.AreEqual(WslErrorKind.DistroNotFound, error.Kind);
    }

    [TestMethod]
    [DataRow("Er is geen distributie met de opgegeven naam.\nFoutcode: Wsl/Service/WSL_E_DISTRO_NOT_FOUND", WslErrorKind.DistroNotFound)]
    [DataRow("Toegang geweigerd.\nFoutcode: Wsl/Service/E_ACCESSDENIED", WslErrorKind.AccessDenied)]
    public void MapFailure_RecognisesErrorCodesInTranslatedMessages(string message, WslErrorKind expected)
    {
        var error = mapper.MapFailure(new WslCommand("wsl.exe", new[] { "--terminate", "x" }), message, string.Empty, -1);

        Assert.AreEqual(expected, error.Kind);
    }

    [TestMethod]
    public void MapTimeout_InstallPromptMeansNotInstalled()
    {
        var command = new WslCommand("wsl.exe", new[] { "-l", "-v" });
        const string prompt = "The Windows Subsystem for Linux is not installed. You can install by running 'wsl.exe --install'.\nFor more information please visit https://aka.ms/wslinstall";

        Assert.AreEqual(WslErrorKind.NotInstalled, mapper.MapTimeout(command, prompt, string.Empty, TimeSpan.FromSeconds(10)).Kind);
        Assert.AreEqual(WslErrorKind.Timeout, mapper.MapTimeout(command, string.Empty, string.Empty, TimeSpan.FromSeconds(10)).Kind);
    }
}