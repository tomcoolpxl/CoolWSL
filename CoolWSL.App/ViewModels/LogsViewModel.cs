using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using CoolWSL.App.Models;
using CoolWSL.App.Services;
using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;

namespace CoolWSL.App.ViewModels;

public sealed class LogsViewModel : INotifyPropertyChanged
{
    private static readonly TimeSpan DefaultSearchDelay = TimeSpan.FromMilliseconds(250);

    private readonly IAppLogReader logReader;
    private readonly TimeSpan searchDelay;
    private readonly RefreshCoordinator loadCoordinator = new();
    private readonly RefreshCoordinator searchCoordinator = new();
    private IReadOnlyList<AppLogEntry> loadedEntries = Array.Empty<AppLogEntry>();
    private string currentLevelFilter = "All";
    private string currentSearchText = string.Empty;
    private string summaryText = "No metadata log entries loaded.";
    private string lastLoadedText = "Not refreshed yet.";

    public LogsViewModel(IAppLogReader logReader)
        : this(logReader, DefaultSearchDelay)
    {
    }

    public LogsViewModel(IAppLogReader logReader, TimeSpan searchDelay)
    {
        this.logReader = logReader;
        this.searchDelay = searchDelay;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<LogEntryRow> Entries { get; } = [];

    public string SummaryText
    {
        get => summaryText;
        private set
        {
            if (string.Equals(summaryText, value, StringComparison.Ordinal))
            {
                return;
            }

            summaryText = value;
            OnPropertyChanged();
        }
    }

    public string LastLoadedText
    {
        get => lastLoadedText;
        private set
        {
            if (string.Equals(lastLoadedText, value, StringComparison.Ordinal))
            {
                return;
            }

            lastLoadedText = value;
            OnPropertyChanged();
        }
    }

    public bool HasEntries => Entries.Count > 0;

    public bool ShowEmptyState => !HasEntries;

    /// <summary>
    /// Reads the log files off the calling (UI) thread and shows them filtered; the result is applied on the
    /// caller's context. A newer load wins over an older one.
    /// </summary>
    public async Task LoadAsync(string levelFilter, string searchText)
    {
        var lease = loadCoordinator.Start();
        SetCriteria(levelFilter, searchText);
        IReadOnlyList<AppLogEntry> entries;

        try
        {
            entries = await Task.Run(logReader.GetEntries, lease.CancellationToken);
        }
        catch (Exception ex)
        {
            if (loadCoordinator.IsLatest(lease.Version))
            {
                SummaryText = $"The log files could not be read: {ex.Message}";
                LastLoadedText = $"Refresh failed {DateTimeOffset.Now:t}";
            }

            return;
        }

        if (!loadCoordinator.IsLatest(lease.Version))
        {
            return;
        }

        // Filter with the newest criteria: the search text may have changed while the files were read.
        loadedEntries = entries;
        LastLoadedText = $"Refreshed {DateTimeOffset.Now:t}";
        ApplyFilter(currentLevelFilter, currentSearchText);
    }

    /// <summary>Filters the loaded entries after a short pause in typing; a newer search wins over an older one.</summary>
    public async Task SearchAsync(string levelFilter, string searchText)
    {
        var lease = searchCoordinator.Start();
        SetCriteria(levelFilter, searchText);

        try
        {
            await Task.Delay(searchDelay, lease.CancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (searchCoordinator.IsLatest(lease.Version))
        {
            ApplyFilter(currentLevelFilter, currentSearchText);
        }
    }

    /// <summary>Filters the loaded entries in memory without reading the log files again.</summary>
    public void ApplyFilter(string levelFilter, string searchText)
    {
        SetCriteria(levelFilter, searchText);
        var filteredEntries = Filter(loadedEntries, levelFilter, searchText).ToArray();

        Entries.Clear();
        foreach (var entry in filteredEntries)
        {
            Entries.Add(new LogEntryRow(entry));
        }

        SummaryText = loadedEntries.Count == 0
            ? "No metadata log entries have been captured in this app session yet."
            : $"{filteredEntries.Length} of {loadedEntries.Count} metadata log entries shown.";

        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(ShowEmptyState));
    }

    public Task ClearAsync(string levelFilter, string searchText)
    {
        logReader.ClearDisplayedEntries();
        return LoadAsync(levelFilter, searchText);
    }

    private void SetCriteria(string levelFilter, string searchText)
    {
        currentLevelFilter = levelFilter;
        currentSearchText = searchText;
    }

    private static IEnumerable<AppLogEntry> Filter(
        IEnumerable<AppLogEntry> entries,
        string levelFilter,
        string searchText)
    {
        var query = entries;

        if (!string.IsNullOrWhiteSpace(levelFilter) &&
            !string.Equals(levelFilter, "All", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(entry => string.Equals(entry.Level, levelFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            query = query.Where(entry =>
                entry.Area.Contains(searchText, StringComparison.OrdinalIgnoreCase) ||
                entry.Message.Contains(searchText, StringComparison.OrdinalIgnoreCase));
        }

        return query;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
