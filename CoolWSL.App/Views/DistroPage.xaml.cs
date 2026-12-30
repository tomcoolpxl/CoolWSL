using CoolWSL.App.Dialogs.ConfirmationDialogs;
using CoolWSL.App.Models;
using CoolWSL.App.ViewModels;
using CoolWSL.Core.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;

namespace CoolWSL.App.Views;

public sealed partial class DistroPage : Page
{
    public DistroPage()
        : this(App.Services.GetRequiredService<DistroViewModel>())
    {
    }

    internal DistroPage(DistroViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += OnSizeChanged;
    }

    public DistroViewModel ViewModel { get; }

    private Visibility GetVisibleWhen(bool value)
        => value ? Visibility.Visible : Visibility.Collapsed;

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        await ViewModel.EnsureLoadedAsync(e.Parameter as string);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        UpdateOverviewContentWidth();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private async void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // A refresh can select another distro (for example when the selected one was removed) while Settings is open.
        if (e.PropertyName == nameof(DistroViewModel.SelectedDistroName) &&
            ReferenceEquals(DistroPivot.SelectedItem, SettingsPivotItem))
        {
            await ViewModel.Settings.EnsureLoadedAsync();
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateOverviewContentWidth();
    }

    private void UpdateOverviewContentWidth()
    {
        if (ActualWidth <= 0 ||
            Application.Current.Resources["WidePageContentMaxWidth"] is not double maxWidth)
        {
            return;
        }

        OverviewContentHost.Width = Math.Min(ActualWidth, maxWidth);
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.RefreshAsync();
    }

    private async void OnOpenTerminalClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.OpenTerminalAsync();
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.StartDistroAsync();
    }

    private async void OnTerminateClick(object sender, RoutedEventArgs e)
    {
        var distroName = ViewModel.SelectedDistroName;
        if (string.IsNullOrWhiteSpace(distroName))
        {
            return;
        }

        if (!await ConfirmAsync(CreateTerminateRequest(distroName)))
        {
            return;
        }

        await ViewModel.TerminateDistroAsync(distroName);
    }

    private static OperationRequest CreateTerminateRequest(string distroName)
        => new(
            $"Terminate {distroName}?",
            "Terminate",
            distroName,
            "This immediately stops the selected distro and any running processes inside it.",
            "Cancel is the safe default if you are not sure that the distro can be stopped right now.");

    private async void OnSetDefaultClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.SetDefaultDistroAsync();
    }

    private async void OnDistroPivotSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ReferenceEquals(DistroPivot.SelectedItem, SettingsPivotItem))
        {
            await ViewModel.Settings.EnsureLoadedAsync();
        }
    }

    private async void OnReloadSettingsClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Settings.IsModified)
        {
            var request = new OperationRequest(
                "Discard unsaved changes and reload?",
                "Reload",
                ViewModel.SelectedDistroName ?? "selected distro",
                "This discards every edit since the last load of /etc/wsl.conf and reads the file again.",
                "Saved files on the distro are not modified.");

            if (!await ConfirmAsync(request))
            {
                return;
            }
        }

        await ViewModel.Settings.LoadAsync();
    }

    private async void OnVerifySettingsClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.Settings.VerifyAsync();
    }

    private async void OnSaveSettingsClick(object sender, RoutedEventArgs e)
    {
        await SaveSettingsAsync();
    }

    /// <summary>Saves the editor, and asks before replacing changes that were made outside the app since the load.</summary>
    private async Task<DistroSettingsSaveResult> SaveSettingsAsync()
    {
        var result = await ViewModel.Settings.SaveAsync();
        if (!result.ChangedOutside)
        {
            return result;
        }

        var request = new OperationRequest(
            "Overwrite changes made outside CoolWSL?",
            "Overwrite",
            $"/etc/wsl.conf in {result.DistroName}",
            "The file changed after CoolWSL loaded it. Overwriting replaces those changes with the text in the editor.",
            "The current file is backed up first. Cancel keeps your edits in the editor and leaves the file as it is.");

        if (!await ConfirmAsync(request) ||
            !string.Equals(result.DistroName, ViewModel.SelectedDistroName, StringComparison.Ordinal))
        {
            return result;
        }

        return await ViewModel.Settings.SaveAsync(overwriteOutsideChanges: true);
    }

    private async void OnSaveAndTerminateClick(object sender, RoutedEventArgs e)
    {
        var result = await SaveSettingsAsync();
        if (!result.IsSuccess ||
            result.DistroName is null ||
            !string.Equals(result.DistroName, ViewModel.SelectedDistroName, StringComparison.Ordinal))
        {
            return;
        }

        if (!await ConfirmAsync(CreateTerminateRequest(result.DistroName)) ||
            !string.Equals(result.DistroName, ViewModel.SelectedDistroName, StringComparison.Ordinal))
        {
            return;
        }

        await ViewModel.TerminateDistroAsync(result.DistroName);
    }

    private async void OnRevertSettingsClick(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.Settings.IsModified)
        {
            return;
        }

        var distroLabel = string.IsNullOrWhiteSpace(ViewModel.SelectedDistroName)
            ? "selected distro"
            : ViewModel.SelectedDistroName;

        var request = new OperationRequest(
            "Revert unsaved changes?",
            "Revert",
            distroLabel,
            "This discards every edit since the last load of /etc/wsl.conf.",
            "Saved files on the distro are not modified.");

        if (!await ConfirmAsync(request))
        {
            return;
        }

        ViewModel.Settings.Revert();
    }

    private async void OnRestoreDefaultsClick(object sender, RoutedEventArgs e)
    {
        var distroName = ViewModel.SelectedDistroName;
        if (string.IsNullOrWhiteSpace(distroName))
        {
            return;
        }

        var request = new OperationRequest(
            $"Restore defaults for {distroName}?",
            "Restore defaults",
            distroName,
            ViewModel.Settings.IsModified
                ? "This deletes /etc/wsl.conf inside the distro so WSL falls back to its built-in defaults, and discards your unsaved edits."
                : "This deletes /etc/wsl.conf inside the distro so WSL falls back to its built-in defaults.",
            "A timestamped backup of the current file is kept under %LocalAppData%\\CoolWSL\\Backups\\WslDistroConfig before the file is removed.");

        // The selection can change while the dialog is open.
        if (!await ConfirmAsync(request) ||
            !string.Equals(distroName, ViewModel.SelectedDistroName, StringComparison.Ordinal))
        {
            return;
        }

        await ViewModel.Settings.RestoreDefaultsAsync();
    }

    private void OnOpenWslSettingsClick(object sender, RoutedEventArgs e)
    {
        ViewModel.Settings.OpenWslSettings();
    }

    private async void OnRefreshDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.Diagnostics.RefreshAsync();
    }

    private static void CopyToClipboard(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
    }

    private async Task<bool> ConfirmAsync(OperationRequest request)
    {
        var dialog = new OperationConfirmationDialog(request)
        {
            XamlRoot = XamlRoot,
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
