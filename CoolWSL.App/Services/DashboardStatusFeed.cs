using CoolWSL.Diagnostics.Status;

namespace CoolWSL.App.Services;

/// <summary>
/// The one shared source of the latest WSL status and distro inventory. It wraps the status service, so every
/// refresh the app already makes publishes its result, and views follow <see cref="Changed"/> instead of calling
/// wsl.exe themselves. A request that finishes after a newer one has published is not published.
/// </summary>
public sealed class DashboardStatusFeed : IDashboardStatusService
{
    private readonly IDashboardStatusService inner;
    private readonly object gate = new();
    private long lastRequest;
    private long lastPublishedRequest;

    public DashboardStatusFeed(IDashboardStatusService inner)
    {
        this.inner = inner;
    }

    /// <summary>Raised on the context of the caller whose request produced the new state.</summary>
    public event EventHandler? Changed;

    /// <summary>The latest snapshot, or null when none has been loaded or the latest request failed.</summary>
    public DashboardStatusSnapshot? Latest { get; private set; }

    /// <summary>The error of the latest request when it failed.</summary>
    public string? LatestFailure { get; private set; }

    public async Task<DashboardStatusSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var request = Interlocked.Increment(ref lastRequest);
        DashboardStatusSnapshot snapshot;

        try
        {
            snapshot = await inner.GetSnapshotAsync(cancellationToken);

            // A cancelled WSL command returns a cancelled result instead of throwing, which reads as "no distros".
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Publish(request, null, ex.Message);
            throw;
        }

        Publish(request, snapshot, null);
        return snapshot;
    }

    private void Publish(long request, DashboardStatusSnapshot? snapshot, string? failure)
    {
        lock (gate)
        {
            if (request < lastPublishedRequest)
            {
                return;
            }

            lastPublishedRequest = request;
            Latest = snapshot;
            LatestFailure = failure;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
