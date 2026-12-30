using CoolWSL.Core.Models;
using CoolWSL.Core.Models.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.Configuration;

[TestClass]
public class WslDistroConfigValidatorTests
{
    private static WslDistroCapabilityContext CreateContext(int build = 26100, int wslVersion = 2)
        => new(build, "2.0.0", wslVersion, false, Array.Empty<string>());

    [TestMethod]
    public void ValidMinimalBootSystemd_ZeroIssues()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());
        
        Assert.AreEqual(0, result.Issues.Count, "Issues: " + string.Join(", ", result.Issues.Select(i => i.Message)));
    }

    [TestMethod]
    public void BootSystemdOnWin10_ReturnsCapabilityInfo()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext(build: 19045));
        
        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Information, result.Issues[0].Severity);
    }

    [TestMethod]
    public void BootSystemdInvalidType_ReturnsBlockingError()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=maybe\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());
        
        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Error, result.Issues[0].Severity);
    }

    [TestMethod]
    public void InvalidDrvFsUid_ReturnsError()
    {
        var doc = IniParser.Parse("[automount]\noptions=metadata,uid=abc\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());
        
        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Error, result.Issues[0].Severity);
    }

    [TestMethod]
    public void UnknownDrvFsToken_ReturnsWarning()
    {
        var doc = IniParser.Parse("[automount]\noptions=metadata,unknownThing\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());
        
        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Warning, result.Issues[0].Severity);
    }

    [TestMethod]
    public void UnknownSection_ReturnsWarning()
    {
        var doc = IniParser.Parse("[fileServer]\nenabled=true\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());
        
        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Warning, result.Issues[0].Severity);
    }

    [TestMethod]
    public void DuplicateSection_ReturnsWarning()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\n[boot]\ncommand=test\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());
        
        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Warning, result.Issues[0].Severity);
        Assert.IsTrue(result.Issues[0].Message.Contains("Duplicate section"));
    }

    [TestMethod]
    public void DuplicateKey_ReturnsWarning()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\nsystemd=false\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());
        
        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Warning, result.Issues[0].Severity);
        Assert.IsTrue(result.Issues[0].Message.Contains("Duplicate key"));
    }

    [TestMethod]
    public void DuplicateKey_SaysLaterDuplicatesAreIgnored()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\nsystemd=false\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.AreEqual(3, result.Issues[0].LineNumber);
        Assert.IsTrue(result.Issues[0].Message.Contains("ignored by WSL"), result.Issues[0].Message);
    }

    [TestMethod]
    public void DuplicateSection_SaysLaterDuplicatesAreIgnored()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\n[boot]\ncommand=test\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.IsTrue(result.Issues[0].Message.Contains("ignored by WSL"), result.Issues[0].Message);
    }

    [TestMethod]
    public void DuplicateKeyInRepeatedSection_ReturnsWarning()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\n[boot]\nsystemd=false\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.IsTrue(result.Issues.Any(i => i.LineNumber == 4 && i.Message.Contains("Duplicate key")));
    }

    [TestMethod]
    public void InlineComments_ValidateCleanly()
    {
        var doc = IniParser.Parse("[boot] # x\nsystemd=true # note\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.AreEqual(0, result.Issues.Count, "Issues: " + string.Join(", ", result.Issues.Select(i => i.Message)));
    }

    [TestMethod]
    public void SemicolonLine_ReturnsNonBlockingWarning()
    {
        var doc = IniParser.Parse("[boot]\n; old comment\nsystemd=true\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Warning, result.Issues[0].Severity);
        Assert.AreEqual(2, result.Issues[0].LineNumber);
        StringAssert.Contains(result.Issues[0].Message, "';'");
    }

    [TestMethod]
    public void InvalidEscape_ReturnsBlockingError()
    {
        var doc = IniParser.Parse("[boot]\ncommand=echo \\q\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Error, result.Issues[0].Severity);
    }

    [TestMethod]
    public void EditedValueWithControlCharacter_ReturnsBlockingError()
    {
        foreach (var value in new[] { "echo a\nrm -rf /", "echo a\r", "a\u0001b" })
        {
            var doc = IniParser.Parse("[boot]\n");
            var entry = new IniEntry { Key = "command", RawKey = "command", Value = value, OriginalValue = value, RawLine = null };
            doc = doc.WithSection(doc.Section("boot")!.WithEntry(entry));

            var result = WslDistroConfigValidator.Validate(doc, CreateContext());

            Assert.IsTrue(result.Issues.Any(i => i.Severity == WslConfigValidationSeverity.Error), value);
        }
    }

    [TestMethod]
    public void ShortOctalMasks_AreAccepted()
    {
        var doc = IniParser.Parse("[automount]\noptions=metadata,umask=22,fmask=11,dmask=0\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.AreEqual(0, result.Issues.Count, "Issues: " + string.Join(", ", result.Issues.Select(i => i.Message)));
    }

    [TestMethod]
    public void TooLongOctalMask_ReturnsError()
    {
        var doc = IniParser.Parse("[automount]\noptions=umask=00022\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.AreEqual(1, result.Issues.Count);
        Assert.AreEqual(WslConfigValidationSeverity.Error, result.Issues[0].Severity);
    }

    [TestMethod]
    public void KeysDocumentedOnTheWslConfigPage_AreKnown()
    {
        var doc = IniParser.Parse("[automount]\nldconfig=true\ncgroups=v1\n[boot]\ninitTimeout=20000\n[gpu]\nappendLibPath=false\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.AreEqual(0, result.Issues.Count, "Issues: " + string.Join(", ", result.Issues.Select(i => i.Message)));
    }

    [TestMethod]
    public void NewKeys_AreTypeChecked()
    {
        var doc = IniParser.Parse("[automount]\nldconfig=yes\ncgroups=v3\n[boot]\ninitTimeout=ten\n[gpu]\nappendLibPath=2\n");
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.AreEqual(4, result.Issues.Count(i => i.Severity == WslConfigValidationSeverity.Error), "Issues: " + string.Join(", ", result.Issues.Select(i => i.Message)));
    }

    [TestMethod]
    [DataRow("[boot]\nsystemd=1\n")]
    [DataRow("[boot]\nsystemd=0\n")]
    [DataRow("[network]\nhostname=dev.local\n")]
    [DataRow("[network]\nhostname=x\n")]
    public void ValuesWslAccepts_ZeroIssues(string content)
    {
        var result = WslDistroConfigValidator.Validate(IniParser.Parse(content), CreateContext());

        Assert.AreEqual(0, result.Issues.Count, "Issues: " + string.Join(", ", result.Issues.Select(i => i.Message)));
    }

    [TestMethod]
    [DataRow("[network]\nhostname=my_host\n")]
    [DataRow("[user]\ndefault=john.doe\n")]
    public void UnusualNames_ReturnNonBlockingWarning(string content)
    {
        var result = WslDistroConfigValidator.Validate(IniParser.Parse(content), CreateContext());

        Assert.AreEqual(WslConfigValidationSeverity.Warning, result.Issues.Single().Severity);
    }

    [TestMethod]
    [DataRow("[ boot ]")]
    [DataRow("[boot ]")]
    [DataRow("[my-section]")]
    [DataRow("[]")]
    public void SectionHeaderWslRejects_IsReportedAndNotInEffect(string header)
    {
        var content = header + "\nsystemd=true\n";
        var doc = IniParser.Parse(content);
        var result = WslDistroConfigValidator.Validate(doc, CreateContext());

        Assert.IsTrue(result.HasErrors);
        Assert.IsNull(doc.Entry("boot", "systemd"));
        Assert.AreEqual(content, doc.Serialize());
    }
}
