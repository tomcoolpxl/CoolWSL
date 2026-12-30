using CoolWSL.Wsl.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;

namespace CoolWSL.Tests.Wsl;

[TestClass]
public sealed class CommandOutputDecoderTests
{
    [TestMethod]
    public void Decode_Utf16LeWithBom()
    {
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("Ubuntu\r\nDébian 中文\r\n")).ToArray();

        Assert.AreEqual("Ubuntu\r\nDébian 中文\r\n", CommandOutputDecoder.Decode(bytes));
    }

    [TestMethod]
    public void Decode_Utf16LeWithoutBom()
    {
        var bytes = Encoding.Unicode.GetBytes("Default Distribution: Ubuntu\r\n");

        Assert.AreEqual("Default Distribution: Ubuntu\r\n", CommandOutputDecoder.Decode(bytes));
    }

    [TestMethod]
    public void Decode_Utf8Ascii()
    {
        var bytes = Encoding.UTF8.GetBytes("[boot]\nsystemd=true\n");

        Assert.AreEqual("[boot]\nsystemd=true\n", CommandOutputDecoder.Decode(bytes));
    }

    [TestMethod]
    public void Decode_Utf8NonAscii()
    {
        var bytes = Encoding.UTF8.GetBytes("command=echo héllo 中文 €\n");

        Assert.AreEqual("command=echo héllo 中文 €\n", CommandOutputDecoder.Decode(bytes));
    }

    [TestMethod]
    public void Decode_Utf8WithBom_DropsBom()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("ok")).ToArray();

        Assert.AreEqual("ok", CommandOutputDecoder.Decode(bytes));
    }

    [TestMethod]
    public void Decode_Empty()
    {
        Assert.AreEqual(string.Empty, CommandOutputDecoder.Decode(Array.Empty<byte>()));
    }
}
