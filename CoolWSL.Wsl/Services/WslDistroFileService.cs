using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;
using CoolWSL.Wsl.Commands;

namespace CoolWSL.Wsl.Services;

public sealed class WslDistroFileService : IWslDistroFileService
{
    // Each file command can start a stopped distro first, so it gets the same budget as starting one.
    private static readonly TimeSpan FileCommandTimeout = TimeSpan.FromSeconds(30);

    private static readonly WslCommandError NotUtf8Error = new(
        WslErrorKind.UnsupportedFeature,
        "The file contains text that is not valid UTF-8, so CoolWSL leaves it unchanged.",
        "Convert the file to UTF-8 inside the distro, then reload it.");

    private readonly IWslCommandService commandService;

    public WslDistroFileService(IWslCommandService commandService)
    {
        this.commandService = commandService;
    }

    public async Task<DistroFileReadResult> ReadTextAsync(
        string distroName,
        string linuxPath,
        bool readAsRoot = false,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-d", distroName };
        if (readAsRoot)
        {
            args.Add("-u");
            args.Add("root");
        }
        args.Add("--exec");
        args.Add("cat");
        args.Add("--");
        args.Add(linuxPath);

        var command = new WslCommand("wsl.exe", args.ToArray(), FileCommandTimeout);

        var result = await commandService.ExecuteAsync(command, cancellationToken);
        if (result.IsSuccess)
        {
            // The decoder replaces each invalid byte with U+FFFD, so writing this text back would damage the file.
            return result.StandardOutput.Contains('\uFFFD')
                ? new DistroFileReadResult(DistroFileStatus.Failed, string.Empty, NotUtf8Error)
                : new DistroFileReadResult(DistroFileStatus.Present, result.StandardOutput, null);
        }

        // A failed read only means "missing" when a separate check establishes that the file does not exist.
        // A read that timed out, was cancelled or could not start is a failure without asking again.
        if (result.Status != CommandExecutionStatus.Failed)
        {
            return new DistroFileReadResult(DistroFileStatus.Failed, string.Empty, result.Error);
        }

        var exists = await ExistsAsync(distroName, linuxPath, readAsRoot, cancellationToken);
        return exists.Status == DistroFileStatus.Missing
            ? new DistroFileReadResult(DistroFileStatus.Missing, string.Empty, null)
            : new DistroFileReadResult(DistroFileStatus.Failed, string.Empty, result.Error);
    }

    public async Task<DistroFileWriteResult> WriteTextAsync(
        string distroName,
        string linuxPath,
        string contents,
        bool writeAsRoot = true,
        CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid().ToString("N");
        var tmpPath = $"/tmp/coolwsl-{id}.tmp";

        // $1 is the target path and $2 the temporary file; both are passed as arguments, never as shell text.
        // An existing file is replaced by a copy made with cp -p, which keeps its mode and owner; a link keeps
        // pointing at its target. The temporary file is private, since the content may be too.
        const string script =
            "umask 077; cat > \"$2\" || { rm -f \"$2\"; exit 1; }; " +
            "if [ -e \"$1\" ] || [ -L \"$1\" ]; then " +
            "target=$(readlink -f \"$1\") && stage=\"$target.${2##*/}\" && cp -p \"$target\" \"$stage\" && " +
            "cat \"$2\" > \"$stage\" && mv -f \"$stage\" \"$target\"; " +
            "else install -m 0644 -o root -g root \"$2\" \"$1\"; fi; " +
            "status=$?; rm -f \"$2\" ${stage:+\"$stage\"}; exit $status";

        var command = WslCommandFactory.CreateRunInDistroCommand(
            distroName,
            script,
            new[] { linuxPath, tmpPath },
            FileCommandTimeout,
            writeAsRoot ? "root" : null,
            "Write a file inside a WSL distribution");

        var result = await commandService.ExecuteWithStdinAsync(command, contents, cancellationToken);
        
        return new DistroFileWriteResult(result.IsSuccess, result.Error);
    }

    public async Task<DistroFileExistsResult> ExistsAsync(
        string distroName,
        string linuxPath,
        bool checkAsRoot = true,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-d", distroName };
        if (checkAsRoot)
        {
            args.Add("-u");
            args.Add("root");
        }
        args.AddRange(new[] { "--exec", "test", "-e", linuxPath });

        var command = new WslCommand("wsl.exe", args.ToArray(), FileCommandTimeout);
        var result = await commandService.ExecuteAsync(command, cancellationToken);
        if (result.IsSuccess)
        {
            return new DistroFileExistsResult(DistroFileStatus.Present, null);
        }

        // test exits 1 when the path does not exist and 2 on its own errors; wsl.exe exits -1 when WSL itself fails,
        // so only a completed run with exit code 1 establishes that the file is missing.
        if (result.Status == CommandExecutionStatus.Failed && result.ExitCode == 1)
        {
            return new DistroFileExistsResult(DistroFileStatus.Missing, null);
        }

        return new DistroFileExistsResult(DistroFileStatus.Failed, result.Error);
    }

    public async Task<DistroFileDeleteResult> DeleteAsync(
        string distroName,
        string linuxPath,
        bool deleteAsRoot = true,
        CancellationToken cancellationToken = default)
    {
        var exists = await ExistsAsync(distroName, linuxPath, deleteAsRoot, cancellationToken);
        if (exists.Status == DistroFileStatus.Missing)
        {
            return new DistroFileDeleteResult(true, false, null);
        }

        if (exists.Status == DistroFileStatus.Failed)
        {
            return new DistroFileDeleteResult(false, false, exists.Error);
        }

        var args = new List<string> { "-d", distroName };
        if (deleteAsRoot)
        {
            args.Add("-u");
            args.Add("root");
        }
        args.Add("--exec");
        args.Add("rm");
        args.Add("-f");
        args.Add("--");
        args.Add(linuxPath);

        var command = new WslCommand("wsl.exe", args.ToArray(), FileCommandTimeout);
        var result = await commandService.ExecuteAsync(command, cancellationToken);
        return new DistroFileDeleteResult(result.IsSuccess, true, result.IsSuccess ? null : result.Error);
    }
}
