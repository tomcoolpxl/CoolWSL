using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;
using CoolWSL.Core.Models.Configuration;

namespace CoolWSL.Configuration.Services;

public sealed class WslDistroConfigService : IWslDistroConfigService
{
    private readonly IWslDistroFileService fileService;
    private readonly IWslDistroService distroService;
    private readonly string backupRoot;

    public WslDistroConfigService(IWslDistroFileService fileService, IWslDistroService distroService)
        : this(fileService, distroService, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CoolWSL", "Backups", "WslDistroConfig"))
    {
    }

    public WslDistroConfigService(IWslDistroFileService fileService, IWslDistroService distroService, string backupRoot)
    {
        this.fileService = fileService;
        this.distroService = distroService;
        this.backupRoot = backupRoot;
    }

    public async Task<WslDistroConfigDocument> ReadAsync(string distroName, CancellationToken cancellationToken = default)
    {
        // Read as root: save and delete need root anyway, and a 0600 file is then readable too.
        var result = await fileService.ReadTextAsync(distroName, "/etc/wsl.conf", readAsRoot: true, cancellationToken);
        var document = IniParser.Parse(result.Content);
        return new WslDistroConfigDocument(
            distroName,
            document,
            result.Content,
            result.Status == DistroFileStatus.Present,
            DateTimeOffset.Now,
            WslConfigValidationResult.Empty,
            result.Status == DistroFileStatus.Failed ? result.Error : null);
    }

    public WslConfigValidationResult Validate(IniDocument document, WslDistroCapabilityContext capabilities)
    {
        return WslDistroConfigValidator.Validate(document, capabilities);
    }

    public async Task<WslDistroConfigSaveResult> SaveAsync(
        string distroName,
        IniDocument document,
        WslDistroCapabilityContext capabilities,
        string? loadedContent = null,
        CancellationToken cancellationToken = default)
    {
        var validation = Validate(document, capabilities);
        if (validation.HasErrors)
        {
            throw new InvalidOperationException("Cannot save configuration with blocking errors.");
        }

        var currentResult = await fileService.ReadTextAsync(distroName, "/etc/wsl.conf", readAsRoot: true, cancellationToken);
        if (currentResult.Status == DistroFileStatus.Failed)
        {
            throw new InvalidOperationException($"Cannot save /etc/wsl.conf because the current file could not be read: {currentResult.Error?.Summary}");
        }

        if (loadedContent is not null && !string.Equals(currentResult.Content, loadedContent, StringComparison.Ordinal))
        {
            throw new WslDistroConfigChangedException();
        }

        string? backupPath = null;

        // The backup is written before the file is replaced; if writing it throws, nothing is overwritten.
        if (currentResult.Status == DistroFileStatus.Present)
        {
            var distroBackupDir = Path.Combine(backupRoot, distroName);
            Directory.CreateDirectory(distroBackupDir);
            
            var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMddTHHmmssZ");
            backupPath = Path.Combine(distroBackupDir, $"wsl.conf.{timestamp}.bak");
            await File.WriteAllTextAsync(backupPath, currentResult.Content, cancellationToken);
        }

        var content = document.Serialize();
        var writeResult = await fileService.WriteTextAsync(distroName, "/etc/wsl.conf", content, writeAsRoot: true, cancellationToken);
        
        if (!writeResult.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to save /etc/wsl.conf: {writeResult.Error?.Summary}");
        }

        return new WslDistroConfigSaveResult(
            distroName,
            "/etc/wsl.conf",
            backupPath,
            DateTimeOffset.Now,
            validation,
            WslConfigRestartImpact.TerminateDistro);
    }

    public async Task<WslDistroConfigDeleteResult> RestoreDefaultsAsync(string distroName, CancellationToken cancellationToken = default)
    {
        var current = await fileService.ReadTextAsync(distroName, "/etc/wsl.conf", readAsRoot: true, cancellationToken);
        if (current.Status == DistroFileStatus.Failed)
        {
            return new WslDistroConfigDeleteResult(
                distroName,
                "/etc/wsl.conf",
                false,
                null,
                false,
                $"The current /etc/wsl.conf could not be read, so it was not removed: {current.Error?.Summary}",
                DateTimeOffset.Now);
        }

        string? backupPath = null;

        if (current.Status == DistroFileStatus.Present)
        {
            var distroBackupDir = Path.Combine(backupRoot, distroName);
            Directory.CreateDirectory(distroBackupDir);
            var timestamp = DateTimeOffset.UtcNow.ToString("yyyyMMddTHHmmssZ");
            backupPath = Path.Combine(distroBackupDir, $"wsl.conf.{timestamp}.before-defaults.bak");
            await File.WriteAllTextAsync(backupPath, current.Content, cancellationToken);
        }

        var deleteResult = await fileService.DeleteAsync(distroName, "/etc/wsl.conf", deleteAsRoot: true, cancellationToken);
        return new WslDistroConfigDeleteResult(
            distroName,
            "/etc/wsl.conf",
            deleteResult.DidExist,
            backupPath,
            deleteResult.IsSuccess,
            deleteResult.IsSuccess ? null : deleteResult.Error?.Summary,
            DateTimeOffset.Now);
    }

    public async Task<IReadOnlyList<WslConfigProbeResult>> ProbeAsync(string distroName, IniDocument document, CancellationToken cancellationToken = default)
    {
        var results = new List<WslConfigProbeResult>();
        
        foreach (var schemaKey in WslDistroConfigSchema.Current)
        {
            if (string.IsNullOrEmpty(schemaKey.VerifyCommand)) continue;
            
            var entry = document.Entry(schemaKey.Section, schemaKey.Key);
            if (entry == null) continue;

            var valueError = WslDistroConfigValidator.ValidateValue(schemaKey, entry)
                .FirstOrDefault(issue => issue.Severity == WslConfigValidationSeverity.Error);
            if (valueError is not null)
            {
                results.Add(new WslConfigProbeResult(
                    $"{schemaKey.Section}.{schemaKey.Key}-probe",
                    $"{schemaKey.Section}.{schemaKey.Key}",
                    WslConfigProbeStatus.Skipped,
                    $"Not checked because the value is invalid: {valueError.Message}",
                    string.Empty,
                    DateTimeOffset.Now));
                continue;
            }

            // The probe gets the entry's value as "$1", never spliced into the shell text.
            var command = schemaKey.VerifyCommand;
            var result = await distroService.RunInDistroAsync(distroName, command, new[] { entry.EffectiveValue }, TimeSpan.FromSeconds(10), cancellationToken);
            
            // Exit code 0 means on and 1 means off (see WslConfigKey.VerifyCommand). A probe that timed out or
            // could not run says nothing about the setting.
            bool? isOn = result.IsSuccess
                ? true
                : result.Status == CommandExecutionStatus.Failed && result.ExitCode == 1 ? false : null;
            var shouldBeOn = schemaKey.ValueType != WslConfigValueType.Boolean || IniParser.ParseBoolean(entry.EffectiveValue) == true;
            var status = isOn is null
                ? WslConfigProbeStatus.Unknown
                : isOn == shouldBeOn ? WslConfigProbeStatus.Effective : WslConfigProbeStatus.NotEffective;

            var evidence = string.IsNullOrWhiteSpace(result.StandardOutput) ? result.StandardError : result.StandardOutput;
            if (string.IsNullOrWhiteSpace(evidence)) evidence = "(no output)";
            if (evidence.Length > 500) evidence = evidence.Substring(0, 500);

            results.Add(new WslConfigProbeResult(
                $"{schemaKey.Section}.{schemaKey.Key}-probe",
                $"{schemaKey.Section}.{schemaKey.Key}",
                status,
                evidence,
                command,
                DateTimeOffset.Now));
        }
        
        return results;
    }
}
