using CoolWSL.App.ViewModels;
using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.App.Logs;

[TestClass]
public sealed class LogsViewModelTests
{
    private static readonly AppLogEntry[] SampleEntries =
    [
        new(DateTimeOffset.UnixEpoch.AddSeconds(2), "Info", "WSL.Command", "wsl --status succeeded"),
        new(DateTimeOffset.UnixEpoch.AddSeconds(1), "Info", "App.UnhandledException", "boom"),
    ];

    [TestMethod]
    public async Task LoadAsync_ReadsLogFilesWithoutBlockingTheCaller()
    {
        using var release = new ManualResetEventSlim();
        var reader = new FakeLogReader(() =>
        {
            release.Wait(TimeSpan.FromSeconds(5));
            return SampleEntries;
        });
        var viewModel = new LogsViewModel(reader, TimeSpan.Zero);

        var loadTask = viewModel.LoadAsync("All", string.Empty);

        Assert.IsFalse(loadTask.IsCompleted, "The log files must be read off the calling (UI) thread.");
        release.Set();
        await loadTask;
        Assert.AreEqual(2, viewModel.Entries.Count);
    }

    [TestMethod]
    public async Task SearchAsync_FiltersLoadedEntriesWithoutReadingFilesAgain()
    {
        var reader = new FakeLogReader(() => SampleEntries);
        var viewModel = new LogsViewModel(reader, TimeSpan.Zero);
        await viewModel.LoadAsync("All", string.Empty);

        await viewModel.SearchAsync("All", "boom");

        Assert.AreEqual(1, reader.ReadCount);
        Assert.AreEqual("boom", viewModel.Entries.Single().Message);
        Assert.AreEqual("1 of 2 metadata log entries shown.", viewModel.SummaryText);
    }

    [TestMethod]
    public async Task SearchAsync_NewerSearchWinsOverOlderOne()
    {
        var reader = new FakeLogReader(() => SampleEntries);
        var viewModel = new LogsViewModel(reader, TimeSpan.FromMilliseconds(50));
        await viewModel.LoadAsync("All", string.Empty);

        var older = viewModel.SearchAsync("All", "boom");
        var newer = viewModel.SearchAsync("All", "status");
        await Task.WhenAll(older, newer);

        Assert.AreEqual("wsl --status succeeded", viewModel.Entries.Single().Message);
    }

    [TestMethod]
    public async Task LoadAsync_NewerLoadWinsOverOlderOne()
    {
        using var releaseFirst = new ManualResetEventSlim();
        using var firstStarted = new ManualResetEventSlim();
        var calls = 0;
        var reader = new FakeLogReader(() =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                firstStarted.Set();
                releaseFirst.Wait(TimeSpan.FromSeconds(5));
                return SampleEntries;
            }

            return SampleEntries.Take(1).ToArray();
        });
        var viewModel = new LogsViewModel(reader, TimeSpan.Zero);

        var older = viewModel.LoadAsync("All", string.Empty);
        Assert.IsTrue(firstStarted.Wait(TimeSpan.FromSeconds(5)));
        await viewModel.LoadAsync("All", string.Empty);
        releaseFirst.Set();
        await older;

        Assert.AreEqual(1, viewModel.Entries.Count);
    }

    [TestMethod]
    public async Task LoadAsync_ReadFailure_IsReportedNotThrown()
    {
        var viewModel = new LogsViewModel(new FakeLogReader(() => throw new IOException("locked")), TimeSpan.Zero);

        await viewModel.LoadAsync("All", string.Empty);

        StringAssert.Contains(viewModel.SummaryText, "locked");
    }

    [TestMethod]
    public async Task ApplyFilter_LevelChange_FiltersImmediately()
    {
        var viewModel = new LogsViewModel(new FakeLogReader(() => SampleEntries), TimeSpan.Zero);
        await viewModel.LoadAsync("All", string.Empty);

        viewModel.ApplyFilter("Warning", string.Empty);

        Assert.AreEqual(0, viewModel.Entries.Count);
    }

    private sealed class FakeLogReader : IAppLogReader
    {
        private readonly Func<IReadOnlyList<AppLogEntry>> read;
        private int readCount;

        public FakeLogReader(Func<IReadOnlyList<AppLogEntry>> read)
        {
            this.read = read;
        }

        public int ReadCount => readCount;

        public IReadOnlyList<AppLogEntry> GetEntries()
        {
            Interlocked.Increment(ref readCount);
            return read();
        }

        public void ClearDisplayedEntries()
        {
        }
    }
}
