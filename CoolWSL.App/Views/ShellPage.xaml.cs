using CoolWSL.App.Dialogs.ConfirmationDialogs;
using CoolWSL.App.Services;
using CoolWSL.App.ViewModels;
using CoolWSL.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace CoolWSL.App.Views;

public sealed partial class ShellPage : Page
{
    private readonly DashboardStatusFeed statusFeed;
    private readonly DistroSettingsViewModel distroSettings;
    private object? acceptedSelection;
    private bool isRestoringSelection;

    public ShellPage(
        ShellViewModel viewModel,
        DashboardStatusFeed statusFeed,
        DistroSettingsViewModel distroSettings)
    {
        ViewModel = viewModel;
        this.statusFeed = statusFeed;
        this.distroSettings = distroSettings;
        InitializeComponent();
        Loaded += OnLoaded;
    }

    public ShellViewModel ViewModel { get; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;

        if (RootNavigationView.SelectedItem is null && RootNavigationView.MenuItems.Count > 0)
        {
            RootNavigationView.SelectedItem = RootNavigationView.MenuItems[0];
        }

        if (RootNavigationView.SelectedItem is NavigationViewItem selectedItem)
        {
            selectedItem.Focus(FocusState.Programmatic);
        }

        // The shell lives as long as the window. The distro list follows every status refresh the app makes;
        // the dashboard, which is the start page, makes the first one.
        statusFeed.Changed += OnStatusFeedChanged;
        if (statusFeed.Latest is not null || statusFeed.LatestFailure is not null)
        {
            ApplyDistroItems();
        }
    }

    private void OnStatusFeedChanged(object? sender, EventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            ApplyDistroItems();
        }
        else
        {
            DispatcherQueue.TryEnqueue(ApplyDistroItems);
        }
    }

    /// <summary>
    /// Brings the distro items in line with the latest snapshot in place, so the selected item stays selected
    /// unless its distro is gone; then the dashboard is selected. When WSL gave no answer, no item is removed.
    /// </summary>
    private void ApplyDistroItems()
    {
        var snapshot = statusFeed.Latest;
        var distros = snapshot?.DistroInventory.Distros ?? Array.Empty<WslDistro>();
        var isInventoryKnown = snapshot is not null && snapshot.DistroInventory.Availability != WslAvailability.Unavailable;
        var selectedDistroRemoved = false;

        for (var i = RootNavigationView.MenuItems.Count - 1; i >= 0; i--)
        {
            if (isInventoryKnown &&
                RootNavigationView.MenuItems[i] is NavigationViewItem item &&
                item.Tag is WslDistro existing &&
                !distros.Any(distro => string.Equals(distro.Name, existing.Name, StringComparison.Ordinal)))
            {
                selectedDistroRemoved |= ReferenceEquals(RootNavigationView.SelectedItem, item);
                RootNavigationView.MenuItems.RemoveAt(i);
            }
        }

        var headerIndex = RootNavigationView.MenuItems.IndexOf(DistrosHeader);
        if (headerIndex < 0)
        {
            return;
        }

        var insertAt = headerIndex + 1;
        foreach (var distro in distros)
        {
            var existingItem = RootNavigationView.MenuItems
                .OfType<NavigationViewItem>()
                .FirstOrDefault(item => item.Tag is WslDistro tagged && string.Equals(tagged.Name, distro.Name, StringComparison.Ordinal));

            if (existingItem is not null)
            {
                existingItem.Tag = distro;
                insertAt = RootNavigationView.MenuItems.IndexOf(existingItem) + 1;
                continue;
            }

            RootNavigationView.MenuItems.Insert(insertAt++, new NavigationViewItem
            {
                Content = distro.Name,
                Tag = distro,
                Icon = new FontIcon { Glyph = "\uEC7A" },
            });
        }

        var placeholderText = ShellViewModel.GetDistroPlaceholderText(snapshot);
        DistrosLoadingItem.Content = placeholderText ?? string.Empty;
        DistrosLoadingItem.Visibility = placeholderText is null ? Visibility.Collapsed : Visibility.Visible;

        if (selectedDistroRemoved)
        {
            RootNavigationView.SelectedItem = DashboardNavItem;
        }
    }

    private async void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (isRestoringSelection)
        {
            return;
        }

        if (args.SelectedItemContainer?.Tag is WslDistro distro)
        {
            if (distroSettings.WouldDiscardEdits(distro.Name) && !await ConfirmDiscardEditsAsync(distro.Name))
            {
                RestoreSelection();
                return;
            }

            acceptedSelection = args.SelectedItem;
            ContentFrame.Navigate(typeof(DistroPage), distro.Name);
            return;
        }

        if (args.SelectedItemContainer?.Tag is not string sectionName)
        {
            return;
        }

        acceptedSelection = args.SelectedItem;

        switch (sectionName)
        {
            case "Dashboard":
                ContentFrame.Navigate(typeof(DashboardPage));
                break;
            case "Logs":
                ContentFrame.Navigate(typeof(LogsPage));
                break;
            case "Settings":
                ContentFrame.Navigate(typeof(SettingsPage));
                break;
        }
    }

    private void RestoreSelection()
    {
        isRestoringSelection = true;
        try
        {
            RootNavigationView.SelectedItem = acceptedSelection;
        }
        finally
        {
            isRestoringSelection = false;
        }
    }

    public bool HasUnsavedEdits => distroSettings.IsModified;

    /// <summary>
    /// Asks whether closing the app may discard the unsaved edits. False too while another dialog is open,
    /// since only one can be shown at a time and that one needs an answer first.
    /// </summary>
    public async Task<bool> ConfirmCloseAsync()
        => !VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Any(static popup => popup.Child is ContentDialog) &&
           await ConfirmDiscardEditsAsync("Close CoolWSL", "Closing CoolWSL discards every edit since the last load of /etc/wsl.conf.");

    private Task<bool> ConfirmDiscardEditsAsync(string distroName)
        => ConfirmDiscardEditsAsync($"Open {distroName}", $"Opening {distroName} discards every edit since the last load of /etc/wsl.conf.");

    private async Task<bool> ConfirmDiscardEditsAsync(string confirmButtonText, string impactText)
    {
        var request = new OperationRequest(
            "Discard unsaved changes?",
            confirmButtonText,
            "Unsaved /etc/wsl.conf edits of the selected distro",
            impactText,
            "Cancel keeps the edits; save them on the distro's Settings tab first.");

        var dialog = new OperationConfirmationDialog(request)
        {
            XamlRoot = XamlRoot,
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
