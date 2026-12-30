using CoolWSL.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.Core;

[TestClass]
public sealed class FileAppLoggerTests
{
    private string? logDirectory;

    [TestCleanup]
    public void Cleanup()
    {
        if (logDirectory is not null && Directory.Exists(logDirectory))
        {
            Directory.Delete(logDirectory, recursive: true);
        }
    }

    [TestMethod]
    public void LogInfo_StoresMetadataEntry()
    {
        var logger = CreateLogger();

        logger.LogInfo("WSL.Command", "Command=wsl --status; Status=Succeeded");

        var entry = logger.GetEntries().Single();
        Assert.AreEqual("Info", entry.Level);
        Assert.AreEqual("WSL.Command", entry.Area);
        StringAssert.Contains(entry.Message, "Status=Succeeded");
    }

    [TestMethod]
    public void GetEntries_ReturnsNewestFirst()
    {
        var timeProvider = new IncrementingTimeProvider();
        var logger = CreateLogger(timeProvider);

        logger.LogInfo("First", "Older");
        logger.LogInfo("Second", "Newer");

        var entries = logger.GetEntries();
        Assert.AreEqual("Second", entries[0].Area);
        Assert.AreEqual("First", entries[1].Area);
    }

    [TestMethod]
    public void LogInfo_WhenLogDirectoryCannotBeCreated_DoesNotThrow()
    {
        logDirectory = Path.Combine(Path.GetTempPath(), "CoolWSL.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(logDirectory);
        var blockingFile = Path.Combine(logDirectory, "not-a-directory");
        File.WriteAllText(blockingFile, string.Empty);
        var logger = new FileAppLogger(TimeProvider.System, blockingFile);

        logger.LogInfo("Area", "Message");
    }

    [TestMethod]
    public void LogInfo_WhileAnotherInstanceHoldsTheLogOpen_StillAppends()
    {
        var logger = CreateLogger();
        logger.LogInfo("First", "Creates the file");
        var logPath = Directory.EnumerateFiles(logDirectory!, "*.log").Single();

        // A second app instance keeps the file open for appending.
        using (new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
        {
            logger.LogInfo("Second", "Written while shared");
            Assert.AreEqual(2, logger.GetEntries().Count);
        }
    }

    private FileAppLogger CreateLogger(TimeProvider? timeProvider = null)
    {
        logDirectory = Path.Combine(Path.GetTempPath(), "CoolWSL.Tests", Guid.NewGuid().ToString("N"));
        return new FileAppLogger(timeProvider ?? TimeProvider.System, logDirectory);
    }

    private sealed class IncrementingTimeProvider : TimeProvider
    {
        private DateTimeOffset current = new(2026, 5, 2, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            current = current.AddSeconds(1);
            return current;
        }
    }
}
