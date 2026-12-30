using CoolWSL.Core.Models;

namespace CoolWSL.Core.Abstractions;

public interface IWslDistroService
{
    Task<WslDistroInventory> GetDistroInventoryAsync(CancellationToken cancellationToken = default);

    /// <param name="inventoryTask">An inventory that is already loading, so that it is not loaded twice; null loads one.</param>
    Task<WslEnvironmentStatus> GetEnvironmentStatusAsync(Task<WslDistroInventory>? inventoryTask = null, CancellationToken cancellationToken = default);

    Task<CommandResult> OpenDefaultDistroAsync(CancellationToken cancellationToken = default);

    Task<CommandResult> OpenDistroAsync(string distroName, CancellationToken cancellationToken = default);

    Task<CommandResult> StartDistroAsync(string distroName, CancellationToken cancellationToken = default);

    Task<CommandResult> TerminateDistroAsync(string distroName, CancellationToken cancellationToken = default);

    Task<CommandResult> SetDefaultDistroAsync(string distroName, CancellationToken cancellationToken = default);

    Task<CommandResult> ShutdownAsync(CancellationToken cancellationToken = default);

    Task<CommandResult> RunInDistroAsync(string distroName, string commandText, TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs <paramref name="script"/> with /bin/sh inside the distro, passing <paramref name="arguments"/> as "$1", "$2", ...
    /// so that values never become shell text.
    /// </summary>
    Task<CommandResult> RunInDistroAsync(string distroName, string script, IReadOnlyList<string> arguments, TimeSpan? timeout = null, CancellationToken cancellationToken = default);
}