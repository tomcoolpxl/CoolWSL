using CoolWSL.App.Services;
using CoolWSL.App.ViewModels;
using CoolWSL.Core.Models;
using CoolWSL.Diagnostics.Status;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CoolWSL.Tests.App.Shell;

[TestClass]
public sealed class DashboardStatusFeedTests
{
    [TestMethod]
    public async Task GetSnapshotAsync_PublishesLatestSnapshot()
    {
        var feed = new DashboardStatusFeed(new QueueStatusService(_ => Task.FromResult(CreateSnapshot("Ubuntu"))));
        var changes = 0;
        feed.Changed += (_, _) => changes++;

        var snapshot = await feed.GetSnapshotAsync();

        Assert.AreSame(snapshot, feed.Latest);
        Assert.IsNull(feed.LatestFailure);
        Assert.AreEqual(1, changes);
    }

    [TestMethod]
    public async Task GetSnapshotAsync_OlderRequestFinishingLater_DoesNotReplaceNewerSnapshot()
    {
        var releaseFirst = new TaskCompletionSource<DashboardStatusSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        var feed = new DashboardStatusFeed(new QueueStatusService(
            _ => releaseFirst.Task,
            _ => Task.FromResult(CreateSnapshot("Debian"))));

        var first = feed.GetSnapshotAsync();
        await feed.GetSnapshotAsync();
        releaseFirst.SetResult(CreateSnapshot("Ubuntu"));
        await first;

        Assert.AreEqual("Debian", feed.Latest!.DistroInventory.Distros.Single().Name);
    }

    [TestMethod]
    public async Task GetSnapshotAsync_Failure_PublishesFailureAndRethrows()
    {
        var feed = new DashboardStatusFeed(new QueueStatusService(
            _ => Task.FromResult(CreateSnapshot("Ubuntu")),
            _ => Task.FromException<DashboardStatusSnapshot>(new InvalidOperationException("wsl.exe failed"))));
        await feed.GetSnapshotAsync();

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => feed.GetSnapshotAsync());

        Assert.IsNull(feed.Latest);
        Assert.AreEqual("wsl.exe failed", feed.LatestFailure);
    }

    [TestMethod]
    public async Task GetSnapshotAsync_Cancelled_DoesNotPublish()
    {
        using var cancellation = new CancellationTokenSource();
        var feed = new DashboardStatusFeed(new QueueStatusService(
            _ => Task.FromResult(CreateSnapshot("Ubuntu")),
            token => Task.FromCanceled<DashboardStatusSnapshot>(token)));
        await feed.GetSnapshotAsync();
        cancellation.Cancel();

        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => feed.GetSnapshotAsync(cancellation.Token));

        Assert.AreEqual("Ubuntu", feed.Latest!.DistroInventory.Distros.Single().Name);
    }

    [TestMethod]
    public async Task GetSnapshotAsync_CancelledButReturnedNormally_DoesNotPublish()
    {
        using var cancellation = new CancellationTokenSource();
        var feed = new DashboardStatusFeed(new QueueStatusService(
            _ => Task.FromResult(CreateSnapshot("Ubuntu")),
            _ => Task.FromResult(CreateSnapshot(WslAvailability.Unavailable))));
        await feed.GetSnapshotAsync();
        cancellation.Cancel();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => feed.GetSnapshotAsync(cancellation.Token));

        Assert.AreEqual("Ubuntu", feed.Latest!.DistroInventory.Distros.Single().Name);
    }

    [TestMethod]
    public async Task StatusBar_FollowsPublishedSnapshots()
    {
        var feed = new DashboardStatusFeed(new QueueStatusService(
            _ => Task.FromResult(CreateSnapshot("Ubuntu")),
            _ => Task.FromResult(CreateSnapshot("Ubuntu", "Debian")),
            _ => Task.FromException<DashboardStatusSnapshot>(new InvalidOperationException("boom"))));
        var statusBar = new StatusBarViewModel(feed);

        await feed.GetSnapshotAsync();
        Assert.AreEqual("1 distro • 1 running", statusBar.DistroSummary);

        await feed.GetSnapshotAsync();
        Assert.AreEqual("2 distros • 2 running", statusBar.DistroSummary);

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => feed.GetSnapshotAsync());
        Assert.AreEqual("Inventory unavailable", statusBar.DistroSummary);
    }

    [TestMethod]
    public void DistroPlaceholderText_DistinguishesUnavailableFromEmpty()
    {
        Assert.AreEqual("WSL unavailable", ShellViewModel.GetDistroPlaceholderText(null));
        Assert.AreEqual("No distros installed", ShellViewModel.GetDistroPlaceholderText(CreateSnapshot()));
        Assert.IsNull(ShellViewModel.GetDistroPlaceholderText(CreateSnapshot("Ubuntu")));
        Assert.AreEqual("WSL is not installed", ShellViewModel.GetDistroPlaceholderText(CreateSnapshot(WslAvailability.NotInstalled)));
        Assert.AreEqual("WSL unavailable", ShellViewModel.GetDistroPlaceholderText(CreateSnapshot(WslAvailability.Unavailable)));
    }

    private static DashboardStatusSnapshot CreateSnapshot(params string[] distroNames)
        => CreateSnapshot(WslAvailability.Available, distroNames);

    private static DashboardStatusSnapshot CreateSnapshot(WslAvailability availability, params string[] distroNames)
        => new(
            new WslEnvironmentStatus(availability, "status", distroNames.FirstOrDefault(), 2, null, "2.5.9", null),
            new WslDistroInventory(
                availability,
                distroNames.Select((name, index) => new WslDistro(name, WslDistroState.Running, "Running", 2, index == 0)).ToArray(),
                "inventory"));

    private sealed class QueueStatusService : IDashboardStatusService
    {
        private readonly Queue<Func<CancellationToken, Task<DashboardStatusSnapshot>>> responses;

        public QueueStatusService(params Func<CancellationToken, Task<DashboardStatusSnapshot>>[] responses)
        {
            this.responses = new Queue<Func<CancellationToken, Task<DashboardStatusSnapshot>>>(responses);
        }

        public Task<DashboardStatusSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
            => responses.Dequeue().Invoke(cancellationToken);
    }
}
