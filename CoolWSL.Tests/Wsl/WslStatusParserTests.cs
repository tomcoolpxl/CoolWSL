using CoolWSL.Wsl.Parsing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.Wsl;

[TestClass]
public sealed class WslStatusParserTests
{
    private readonly WslStatusParser parser = new();

    [TestMethod]
    public void ParseStatus_ExtractsDocumentedFields()
    {
        const string output = """
Default Distribution: Ubuntu
Default Version: 2
Kernel version: 5.15.153.1-2
""";

        var result = parser.ParseStatus(output);

        Assert.AreEqual("Ubuntu", result.DefaultDistribution);
        Assert.AreEqual(2, result.DefaultVersion);
        Assert.AreEqual("5.15.153.1-2", result.KernelVersion);
        Assert.IsFalse(result.IsDegraded);
    }

    [TestMethod]
    public void ParseStatus_MarksUnknownFormatsAsDegraded()
    {
        const string output = "Etat actuel de WSL";

        var result = parser.ParseStatus(output);

        Assert.IsTrue(result.IsDegraded);
        StringAssert.Contains(result.DegradedReason!, "did not contain any key-value fields");
    }

    [TestMethod]
    public void ParseVersion_ExtractsVersionFields()
    {
        const string output = """
WSL version: 2.3.26.0
Kernel version: 5.15.153.1-2
Windows version: 10.0.26100.3915
""";

        var result = parser.ParseVersion(output);

        Assert.AreEqual("2.3.26.0", result.WslVersion);
        Assert.AreEqual("5.15.153.1-2", result.KernelVersion);
        Assert.AreEqual("10.0.26100.3915", result.WindowsVersion);
        Assert.IsFalse(result.IsDegraded);
    }

    [TestMethod]
    public void ParseVersion_ReadsLocalizedOutputByLinePosition()
    {
        const string german = """
WSL-Version: 2.7.3.0
Kernelversion: 6.6.114.1-1
WSLg-Version: 1.0.73
MSRDC-Version: 1.2.6676
Direct3D-Version: 1.611.1-81528511
DXCore-Version: 10.0.26100.1-240331-1435.ge-release
Windows-Version: 10.0.26300.1
""";
        const string french = """
Version WSL : 2.7.3.0
Version du noyau : 6.6.114.1-1
Version WSLg : 1.0.73
Version MSRDC : 1.2.6676
Version direct3D : 1.611.1-81528511
Version de DXCore : 10.0.26100.1-240331-1435.ge-release
Version de Windows : 10.0.26300.1
""";

        foreach (var output in new[] { german, french })
        {
            var result = parser.ParseVersion(output);

            Assert.AreEqual("2.7.3.0", result.WslVersion);
            Assert.AreEqual("6.6.114.1-1", result.KernelVersion);
            Assert.AreEqual("10.0.26300.1", result.WindowsVersion);
            Assert.IsFalse(result.IsDegraded);
        }
    }

    [TestMethod]
    public void ParseVersion_UnknownLabelsWithUnexpectedLineCount_StaysDegraded()
    {
        const string output = """
WSL-Version: 2.7.3.0
Kernelversion: 6.6.114.1-1
""";

        var result = parser.ParseVersion(output);

        Assert.IsNull(result.WslVersion);
        Assert.IsTrue(result.IsDegraded);
    }
}
