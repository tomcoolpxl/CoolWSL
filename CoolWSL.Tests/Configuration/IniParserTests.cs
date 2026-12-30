using CoolWSL.Core.Models.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.Configuration;

[TestClass]
public class IniParserTests
{
    [TestMethod]
    public void EmptyFile_ReturnsEmptyDocument()
    {
        var doc = IniParser.Parse("");
        Assert.AreEqual(0, doc.Sections.Count);
        Assert.AreEqual("", doc.Serialize()); // Empty string for empty file
    }

    [TestMethod]
    public void SingleSection_SingleKey_RoundTrips()
    {
        var input = "[boot]\nsystemd=true\n";
        var doc = IniParser.Parse(input);
        
        Assert.AreEqual(1, doc.Sections.Count);
        Assert.AreEqual("boot", doc.Sections[0].Name);
        Assert.AreEqual(1, doc.Sections[0].Body.OfType<IniEntry>().Count());
        Assert.AreEqual("true", doc.Sections[0].Entry("systemd")!.Value);
        
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void Comments_PreservedVerbatim()
    {
        var input = "# comment1\n; comment2\n[boot]\n# comment3\nsystemd=true\n";
        var doc = IniParser.Parse(input);
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void MalformedLines_Preserved()
    {
        var input = "not a section\n[boot]\nsome text\nsystemd=true\n";
        var doc = IniParser.Parse(input);
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void QuotedDrvFsOptions_PreservesRawValue_AndExposesEffectiveValue()
    {
        var input = "[automount]\noptions=\"metadata,uid=1003,gid=1003,umask=077,fmask=11,case=off\"\n";
        var doc = IniParser.Parse(input);
        var entry = doc.Sections[0].Entry("options")!;
        Assert.AreEqual("\"metadata,uid=1003,gid=1003,umask=077,fmask=11,case=off\"", entry.Value);
        Assert.AreEqual("metadata,uid=1003,gid=1003,umask=077,fmask=11,case=off", entry.EffectiveValue);
        
        Assert.AreEqual(input, doc.Serialize());

        var newEntry = new IniEntry {
            Key = "options",
            RawKey = "options",
            Value = "metadata, uid=1003, gid=1003, umask=077",
            OriginalValue = "metadata, uid=1003, gid=1003, umask=077",
            RawLine = null
        };
        var newDoc = doc.WithSection(doc.Sections[0].WithEntry(newEntry));
        var expectedNewOutput = "[automount]\noptions=\"metadata, uid=1003, gid=1003, umask=077\"\n";
        Assert.AreEqual(expectedNewOutput, newDoc.Serialize());
    }

    [TestMethod]
    public void QuotedFreeText_RetainsOuterQuotesInStoredValue()
    {
        var input = "[boot]\ncommand=\"echo \\\"hello\\\"\"\n";

        var doc = IniParser.Parse(input);
        var entry = doc.Sections[0].Entry("command")!;

        Assert.AreEqual("\"echo \\\"hello\\\"\"", entry.Value);
        Assert.AreEqual("echo \"hello\"", entry.EffectiveValue);
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void DuplicateSections_Preserved()
    {
        var input = "[boot]\nsystemd=true\n[boot]\ncommand=test\n";
        var doc = IniParser.Parse(input);
        Assert.AreEqual(2, doc.Sections.Count);
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void DuplicateKeysAndSections_LookupUsesFirstOccurrence()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\nsystemd=false\n[boot]\nsystemd=false\ncommand=x\n");

        Assert.AreEqual(1, doc.Section("boot")!.LineNumber);
        Assert.AreEqual("true", doc.Section("boot")!.Entry("systemd")!.EffectiveValue);
    }

    [TestMethod]
    public void DuplicateKeysAndSections_EditChangesFirstOccurrence()
    {
        var input = "[boot]\nsystemd=true\nsystemd=true\n[boot]\nsystemd=true\n";
        var doc = IniParser.Parse(input);
        var entry = new IniEntry { Key = "systemd", RawKey = "systemd", Value = "false", OriginalValue = "false", RawLine = null };

        var edited = doc.WithSection(doc.Section("boot")!.WithEntry(entry));

        Assert.AreEqual("[boot]\nsystemd=false\nsystemd=true\n[boot]\nsystemd=true\n", edited.Serialize());
    }

    [TestMethod]
    public void InlineComment_ExcludedFromValue_AndRoundTripsUnchanged()
    {
        var input = "[boot]  # boot settings\nsystemd=true   # note\ncommand=\"echo #1\" # run\n";
        var doc = IniParser.Parse(input);

        Assert.AreEqual(1, doc.Sections.Count);
        Assert.AreEqual("boot", doc.Sections[0].Name);
        Assert.AreEqual("true", doc.Section("boot")!.Entry("systemd")!.EffectiveValue);
        Assert.AreEqual("echo #1", doc.Section("boot")!.Entry("command")!.EffectiveValue);
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void InlineComment_KeptWhenEntryIsEdited()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true # note\n");
        var entry = new IniEntry { Key = "systemd", RawKey = "systemd", Value = "false", OriginalValue = "false", RawLine = null };

        var edited = doc.WithSection(doc.Section("boot")!.WithEntry(entry));

        Assert.AreEqual("[boot]\nsystemd=false # note\n", edited.Serialize());
    }

    [TestMethod]
    public void SemicolonLine_IsNotAComment_ButRoundTripsUnchanged()
    {
        var input = "; top\n[boot]\n;systemd=true\nsystemd=false\n";
        var doc = IniParser.Parse(input);

        Assert.IsFalse(doc.Nodes.OfType<IniComment>().Any());
        Assert.IsNull(doc.Section("boot")!.Body.OfType<IniEntry>().FirstOrDefault(e => e.Key.Contains(';')));
        Assert.AreEqual(2, doc.Nodes.OfType<IniMalformedLine>().Count() + doc.Section("boot")!.Body.OfType<IniMalformedLine>().Count());
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void EffectiveValue_FollowsWslQuotingAndEscapes()
    {
        var doc = IniParser.Parse("[boot]\na=\"  x \"\nb=one\" # \"two\nc=x\\\\y\\\"z\\tw\\nv\\bu\nd=plain   \n");
        var section = doc.Section("boot")!;

        Assert.AreEqual("  x ", section.Entry("a")!.EffectiveValue);
        Assert.AreEqual("one # two", section.Entry("b")!.EffectiveValue);
        Assert.AreEqual("x\\y\"z\tw\nv\bu", section.Entry("c")!.EffectiveValue);
        Assert.AreEqual("plain", section.Entry("d")!.EffectiveValue);
    }

    [TestMethod]
    public void LineContinuation_JoinsNextLine_AndRoundTrips()
    {
        var input = "[boot]\ncommand=echo one \\\ntwo\nsystemd=true\n";
        var doc = IniParser.Parse(input);
        var section = doc.Section("boot")!;

        Assert.AreEqual("echo one two", section.Entry("command")!.EffectiveValue);
        Assert.AreEqual("true", section.Entry("systemd")!.EffectiveValue);
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void InvalidEscapeOrUnterminatedQuote_IsMalformed_AndRoundTrips()
    {
        var input = "[boot]\ncommand=echo \\q\nother=\"open\n";
        var doc = IniParser.Parse(input);

        Assert.AreEqual(2, doc.Section("boot")!.Body.OfType<IniMalformedLine>().Count());
        Assert.AreEqual(input, doc.Serialize());
    }

    [TestMethod]
    public void EditedValue_IsQuotedAndEscapedSoWslReadsItBack()
    {
        var values = new[] { "echo #1", "say \"hi\"", "C:\\temp", " lead", "trail ", "a, b", "plain" };
        foreach (var value in values)
        {
            var doc = IniParser.Parse("[boot]\n");
            var entry = new IniEntry { Key = "command", RawKey = "command", Value = value, OriginalValue = value, RawLine = null };
            var serialized = doc.WithSection(doc.Section("boot")!.WithEntry(entry)).Serialize();

            var reparsed = IniParser.Parse(serialized).Section("boot")!.Entry("command")!;
            Assert.AreEqual(value, reparsed.EffectiveValue, serialized);
        }

        var plainDoc = IniParser.Parse("[boot]\n");
        var plainEntry = new IniEntry { Key = "command", RawKey = "command", Value = "plain", OriginalValue = "plain", RawLine = null };
        Assert.AreEqual("[boot]\ncommand=plain\n", plainDoc.WithSection(plainDoc.Section("boot")!.WithEntry(plainEntry)).Serialize());
    }

    [TestMethod]
    public void Entry_FindsKeyThatOnlyAppearsInARepeatedSection()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\n[network]\nhostname=a\n[boot]\ncommand=echo hi\n");

        Assert.AreEqual("echo hi", doc.Entry("boot", "command")!.EffectiveValue);
        Assert.AreEqual("true", doc.Entry("boot", "systemd")!.EffectiveValue);
        Assert.IsNull(doc.Entry("boot", "protectBinfmt"));
    }

    [TestMethod]
    public void Entry_ReturnsFirstOccurrenceAcrossRepeatedSections()
    {
        var doc = IniParser.Parse("[boot]\ncommand=first\n[boot]\ncommand=second\n");

        Assert.AreEqual("first", doc.Entry("BOOT", "Command")!.EffectiveValue);
    }

    [TestMethod]
    public void WithEntry_EditsExistingKeyWhereItStandsInARepeatedSection()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\n[boot]\ncommand=old\n");
        var entry = new IniEntry { Key = "command", RawKey = "command", Value = "new", OriginalValue = "new", RawLine = null };

        Assert.AreEqual("[boot]\nsystemd=true\n[boot]\ncommand=new\n", doc.WithEntry("boot", entry).Serialize());
    }

    [TestMethod]
    public void WithEntry_EditsFirstOccurrenceOnly()
    {
        var doc = IniParser.Parse("[boot]\ncommand=first\n[boot]\ncommand=second\n");
        var entry = new IniEntry { Key = "command", RawKey = "command", Value = "new", OriginalValue = "new", RawLine = null };

        Assert.AreEqual("[boot]\ncommand=new\n[boot]\ncommand=second\n", doc.WithEntry("boot", entry).Serialize());
    }

    [TestMethod]
    public void WithEntry_AddsNewKeyToFirstSectionWithThatName()
    {
        var doc = IniParser.Parse("[boot]\nsystemd=true\n[network]\nhostname=a\n[boot]\ncommand=x\n");
        var entry = new IniEntry { Key = "protectBinfmt", RawKey = "protectBinfmt", Value = "false", OriginalValue = "false", RawLine = null };

        Assert.AreEqual("[boot]\nsystemd=true\nprotectBinfmt=false\n[network]\nhostname=a\n[boot]\ncommand=x\n", doc.WithEntry("boot", entry).Serialize());
    }

    [TestMethod]
    public void WithEntry_AddsMissingSection()
    {
        var doc = IniParser.Parse("[network]\nhostname=a\n");
        var entry = new IniEntry { Key = "systemd", RawKey = "systemd", Value = "true", OriginalValue = "true", RawLine = null };

        Assert.AreEqual("[network]\nhostname=a\n\n[boot]\nsystemd=true\n", doc.WithEntry("boot", entry).Serialize());
    }

    [TestMethod]
    public void WithoutEntry_RemovesKeyFromEveryRepeatedSection()
    {
        var doc = IniParser.Parse("[boot]\ncommand=first\nsystemd=true\n[boot]\ncommand=second\n");

        var edited = doc.WithoutEntry("boot", "command");

        Assert.IsNull(edited.Entry("boot", "command"));
        Assert.AreEqual("[boot]\nsystemd=true\n[boot]\n", edited.Serialize());
    }
}
