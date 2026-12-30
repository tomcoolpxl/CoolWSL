using CoolWSL.Core.Models;
using CoolWSL.Core.Models.Configuration;

namespace CoolWSL.Core.Abstractions;

public interface IWslDistroConfigService
{
    Task<WslDistroConfigDocument> ReadAsync(
        string distroName,
        CancellationToken cancellationToken = default);

    WslConfigValidationResult Validate(
        IniDocument document,
        WslDistroCapabilityContext capabilities);

    /// <param name="loadedContent">
    /// The file's text when it was loaded. When the file holds other text now, nothing is written and
    /// <see cref="WslDistroConfigChangedException"/> is thrown. Null overwrites the file without comparing.
    /// </param>
    Task<WslDistroConfigSaveResult> SaveAsync(
        string distroName,
        IniDocument document,
        WslDistroCapabilityContext capabilities,
        string? loadedContent = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WslConfigProbeResult>> ProbeAsync(
        string distroName,
        IniDocument document,
        CancellationToken cancellationToken = default);

    Task<WslDistroConfigDeleteResult> RestoreDefaultsAsync(
        string distroName,
        CancellationToken cancellationToken = default);
}

public sealed class WslDistroConfigChangedException()
    : InvalidOperationException("/etc/wsl.conf changed outside CoolWSL since it was loaded.");

public sealed record WslDistroConfigDeleteResult(
    string DistroName,
    string FilePath,
    bool DidExist,
    string? BackupPath,
    bool IsSuccess,
    string? ErrorMessage,
    DateTimeOffset CompletedAt);
