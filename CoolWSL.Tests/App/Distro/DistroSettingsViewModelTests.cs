using CoolWSL.App.ViewModels;
using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;
using CoolWSL.Core.Models.Configuration;
using CoolWSL.Diagnostics.Status;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;

namespace CoolWSL.Tests.App.Distro;

[TestClass]
public sealed class DistroSettingsViewModelTests
{
    [TestMethod]
    public async Task LoadAsync_IgnoresSupersededResults()
    {
        var firstStarted = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var configService = new SequenceDistroConfigService(
            async (distroName, cancellationToken) =>
            {
                firstStarted.SetResult(null);
                await releaseFirst.Task.WaitAsync(cancellationToken);
                return CreateDocument(distroName, "[boot]\nsystemd=true\n");
            },
            (distroName, _) => Task.FromResult(CreateDocument(distroName, "[user]\ndefault=debian\n")));
        var viewModel = new DistroSettingsViewModel(
            configService,
            new StubDashboardStatusService(CreateSnapshot("Ubuntu", "Debian")),
            new StubGlobalConfigService("[wsl2]\nmemory=4GB\n"));

        viewModel.SetSelectedDistro("Ubuntu");
        var firstLoadTask = viewModel.LoadAsync();
        await firstStarted.Task;

        viewModel.SetSelectedDistro("Debian");
        await viewModel.LoadAsync();

        releaseFirst.SetResult(null);
        await firstLoadTask;

        Assert.AreEqual("[user]\ndefault=debian\n", viewModel.RawText);
        Assert.AreEqual("Global .wslconfig: memory 4GB, networking NAT, GUI apps on.", viewModel.GlobalWslSummary);
        Assert.IsTrue(viewModel.StatusMessage.StartsWith("Loaded at ", StringComparison.Ordinal));
        Assert.IsFalse(viewModel.IsLoading);
        Assert.AreEqual(1, configService.CancelledReadCount);
        Assert.AreEqual("debian", viewModel.Rows.Single(row => row.KeyId == "user.default").Value);
    }

    [TestMethod]
    public async Task LoadAsync_ReadFailed_ShowsFailureAndBlocksWrites()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateFailedDocument(distroName, "Permission denied")));
        var viewModel = CreateViewModel(configService);

        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        StringAssert.Contains(viewModel.StatusMessage, "Permission denied");
        Assert.IsFalse(viewModel.StatusMessage.Contains("File not found", StringComparison.Ordinal));
        Assert.IsFalse(viewModel.StatusMessage.Contains("using defaults", StringComparison.Ordinal));
        Assert.IsTrue(viewModel.HasReadFailed);
        Assert.IsFalse(viewModel.CanRestoreDefaults);
        Assert.IsFalse(viewModel.CanSaveAndTerminate);
        Assert.IsTrue(viewModel.CanReload);

        viewModel.RawText = "[boot]\nsystemd=true\n";

        Assert.IsFalse(viewModel.CanSave);
        var result = await viewModel.SaveAsync();
        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(0, configService.SaveCount);
    }

    [TestMethod]
    public async Task LoadAsync_MissingFile_ShowsDefaultsMessage()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateMissingDocument(distroName)));
        var viewModel = CreateViewModel(configService);

        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        Assert.AreEqual("File not found - distro is using defaults.", viewModel.StatusMessage);
        Assert.IsFalse(viewModel.HasReadFailed);
        Assert.IsTrue(viewModel.CanRestoreDefaults);
    }

    [TestMethod]
    public async Task SetSelectedDistro_OtherDistro_ClearsPreviousDistroState()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, "[boot]\nsystemd=true\n")));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();
        viewModel.RawText = "[boot]\nsystemd=false\n";
        Assert.IsTrue(viewModel.IsModified);

        viewModel.SetSelectedDistro("Debian");

        Assert.AreEqual(string.Empty, viewModel.RawText);
        Assert.IsFalse(viewModel.IsModified);
        Assert.IsFalse(viewModel.CanSave);
        Assert.IsFalse(viewModel.ShowRestartPanel);
        Assert.IsNull(viewModel.BackupPath);
        Assert.IsFalse(viewModel.Rows.Single(row => row.KeyId == "boot.systemd").BooleanValue);
        var result = await viewModel.SaveAsync();
        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(0, configService.SaveCount);
    }

    [TestMethod]
    public async Task SetSelectedDistro_SameDistro_KeepsEdits()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, "[boot]\nsystemd=true\n")));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();
        viewModel.RawText = "[boot]\nsystemd=false\n";

        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.EnsureLoadedAsync();

        Assert.AreEqual("[boot]\nsystemd=false\n", viewModel.RawText);
        Assert.IsTrue(viewModel.IsModified);
        Assert.AreEqual(1, configService.ReadCount);
    }

    [TestMethod]
    public async Task EnsureLoadedAsync_LoadsWhenNoStateForSelectedDistro()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, $"[user]\ndefault={distroName.ToLowerInvariant()}\n")));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.EnsureLoadedAsync();
        viewModel.SetSelectedDistro("Debian");
        await viewModel.EnsureLoadedAsync();

        Assert.AreEqual("[user]\ndefault=debian\n", viewModel.RawText);
        Assert.AreEqual(2, configService.ReadCount);
    }

    [TestMethod]
    public async Task WouldDiscardEdits_OnlyForUnsavedEditsOfAnotherDistro()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, "[boot]\nsystemd=true\n")));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        Assert.IsFalse(viewModel.WouldDiscardEdits("Debian"));

        viewModel.RawText = "[boot]\nsystemd=false\n";

        Assert.IsTrue(viewModel.WouldDiscardEdits("Debian"));
        Assert.IsFalse(viewModel.WouldDiscardEdits("Ubuntu"));
    }

    [TestMethod]
    public async Task LoadAsync_FinishingAfterSelectionChange_IsNotApplied()
    {
        var release = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var configService = new SequenceDistroConfigService(async (distroName, _) =>
        {
            await release.Task;
            return CreateDocument(distroName, "[boot]\nsystemd=true\n");
        });
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        var loadTask = viewModel.LoadAsync();

        viewModel.SetSelectedDistro("Debian");
        release.SetResult(null);
        await loadTask;

        Assert.AreEqual(string.Empty, viewModel.RawText);
        Assert.IsFalse(viewModel.CanSave);
        Assert.IsFalse(viewModel.IsLoading);
        Assert.IsFalse(viewModel.Rows.Single(row => row.KeyId == "boot.systemd").BooleanValue);
    }

    [TestMethod]
    public async Task SaveAsync_FinishingAfterSelectionChange_IsNotAppliedToNewSelection()
    {
        var releaseSave = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, "[boot]\nsystemd=true\n")))
        {
            SaveHandler = async (distroName, _) =>
            {
                await releaseSave.Task;
                return CreateSaveResult(distroName, "C:/backup/wsl.conf.bak");
            },
        };
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();
        viewModel.RawText = "[boot]\nsystemd=false\n";

        var saveTask = viewModel.SaveAsync();
        Assert.IsFalse(viewModel.CanSave);
        Assert.IsFalse(viewModel.CanRestoreDefaults);
        Assert.IsFalse(viewModel.CanVerify);
        Assert.IsTrue(viewModel.IsEditorReadOnly);

        viewModel.SetSelectedDistro("Debian");
        releaseSave.SetResult(null);
        var result = await saveTask;

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("Ubuntu", result.DistroName);
        Assert.AreEqual(string.Empty, viewModel.RawText);
        Assert.IsNull(viewModel.BackupPath);
        Assert.IsFalse(viewModel.ShowRestartPanel);
        Assert.IsFalse(viewModel.IsModified);
    }

    [TestMethod]
    public async Task SaveAsync_WhenServiceThrows_ReportsFailureAndKeepsEdits()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, "[boot]\nsystemd=true\n")))
        {
            SaveHandler = (_, _) => throw new InvalidOperationException("write failed"),
        };
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();
        viewModel.RawText = "[boot]\nsystemd=false\n";

        var result = await viewModel.SaveAsync();

        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(viewModel.IsModified);
        Assert.AreEqual("[boot]\nsystemd=false\n", viewModel.RawText);
        StringAssert.Contains(viewModel.StatusMessage, "write failed");
    }

    [TestMethod]
    public async Task SaveAsync_FileChangedOutside_ReportsItAndOverwritesOnlyWhenTold()
    {
        const string loaded = "[boot]\nsystemd=true\n";
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, loaded)))
        {
            SaveHandler = (_, _) => throw new WslDistroConfigChangedException(),
        };
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();
        viewModel.RawText = "[boot]\nsystemd=false\n";

        var result = await viewModel.SaveAsync();

        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.ChangedOutside);
        Assert.IsTrue(viewModel.IsModified);

        await viewModel.SaveAsync(overwriteOutsideChanges: true);

        CollectionAssert.AreEqual(new[] { loaded, null }, configService.LoadedContents);
    }

    [TestMethod]
    public async Task Revert_TextBoxWriteBack_LeavesTheFileUnmodified()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, "[boot]\nsystemd=true\n")));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        // The TextBox writes its text back with \r line ends whenever the bound text changes.
        viewModel.RawText = "[boot]\rsystemd=true\r";
        Assert.IsFalse(viewModel.IsModified);
        viewModel.RawText = "[boot]\rsystemd=true\rx";
        Assert.IsTrue(viewModel.IsModified);

        viewModel.Revert();
        viewModel.RawText = viewModel.RawText.Replace('\n', '\r');

        Assert.IsFalse(viewModel.IsModified);
        Assert.IsFalse(viewModel.CanSave);
    }

    [TestMethod]
    public async Task SaveAsync_Success_ReturnsSavedDistroAndAllowsSaveAndTerminateWithoutFurtherEdits()
    {
        var content = "[boot]\nsystemd=true\n";
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, content)))
        {
            SaveHandler = (distroName, document) =>
            {
                content = document.Serialize();
                return Task.FromResult(CreateSaveResult(distroName, null));
            },
        };
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        var nothingSaved = await viewModel.SaveAsync();
        Assert.IsFalse(nothingSaved.IsSuccess, "Nothing was saved in this loaded state yet.");

        viewModel.RawText = "[boot]\nsystemd=false\n";
        var saved = await viewModel.SaveAsync();

        Assert.IsTrue(saved.IsSuccess);
        Assert.AreEqual("Ubuntu", saved.DistroName);
        Assert.IsFalse(viewModel.IsModified);
        Assert.IsTrue(viewModel.ShowRestartPanel);
        Assert.IsTrue(viewModel.CanSaveAndTerminate);

        var savedAgain = await viewModel.SaveAsync();
        Assert.IsTrue(savedAgain.IsSuccess, "The last save succeeded and nothing changed since.");
        Assert.AreEqual(1, configService.SaveCount);
    }

    [TestMethod]
    public async Task RefreshFromDocument_ControlWriteBack_DoesNotEditFile()
    {
        var content = "[boot]\nsystemd=true\n[user]\ndefault=bob\n";
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, content)));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        content = "[network]\nhostname=box\n";
        await viewModel.LoadAsync();
        SimulateControlWriteBack(viewModel);

        Assert.AreEqual("[network]\nhostname=box\n", viewModel.RawText);
        Assert.IsFalse(viewModel.IsModified);

        // The systemd toggle was on before the reload; the control now writes back Off, which is the shown default.
        viewModel.Rows.Single(row => row.KeyId == "boot.systemd").BooleanValue = false;
        viewModel.Rows.Single(row => row.KeyId == "user.default").Value = string.Empty;

        Assert.AreEqual("[network]\nhostname=box\n", viewModel.RawText);
        Assert.IsFalse(viewModel.IsModified);
    }

    [TestMethod]
    public async Task RestoreDefaults_ControlWriteBack_DoesNotEditFile()
    {
        var content = "[boot]\nsystemd=true\n[automount]\nenabled=false\n";
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(content.Length == 0 ? CreateMissingDocument(distroName) : CreateDocument(distroName, content)))
        {
            RestoreDefaultsHandler = distroName =>
            {
                content = string.Empty;
                return Task.FromResult(new WslDistroConfigDeleteResult(distroName, "/etc/wsl.conf", true, "C:/backup", true, null, DateTimeOffset.UnixEpoch));
            },
        };
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        await viewModel.RestoreDefaultsAsync();
        SimulateControlWriteBack(viewModel);
        viewModel.Rows.Single(row => row.KeyId == "boot.systemd").BooleanValue = false;

        Assert.AreEqual(string.Empty, viewModel.RawText);
        Assert.IsFalse(viewModel.IsModified);
    }

    [TestMethod]
    public async Task SyncFromRawText_ControlWriteBack_DoesNotChangeTypedText()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, "[boot]\nsystemd=true\n")));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        viewModel.RawText = "[boot]\n";
        SimulateControlWriteBack(viewModel);
        viewModel.Rows.Single(row => row.KeyId == "boot.systemd").BooleanValue = false;

        Assert.AreEqual("[boot]\n", viewModel.RawText);
    }

    [TestMethod]
    public async Task RowEdit_ClearingTextValue_RemovesKey()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateDocument(distroName, "[user]\ndefault=bob\n")));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        var row = viewModel.Rows.Single(r => r.KeyId == "user.default");
        row.Value = string.Empty;

        Assert.IsFalse(viewModel.RawText.Contains("default", StringComparison.Ordinal), viewModel.RawText);
        Assert.IsTrue(viewModel.IsModified);
        Assert.IsTrue(row.IsDefault);
    }

    [TestMethod]
    public async Task Rows_AbsentKeys_ShowSchemaDefaultAndWriteOnlyOnChange()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateMissingDocument(distroName)));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        var automount = viewModel.Rows.Single(r => r.KeyId == "automount.enabled");
        var interop = viewModel.Rows.Single(r => r.KeyId == "interop.enabled");
        var systemd = viewModel.Rows.Single(r => r.KeyId == "boot.systemd");
        var root = viewModel.Rows.Single(r => r.KeyId == "automount.root");

        Assert.IsTrue(automount.BooleanValue);
        Assert.IsTrue(automount.IsDefault);
        Assert.IsTrue(interop.BooleanValue);
        Assert.IsFalse(systemd.BooleanValue);
        Assert.IsTrue(systemd.IsDefault);
        Assert.IsNull(root.Value);
        Assert.AreEqual("/mnt/", root.PlaceholderText);
        Assert.IsTrue(root.IsDefault);
        Assert.AreEqual(string.Empty, viewModel.RawText);

        automount.BooleanValue = false;

        StringAssert.Contains(viewModel.RawText, "[automount]\nenabled=false\n");
        Assert.IsFalse(automount.IsDefault);
        Assert.IsTrue(viewModel.IsModified);
    }

    [TestMethod]
    public async Task Rows_AreReadOnlyWhileReadFailed()
    {
        var configService = new SequenceDistroConfigService((distroName, _) => Task.FromResult(CreateFailedDocument(distroName, "timed out")));
        var viewModel = CreateViewModel(configService);
        viewModel.SetSelectedDistro("Ubuntu");
        await viewModel.LoadAsync();

        Assert.IsTrue(viewModel.Rows.All(row => !row.IsEditable));
        Assert.IsTrue(viewModel.IsEditorReadOnly);
    }

    private static void SimulateControlWriteBack(DistroSettingsViewModel viewModel)
    {
        foreach (var row in viewModel.Rows)
        {
            if (row.IsBoolean)
            {
                row.BooleanValue = row.BooleanValue;
            }
            else
            {
                // A TextBox cannot hold null, so it writes back an empty string for an unset key.
                row.Value = row.Value ?? string.Empty;
            }
        }
    }

    private static DistroSettingsViewModel CreateViewModel(IWslDistroConfigService configService)
        => new(
            configService,
            new StubDashboardStatusService(CreateSnapshot("Ubuntu", "Debian")),
            new StubGlobalConfigService("[wsl2]\nmemory=4GB\n"));

    private static DashboardStatusSnapshot CreateSnapshot(params string[] distroNames)
    {
        var defaultName = distroNames.FirstOrDefault();
        return new(
            new WslEnvironmentStatus(
                WslAvailability.Available,
                "WSL is available.",
                defaultName,
                2,
                "6.6.87.2",
                "2.5.9",
                "10.0.26100",
                false,
                null,
                null),
            new WslDistroInventory(
                WslAvailability.Available,
                distroNames.Select((name, index) => new WslDistro(name, WslDistroState.Running, "Running", 2, index == 0)).ToArray(),
                "Loaded WSL distro inventory."));
    }

    private static WslDistroConfigDocument CreateDocument(string distroName, string content)
        => new(
            distroName,
            IniParser.Parse(content),
            content,
            true,
            DateTimeOffset.UnixEpoch,
            WslConfigValidationResult.Empty);

    private static WslDistroConfigDocument CreateMissingDocument(string distroName)
        => new(
            distroName,
            IniParser.Parse(string.Empty),
            string.Empty,
            false,
            DateTimeOffset.UnixEpoch,
            WslConfigValidationResult.Empty);

    private static WslDistroConfigDocument CreateFailedDocument(string distroName, string summary)
        => new(
            distroName,
            IniParser.Parse(string.Empty),
            string.Empty,
            false,
            DateTimeOffset.UnixEpoch,
            WslConfigValidationResult.Empty,
            new WslCommandError(WslErrorKind.Unknown, summary));

    private static WslDistroConfigSaveResult CreateSaveResult(string distroName, string? backupPath)
        => new(distroName, "/etc/wsl.conf", backupPath, DateTimeOffset.UnixEpoch, WslConfigValidationResult.Empty, WslConfigRestartImpact.TerminateDistro);

    private sealed class SequenceDistroConfigService : IWslDistroConfigService
    {
        private readonly Queue<Func<string, CancellationToken, Task<WslDistroConfigDocument>>> readHandlers;
        private readonly Func<string, CancellationToken, Task<WslDistroConfigDocument>> lastHandler;

        public SequenceDistroConfigService(params Func<string, CancellationToken, Task<WslDistroConfigDocument>>[] readHandlers)
        {
            this.readHandlers = new Queue<Func<string, CancellationToken, Task<WslDistroConfigDocument>>>(readHandlers);
            lastHandler = readHandlers[^1];
        }

        public int CancelledReadCount { get; private set; }

        public int ReadCount { get; private set; }

        public int SaveCount { get; private set; }

        public Func<string, IniDocument, Task<WslDistroConfigSaveResult>>? SaveHandler { get; init; }

        public Func<string, Task<WslDistroConfigDeleteResult>>? RestoreDefaultsHandler { get; init; }

        public async Task<WslDistroConfigDocument> ReadAsync(string distroName, CancellationToken cancellationToken = default)
        {
            ReadCount++;
            var handler = readHandlers.Count > 0 ? readHandlers.Dequeue() : lastHandler;
            try
            {
                return await handler.Invoke(distroName, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                CancelledReadCount++;
                throw;
            }
        }

        public WslConfigValidationResult Validate(IniDocument document, WslDistroCapabilityContext capabilities)
            => WslConfigValidationResult.Empty;

        public List<string?> LoadedContents { get; } = new();

        public Task<WslDistroConfigSaveResult> SaveAsync(string distroName, IniDocument document, WslDistroCapabilityContext capabilities, string? loadedContent = null, CancellationToken cancellationToken = default)
        {
            SaveCount++;
            LoadedContents.Add(loadedContent);
            return SaveHandler?.Invoke(distroName, document) ?? throw new NotSupportedException();
        }

        public Task<IReadOnlyList<WslConfigProbeResult>> ProbeAsync(string distroName, IniDocument document, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<WslDistroConfigDeleteResult> RestoreDefaultsAsync(string distroName, CancellationToken cancellationToken = default)
            => RestoreDefaultsHandler?.Invoke(distroName) ?? throw new NotSupportedException();
    }

    private sealed class StubDashboardStatusService : IDashboardStatusService
    {
        private readonly DashboardStatusSnapshot snapshot;

        public StubDashboardStatusService(DashboardStatusSnapshot snapshot)
        {
            this.snapshot = snapshot;
        }

        public Task<DashboardStatusSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(snapshot);
    }

    private sealed class StubGlobalConfigService : IWslGlobalConfigService
    {
        private readonly string content;

        public StubGlobalConfigService(string content)
        {
            this.content = content;
        }

        public Task<WslGlobalConfigDocument> ReadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new WslGlobalConfigDocument(".wslconfig", true, content, DateTimeOffset.UnixEpoch, WslConfigValidationResult.Empty));

        public WslConfigValidationResult Validate(string content)
            => WslConfigValidationResult.Empty;

        public Task<WslGlobalConfigSaveResult> SaveAsync(string content, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
