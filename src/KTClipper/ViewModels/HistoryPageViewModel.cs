using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KTClipper.Core.Common;
using KTClipper.Core.Media;
using KTClipper.Core.Storage;
using KTClipper.Services;

namespace KTClipper.ViewModels;

public sealed class HistoryItemViewModel
{
    public HistoryItemViewModel(HistoryEntry entry)
    {
        Entry = entry;
        FileExists = File.Exists(entry.FilePath);
    }

    public HistoryEntry Entry { get; }
    public string Title => Entry.Title;
    public string ThumbnailUrl => Entry.ThumbnailUrl;
    public bool FileExists { get; }
    public string KindGlyph => Entry.Kind == MediaKind.AudioMp3 ? "" : ""; // music note / video

    public string Details =>
        $"{Entry.Author}, {(Entry.Kind == MediaKind.AudioMp3 ? "MP3" : "MP4")}, {Formatting.RelativeDate(Entry.CompletedAt, DateTimeOffset.Now)}";

    public bool Matches(string search) =>
        Entry.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase) ||
        Entry.Author.Contains(search, StringComparison.CurrentCultureIgnoreCase);
}

public sealed partial class HistoryPageViewModel : ObservableObject, IPage
{
    private readonly HistoryStore _store;
    private readonly IShell _shell;

    public HistoryPageViewModel(HistoryStore store, IShell shell)
    {
        _store = store;
        _shell = shell;
        View = CollectionViewSource.GetDefaultView(Items);
        View.Filter = o => string.IsNullOrWhiteSpace(SearchText) || ((HistoryItemViewModel)o).Matches(SearchText.Trim());
        Items.CollectionChanged += (_, _) => RaiseStateChanged();
    }

    public ObservableCollection<HistoryItemViewModel> Items { get; } = [];

    public ICollectionView View { get; }

    [ObservableProperty]
    private string _searchText = string.Empty;

    public bool IsEmpty => Items.Count == 0;

    public bool HasNoMatches => !IsEmpty && View.IsEmpty;

    public string NoMatchesText => $"Nothing in your history matches “{SearchText.Trim()}”.";

    public void OnNavigatedTo() => _ = LoadAsync();

    public void Prepend(HistoryEntry entry)
    {
        var existing = Items.FirstOrDefault(i => string.Equals(i.Entry.FilePath, entry.FilePath, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
            Items.Remove(existing);
        Items.Insert(0, new HistoryItemViewModel(entry));
    }

    private async Task LoadAsync()
    {
        var entries = await _store.LoadAsync();

        // Merge instead of clearing, so a download that finished while loading isn't lost.
        var known = Items.Select(i => i.Entry.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries.Where(e => !known.Contains(e.FilePath)))
            Items.Add(new HistoryItemViewModel(entry));
    }

    partial void OnSearchTextChanged(string value)
    {
        View.Refresh();
        RaiseStateChanged();
    }

    private void RaiseStateChanged()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasNoMatches));
        OnPropertyChanged(nameof(NoMatchesText));
    }

    [RelayCommand]
    private void OpenFile(HistoryItemViewModel? item)
    {
        if (item is not null && !ShellService.OpenFile(item.Entry.FilePath))
            _shell.ShowToast("Couldn't open the file. It may have been moved or deleted.", ToastKind.Error);
    }

    [RelayCommand]
    private void ShowInFolder(HistoryItemViewModel? item)
    {
        if (item is not null && !ShellService.ShowInFolder(item.Entry.FilePath))
            _shell.ShowToast("Couldn't open the folder. It may have been moved or deleted.", ToastKind.Error);
    }

    [RelayCommand]
    private async Task RemoveAsync(HistoryItemViewModel? item)
    {
        if (item is null)
            return;
        Items.Remove(item);
        await _store.RemoveAsync(item.Entry.FilePath);
    }

    [RelayCommand]
    private void GoToDownload() => _shell.Navigate(Pages.Download);
}
