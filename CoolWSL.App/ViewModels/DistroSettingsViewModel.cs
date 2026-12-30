using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
using System;
using CoolWSL.App.Helpers;
using CoolWSL.App.Models;
using CoolWSL.App.Services;
using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;
using CoolWSL.Core.Models.Configuration;
using CoolWSL.Diagnostics.Status;

namespace CoolWSL.App.ViewModels;

public sealed class DistroSettingsViewModel : INotifyPropertyChanged
{
    private readonly IWslDistroConfigService configService;
    private readonly IDashboardStatusService statusService;
    private readonly IWslGlobalConfigService globalConfigService;
    private readonly RefreshCoordinator loadCoordinator = new();

    private string? selectedDistroName;
    private WslDistroConfigDocument? currentDocument;
    
    private bool isLoading;
    private string rawText = string.Empty;
    private bool isModified;
    private string statusMessage = string.Empty;
    private string? backupPath;
    private WslConfigRestartImpact restartImpact = WslConfigRestartImpact.None;
    private string globalWslSummary = string.Empty;

    private WslDistroCapabilityContext? currentCapabilities;
    private bool isSyncing;
    private bool isWriting;

    private static readonly string[] StatePropertyNames =
    [
        nameof(HasReadFailed),
        nameof(CanSave),
        nameof(CanSaveAndTerminate),
        nameof(CanRestoreDefaults),
        nameof(CanVerify),
        nameof(CanReload),
        nameof(CanRevert),
        nameof(IsEditorReadOnly),
    ];

    public DistroSettingsViewModel(
        IWslDistroConfigService configService, 
        IDashboardStatusService statusService,
        IWslGlobalConfigService globalConfigService)
    {
        this.configService = configService;
        this.statusService = statusService;
        this.globalConfigService = globalConfigService;
        
        var rows = new List<DistroSettingsRowViewModel>();
        foreach (var key in WslDistroConfigSchema.Current)
        {
            rows.Add(new DistroSettingsRowViewModel(key, UpdateValueFromRow));
        }
        Rows = rows;
    }

    public IReadOnlyList<DistroSettingsRowViewModel> Rows { get; }

    public string RawText
    {
        get => rawText;
        set 
        { 
            // The TextBox writes its text back with \r line ends, which must not count as an edit.
            if (!HasSameText(rawText, value))
            {
                rawText = value;
                OnPropertyChanged();
                IsModified = currentDocument != null && !HasSameText(rawText, currentDocument.OriginalContent);
                if (!isSyncing)
                {
                    SyncFromRawText();
                }
            } 
        }
    }

    private static bool HasSameText(string first, string second)
        => string.Equals(NormalizeLineEnds(first), NormalizeLineEnds(second), StringComparison.Ordinal);

    private static string NormalizeLineEnds(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private void SyncFromRawText()
    {
        if (currentDocument == null || currentCapabilities == null) return;
        isSyncing = true;
        try
        {
            var doc = IniParser.Parse(RawText);
            var validation = configService.Validate(doc, currentCapabilities);
            currentDocument = currentDocument with { Document = doc, Validation = validation };
            foreach (var row in Rows) row.Refresh(doc, currentCapabilities);
            RefreshValidationCollections();
        }
        finally
        {
            isSyncing = false;
        }
    }

    private void UpdateValueFromRow(WslConfigKey schema, string? value)
    {
        if (currentDocument == null || isSyncing || IsEditorReadOnly) return;
        
        isSyncing = true;
        try
        {
            var doc = IniParser.Parse(RawText);

            if (value == null)
            {
                doc = doc.WithoutEntry(schema.Section, schema.Key);
            }
            else
            {
                var entry = new IniEntry { Key = schema.Key, RawKey = schema.Key, Value = value, OriginalValue = value, RawLine = null };
                doc = doc.WithEntry(schema.Section, entry);
            }

            RawText = doc.Serialize();

            if (currentCapabilities != null)
            {
                var validation = configService.Validate(doc, currentCapabilities);
                currentDocument = currentDocument with { Document = doc, Validation = validation };
                RefreshValidationCollections();
            }
        }
        finally
        {
            isSyncing = false;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>True while a load, save, restore or verification is running.</summary>
    public bool IsLoading
    {
        get => isLoading;
        set { if (isLoading != value) { isLoading = value; OnPropertyChanged(); RaiseStateChanged(); } }
    }

    public bool IsModified
    {
        get => isModified;
        set { if (isModified != value) { isModified = value; OnPropertyChanged(); RaiseStateChanged(); } }
    }

    /// <summary>True when the loaded state is a failed read: the file's content is unknown and must not be replaced.</summary>
    public bool HasReadFailed => currentDocument?.ReadFailed == true;

    private bool HasReadableDocument => currentDocument is { ReadFailed: false };

    public bool CanSave => !IsLoading && IsModified && HasReadableDocument;

    public bool CanSaveAndTerminate => !IsLoading && HasReadableDocument;

    public bool CanRestoreDefaults => !IsLoading && HasReadableDocument;

    public bool CanVerify => !IsLoading && currentDocument != null;

    public bool CanReload => selectedDistroName != null && !isWriting;

    public bool CanRevert => !IsLoading && IsModified;

    public bool IsEditorReadOnly => IsLoading || !HasReadableDocument;

    /// <summary>True when switching to <paramref name="distroName"/> would throw away unsaved edits of the current distro.</summary>
    public bool WouldDiscardEdits(string? distroName)
        => IsModified && !string.Equals(selectedDistroName, distroName, StringComparison.Ordinal);

    public string StatusMessage
    {
        get => statusMessage;
        set { if (statusMessage != value) { statusMessage = value; OnPropertyChanged(); } }
    }

    public string? BackupPath
    {
        get => backupPath;
        set { if (backupPath != value) { backupPath = value; OnPropertyChanged(); OnPropertyChanged(nameof(HasBackupPath)); } }
    }

    public bool HasBackupPath => !string.IsNullOrEmpty(BackupPath);

    public WslConfigRestartImpact RestartImpact
    {
        get => restartImpact;
        set { if (restartImpact != value) { restartImpact = value; OnPropertyChanged(); OnPropertyChanged(nameof(ShowRestartPanel)); } }
    }

    public bool ShowRestartPanel => RestartImpact != WslConfigRestartImpact.None;

    public IReadOnlyList<WslConfigValidationIssue> Errors => 
        currentDocument?.Validation.Issues.Where(i => i.Severity == WslConfigValidationSeverity.Error).ToArray() ?? Array.Empty<WslConfigValidationIssue>();

    public IReadOnlyList<WslConfigValidationIssue> Warnings => 
        currentDocument?.Validation.Issues.Where(i => i.Severity == WslConfigValidationSeverity.Warning).ToArray() ?? Array.Empty<WslConfigValidationIssue>();

    public IReadOnlyList<WslConfigValidationIssue> Information => 
        currentDocument?.Validation.Issues.Where(i => i.Severity == WslConfigValidationSeverity.Information).ToArray() ?? Array.Empty<WslConfigValidationIssue>();

    public string GlobalWslSummary
    {
        get => globalWslSummary;
        set { if (globalWslSummary != value) { globalWslSummary = value; OnPropertyChanged(); } }
    }

    public void OpenWslSettings()
    {
        try
        {
            WslSettingsLauncher.Open();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            StatusMessage = $"Could not open the official WSL Settings app: {ex.Message}";
        }
    }

    /// <summary>
    /// Selecting another distro drops the editor state of the previous one, and any load, save, restore
    /// or verification still running for it no longer applies its result. The same distro keeps its state.
    /// </summary>
    public void SetSelectedDistro(string? distroName)
    {
        if (string.Equals(selectedDistroName, distroName, StringComparison.Ordinal))
        {
            return;
        }

        selectedDistroName = distroName;
        loadCoordinator.Start();
        ClearState(distroName == null ? "No distro selected." : string.Empty);
    }

    /// <summary>Loads the selected distro's file unless its state is already loaded or loading, so unsaved edits stay.</summary>
    public Task EnsureLoadedAsync()
    {
        if (selectedDistroName == null || IsLoading || currentDocument != null)
        {
            return Task.CompletedTask;
        }

        return LoadAsync();
    }

    public async Task LoadAsync()
    {
        var lease = loadCoordinator.Start();
        var distroName = selectedDistroName;

        if (distroName == null)
        {
            ClearState("No distro selected.");
            return;
        }

        IsLoading = true;
        BackupPath = null;
        RestartImpact = WslConfigRestartImpact.None;
        StatusMessage = $"Loading /etc/wsl.conf for {distroName}...";

        try
        {
            var documentTask = configService.ReadAsync(distroName, lease.CancellationToken);
            var settingsContextTask = LoadSettingsContextAsync(distroName, lease.CancellationToken);

            await Task.WhenAll(documentTask, settingsContextTask);

            if (!loadCoordinator.IsLatest(lease.Version))
            {
                return;
            }

            var document = documentTask.Result;
            var settingsContext = settingsContextTask.Result;

            GlobalWslSummary = settingsContext.GlobalSummary;
            ApplyDocument(document, settingsContext.Capabilities);
            IsModified = false;
            StatusMessage = document.ReadFailed
                ? DescribeReadFailure(document)
                : document.Existed
                    ? $"Loaded at {document.LoadedAt:T}."
                    : "File not found - distro is using defaults.";
        }
        catch (OperationCanceledException) when (!loadCoordinator.IsLatest(lease.Version))
        {
        }
        catch (Exception ex)
        {
            if (!loadCoordinator.IsLatest(lease.Version))
            {
                return;
            }

            ClearState($"Load failed: {ex.Message}");
        }
        finally
        {
            if (loadCoordinator.IsLatest(lease.Version))
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>
    /// Saves the edited text. The result names the distro it was for and is successful only when that distro's
    /// file now holds the edited text; with no edits that is the case when the last save in this state succeeded.
    /// </summary>
    /// <param name="overwriteOutsideChanges">True once the user agreed to replace changes made outside the app since the load.</param>
    public async Task<DistroSettingsSaveResult> SaveAsync(bool overwriteOutsideChanges = false)
    {
        var distroName = selectedDistroName;
        if (distroName == null || IsLoading || !HasReadableDocument)
        {
            return new(distroName, false);
        }

        if (!IsModified)
        {
            return new(distroName, ShowRestartPanel);
        }

        var lease = loadCoordinator.Start();
        var written = false;
        isWriting = true;
        IsLoading = true;
        StatusMessage = "Saving...";

        try
        {
            var settingsContext = await LoadSettingsContextAsync(distroName, CancellationToken.None);
            if (!loadCoordinator.IsLatest(lease.Version))
            {
                return new(distroName, false);
            }

            GlobalWslSummary = settingsContext.GlobalSummary;
            currentCapabilities = settingsContext.Capabilities;

            var newDoc = IniParser.Parse(RawText);
            var validation = configService.Validate(newDoc, currentCapabilities);
            if (validation.HasErrors)
            {
                StatusMessage = "Cannot save: validation blocked by errors.";
                if (currentDocument is not null)
                {
                    currentDocument = currentDocument with { Validation = validation };
                }
                RefreshValidationCollections();
                return new(distroName, false);
            }

            var capabilities = currentCapabilities;
            var loadedContent = overwriteOutsideChanges ? null : currentDocument?.OriginalContent;
            var result = await configService.SaveAsync(distroName, newDoc, capabilities, loadedContent, CancellationToken.None);
            written = true;
            var savedDocument = await configService.ReadAsync(distroName, CancellationToken.None);
            if (!loadCoordinator.IsLatest(lease.Version))
            {
                return new(distroName, true);
            }

            ApplyDocument(savedDocument, capabilities);
            IsModified = false;
            BackupPath = result.BackupPath;
            RestartImpact = result.RestartSuggestion;

            StatusMessage = savedDocument.ReadFailed
                ? $"Saved at {result.SavedAt:T}, but reading the file back failed. {DescribeReadFailure(savedDocument)}"
                : result.BackupPath != null
                    ? $"Saved at {result.SavedAt:T}. Backup created."
                    : $"Saved at {result.SavedAt:T}. No backup needed.";

            RefreshValidationCollections();
            return new(distroName, true);
        }
        catch (Exception ex)
        {
            if (loadCoordinator.IsLatest(lease.Version))
            {
                StatusMessage = written
                    ? $"Saved, but reading the file back failed: {ex.Message}"
                    : $"Save failed: {ex.Message}";
            }

            return new(distroName, written, ex is WslDistroConfigChangedException);
        }
        finally
        {
            if (loadCoordinator.IsLatest(lease.Version))
            {
                isWriting = false;
                IsLoading = false;
            }
        }
    }

    private static string DescribeReadFailure(WslDistroConfigDocument document)
        => $"Could not read /etc/wsl.conf: {document.ReadError?.Summary} Save and Defaults stay off until Reload reads the file.";

    private async Task<(string GlobalSummary, WslDistroCapabilityContext Capabilities)> LoadSettingsContextAsync(string distroName, CancellationToken cancellationToken)
    {
        var globalConfigTask = globalConfigService.ReadAsync(cancellationToken);
        var snapshotTask = statusService.GetSnapshotAsync(cancellationToken);

        await Task.WhenAll(globalConfigTask, snapshotTask);

        var globalIni = IniParser.Parse(globalConfigTask.Result.Content);
        var memory = globalIni.Entry("wsl2", "memory")?.EffectiveValue ?? "50% of host";
        var networking = globalIni.Entry("wsl2", "networkingMode")?.EffectiveValue ?? "NAT";
        var gui = IniParser.ParseBoolean(globalIni.Entry("wsl2", "guiApplications")?.EffectiveValue) == false ? "off" : "on";
        var globalSummary = globalConfigTask.Result.Exists
            ? $"Global .wslconfig: memory {memory}, networking {networking}, GUI apps {gui}."
            : $"No global .wslconfig file. WSL is using defaults: memory {memory}, networking {networking}, GUI apps {gui}.";

        var snapshot = snapshotTask.Result;
        var distroStatus = snapshot.DistroInventory.Distros.FirstOrDefault(d => d.Name == distroName);
        var capabilities = new WslDistroCapabilityContext(
            Environment.OSVersion.Version.Build,
            snapshot.EnvironmentStatus.WslVersion,
            distroStatus?.WslVersion,
            distroStatus?.IsSystemManaged ?? false,
            Array.Empty<string>());

        return (globalSummary, capabilities);
    }

    private void ApplyDocument(WslDistroConfigDocument document, WslDistroCapabilityContext capabilities)
    {
        currentCapabilities = capabilities;

        var validation = configService.Validate(document.Document, capabilities);
        currentDocument = document with { Validation = validation };

        // Refreshing the editor from the document must never produce an edit, so the rows are refreshed inside the guard too.
        isSyncing = true;
        try
        {
            RawText = currentDocument.OriginalContent;

            foreach (var row in Rows)
            {
                row.Refresh(currentDocument.Document, capabilities);
            }
        }
        finally
        {
            isSyncing = false;
        }

        RefreshValidationCollections();
        RaiseStateChanged();
    }

    private void ClearState(string statusMessage)
    {
        currentDocument = null;
        currentCapabilities = null;

        isSyncing = true;
        try
        {
            RawText = string.Empty;

            var emptyDocument = IniParser.Parse(string.Empty);
            var capabilities = new WslDistroCapabilityContext(Environment.OSVersion.Version.Build, null, null, false, Array.Empty<string>());
            foreach (var row in Rows)
            {
                row.Refresh(emptyDocument, capabilities);
            }
        }
        finally
        {
            isSyncing = false;
        }

        IsModified = false;
        BackupPath = null;
        RestartImpact = WslConfigRestartImpact.None;
        isWriting = false;
        IsLoading = false;
        StatusMessage = statusMessage;
        RefreshValidationCollections();
        RaiseStateChanged();
    }

    public async Task VerifyAsync()
    {
        var distroName = selectedDistroName;
        if (distroName == null || currentDocument == null || !CanVerify) return;

        var lease = loadCoordinator.Start();
        IsLoading = true;
        StatusMessage = "Running verification probes...";
        try
        {
            var results = await configService.ProbeAsync(distroName, currentDocument.Document, lease.CancellationToken);
            if (!loadCoordinator.IsLatest(lease.Version))
            {
                return;
            }

            foreach (var row in Rows)
            {
                var result = results.FirstOrDefault(r => r.KeyId == row.KeyId);
                row.ApplyProbeResult(result);
            }
            StatusMessage = "Verification complete.";
        }
        catch (OperationCanceledException) when (!loadCoordinator.IsLatest(lease.Version))
        {
        }
        catch (Exception ex)
        {
            if (loadCoordinator.IsLatest(lease.Version))
            {
                StatusMessage = $"Verification failed: {ex.Message}";
            }
        }
        finally
        {
            if (loadCoordinator.IsLatest(lease.Version))
            {
                IsLoading = false;
            }
        }
    }

    public void Revert()
    {
        if (currentDocument != null && !IsLoading)
        {
            RawText = currentDocument.OriginalContent;
            StatusMessage = "Reverted to last loaded state.";
        }
    }

    public async Task RestoreDefaultsAsync()
    {
        var distroName = selectedDistroName;
        if (distroName == null || !CanRestoreDefaults)
        {
            return;
        }

        var lease = loadCoordinator.Start();
        isWriting = true;
        IsLoading = true;
        StatusMessage = "Restoring defaults...";

        try
        {
            var result = await configService.RestoreDefaultsAsync(distroName, CancellationToken.None);
            if (!loadCoordinator.IsLatest(lease.Version))
            {
                return;
            }

            if (!result.IsSuccess)
            {
                StatusMessage = $"Restore defaults failed: {result.ErrorMessage}";
                return;
            }

            var settingsContext = await LoadSettingsContextAsync(distroName, CancellationToken.None);
            var savedDocument = await configService.ReadAsync(distroName, CancellationToken.None);
            if (!loadCoordinator.IsLatest(lease.Version))
            {
                return;
            }

            GlobalWslSummary = settingsContext.GlobalSummary;
            ApplyDocument(savedDocument, settingsContext.Capabilities);
            IsModified = false;
            BackupPath = result.BackupPath;
            RestartImpact = result.DidExist ? WslConfigRestartImpact.TerminateDistro : WslConfigRestartImpact.None;

            StatusMessage = savedDocument.ReadFailed
                ? DescribeReadFailure(savedDocument)
                : result.DidExist
                    ? $"Restored defaults at {result.CompletedAt:T}. Backup created."
                    : $"Already at defaults — /etc/wsl.conf did not exist.";
        }
        catch (Exception ex)
        {
            if (loadCoordinator.IsLatest(lease.Version))
            {
                StatusMessage = $"Restore defaults failed: {ex.Message}";
            }
        }
        finally
        {
            if (loadCoordinator.IsLatest(lease.Version))
            {
                isWriting = false;
                IsLoading = false;
            }
        }
    }

    private void RaiseStateChanged()
    {
        foreach (var name in StatePropertyNames)
        {
            OnPropertyChanged(name);
        }

        var editingAllowed = !IsEditorReadOnly;
        foreach (var row in Rows)
        {
            row.SetEditingAllowed(editingAllowed);
        }
    }

    private void RefreshValidationCollections()
    {
        OnPropertyChanged(nameof(Errors));
        OnPropertyChanged(nameof(Warnings));
        OnPropertyChanged(nameof(Information));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
