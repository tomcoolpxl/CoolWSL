using CoolWSL.Core.Abstractions;

namespace CoolWSL.Diagnostics.Status;

public sealed class DashboardStatusService : IDashboardStatusService
{
    private readonly IWslDistroService distroService;

    public DashboardStatusService(IWslDistroService distroService)
    {
        this.distroService = distroService;
    }

    public async Task<DashboardStatusSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        // Both parts of the snapshot come from the same inventory, which is loaded once.
        var inventoryTask = distroService.GetDistroInventoryAsync(cancellationToken);
        var environmentTask = distroService.GetEnvironmentStatusAsync(inventoryTask, cancellationToken);

        await Task.WhenAll(environmentTask, inventoryTask).ConfigureAwait(false);

        return new(environmentTask.Result, inventoryTask.Result);
    }
}