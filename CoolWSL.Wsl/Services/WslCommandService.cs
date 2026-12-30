using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Logging;
using CoolWSL.Core.Models;
using CoolWSL.Wsl.Errors;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace CoolWSL.Wsl.Services;

public sealed class WslCommandService : IWslCommandService
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);
    private static readonly Encoding StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly WslErrorMapper errorMapper;
    private readonly IAppLogger logger;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan defaultTimeout;

    public WslCommandService(WslErrorMapper errorMapper, IAppLogger logger, TimeProvider timeProvider)
        : this(errorMapper, logger, timeProvider, DefaultTimeout)
    {
    }

    internal WslCommandService(WslErrorMapper errorMapper, IAppLogger logger, TimeProvider timeProvider, TimeSpan defaultTimeout)
    {
        this.errorMapper = errorMapper;
        this.logger = logger;
        this.timeProvider = timeProvider;
        this.defaultTimeout = defaultTimeout;
    }

    public async Task<CommandResult> ExecuteAsync(WslCommand command, CancellationToken cancellationToken = default)
    {
        return await ExecuteInternalAsync(command, null, cancellationToken);
    }

    public async Task<CommandResult> ExecuteWithStdinAsync(WslCommand command, string stdin, CancellationToken cancellationToken = default)
    {
        return await ExecuteInternalAsync(command, stdin, cancellationToken);
    }

    private async Task<CommandResult> ExecuteInternalAsync(WslCommand command, string? stdin, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var startedAt = timeProvider.GetUtcNow();
        var startInfo = CreateStartInfo(command, redirectStandardInput: stdin is not null);

        using var process = new Process { StartInfo = startInfo };

        try
        {
            if (!process.Start())
            {
                var endAt = timeProvider.GetUtcNow();
                return CreateLaunchFailure(command, startedAt, endAt, new InvalidOperationException("The process did not start."));
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            var endAt = timeProvider.GetUtcNow();
            return CreateLaunchFailure(command, startedAt, endAt, exception);
        }

        var outputTask = ReadAllBytesAsync(process.StandardOutput.BaseStream);
        var errorTask = ReadAllBytesAsync(process.StandardError.BaseStream);

        var timeout = command.Timeout ?? defaultTimeout;
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        try
        {
            if (stdin is not null)
            {
                await process.StandardInput.WriteAsync(stdin.AsMemory(), linkedCts.Token).ConfigureAwait(false);
                process.StandardInput.Close();
            }

            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return await CompleteInterruptedExecutionAsync(
                process,
                command,
                startedAt,
                CommandExecutionStatus.TimedOut,
                null,
                outputTask,
                errorTask).ConfigureAwait(false);
        }
        catch (IOException) when (stdin is not null)
        {
            // The process exited or closed its stdin before reading all of it.
            return await CompleteInterruptedExecutionAsync(
                process,
                command,
                startedAt,
                CommandExecutionStatus.Failed,
                null,
                outputTask,
                errorTask).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return await CompleteInterruptedExecutionAsync(
                process,
                command,
                startedAt,
                CommandExecutionStatus.Cancelled,
                errorMapper.CreateCancellationError(),
                outputTask,
                errorTask).ConfigureAwait(false);
        }

        await Task.WhenAll(outputTask, errorTask).ConfigureAwait(false);

        var completedAt = timeProvider.GetUtcNow();
        var standardOutput = CommandOutputDecoder.Decode(await outputTask.ConfigureAwait(false));
        var standardError = CommandOutputDecoder.Decode(await errorTask.ConfigureAwait(false));

        CommandResult result = process.ExitCode == 0
            ? CommandResult.Succeeded(command, startedAt, completedAt, standardOutput, standardError, process.ExitCode)
            : CommandResult.Failed(
                command,
                startedAt,
                completedAt,
                standardOutput,
                standardError,
                process.ExitCode,
                errorMapper.MapFailure(command, standardOutput, standardError, process.ExitCode));

        logger.LogInfo("WSL.Command", CommandLogFormatter.Format(result));
        return result;
    }

    internal static ProcessStartInfo CreateStartInfo(WslCommand command, bool redirectStandardInput)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = command.FileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        if (redirectStandardInput)
        {
            startInfo.RedirectStandardInput = true;
            startInfo.StandardInputEncoding = StandardInputEncoding;
        }

        // wsl.exe writes UTF-8 instead of UTF-16LE only when WSL_UTF8 is exactly "1"; output is decoded by detection either way.
        if (string.Equals(Path.GetFileName(command.FileName), "wsl.exe", StringComparison.OrdinalIgnoreCase))
        {
            startInfo.Environment["WSL_UTF8"] = "1";
        }

        foreach (var argument in command.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    private static async Task<byte[]> ReadAllBytesAsync(Stream stream)
    {
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer).ConfigureAwait(false);
        return buffer.ToArray();
    }

    private async Task<CommandResult> CompleteInterruptedExecutionAsync(
        Process process,
        WslCommand command,
        DateTimeOffset startedAt,
        CommandExecutionStatus status,
        WslCommandError? error,
        Task<byte[]> outputTask,
        Task<byte[]> errorTask)
    {
        TryKill(process);

        try
        {
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
        }

        await Task.WhenAll(outputTask, errorTask).ConfigureAwait(false);

        var completedAt = timeProvider.GetUtcNow();
        var standardOutput = CommandOutputDecoder.Decode(await outputTask.ConfigureAwait(false));
        var standardError = CommandOutputDecoder.Decode(await errorTask.ConfigureAwait(false));
        var exitCode = process.HasExited ? (int?)process.ExitCode : null;

        var result = status switch
        {
            CommandExecutionStatus.TimedOut => CommandResult.TimedOut(command, startedAt, completedAt, standardOutput, standardError, exitCode, error ?? errorMapper.MapTimeout(command, standardOutput, standardError, command.Timeout ?? defaultTimeout)),
            CommandExecutionStatus.Cancelled => CommandResult.Cancelled(command, startedAt, completedAt, standardOutput, standardError, exitCode, error!),
            CommandExecutionStatus.Failed => CommandResult.Failed(command, startedAt, completedAt, standardOutput, standardError, exitCode, error ?? errorMapper.MapFailure(command, standardOutput, standardError, exitCode)),
            _ => throw new InvalidOperationException($"Unsupported interrupted status {status}.")
        };

        logger.LogInfo("WSL.Command", CommandLogFormatter.Format(result));
        return result;
    }

    private CommandResult CreateLaunchFailure(WslCommand command, DateTimeOffset startedAt, DateTimeOffset endedAt, Exception exception)
    {
        var result = CommandResult.LaunchFailed(command, startedAt, endedAt, errorMapper.MapFailure(command, string.Empty, string.Empty, null, exception));
        logger.LogInfo("WSL.Command", CommandLogFormatter.Format(result));
        return result;
    }

    private static void TryKill(Process process)
    {
        if (process.HasExited)
        {
            return;
        }

        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
        catch (NotSupportedException)
        {
        }
    }
}