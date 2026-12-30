using CoolWSL.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace CoolWSL.App.Views;

public sealed partial class LogsPage : Page
{
    public LogsPage()
        : this(App.Services.GetRequiredService<LogsViewModel>())
    {
    }

    internal LogsPage(LogsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        Loaded += OnLoaded;
    }

    public LogsViewModel ViewModel { get; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadAsync(GetLevelFilter(), SearchBox.Text);
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.LoadAsync(GetLevelFilter(), SearchBox.Text);
    }

    private async void OnClearClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.ClearAsync(GetLevelFilter(), SearchBox.Text);
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        ViewModel.ApplyFilter(GetLevelFilter(), SearchBox.Text);
    }

    private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        await ViewModel.SearchAsync(GetLevelFilter(), SearchBox.Text);
    }

    private string GetLevelFilter()
        => (LevelFilterBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All";
}
