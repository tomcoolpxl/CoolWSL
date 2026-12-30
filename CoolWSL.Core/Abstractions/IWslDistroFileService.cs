using CoolWSL.Core.Models;

namespace CoolWSL.Core.Abstractions;

/// <summary>
/// Whether a file in a distro was found. <see cref="Missing"/> is only reported when the check positively
/// established that the file does not exist; any other failure (permission, timeout, distro not starting) is <see cref="Failed"/>.
/// </summary>
public enum DistroFileStatus
{
    Present,
    Missing,
    Failed,
}

/// <summary>
/// <see cref="Content"/> is the file's text when <see cref="Status"/> is <see cref="DistroFileStatus.Present"/>, otherwise empty.
/// <see cref="Error"/> is set when <see cref="Status"/> is <see cref="DistroFileStatus.Failed"/>.
/// </summary>
public sealed record DistroFileReadResult(DistroFileStatus Status, string Content, WslCommandError? Error);
public sealed record DistroFileExistsResult(DistroFileStatus Status, WslCommandError? Error);
public sealed record DistroFileWriteResult(bool IsSuccess, WslCommandError? Error);
public sealed record DistroFileDeleteResult(bool IsSuccess, bool DidExist, WslCommandError? Error);

public interface IWslDistroFileService
{
    Task<DistroFileReadResult> ReadTextAsync(
        string distroName,
        string linuxPath,
        bool readAsRoot = false,
        CancellationToken cancellationToken = default);

    Task<DistroFileWriteResult> WriteTextAsync(
        string distroName,
        string linuxPath,
        string contents,
        bool writeAsRoot = true,
        CancellationToken cancellationToken = default);

    Task<DistroFileExistsResult> ExistsAsync(
        string distroName,
        string linuxPath,
        bool checkAsRoot = true,
        CancellationToken cancellationToken = default);

    Task<DistroFileDeleteResult> DeleteAsync(
        string distroName,
        string linuxPath,
        bool deleteAsRoot = true,
        CancellationToken cancellationToken = default);
}
