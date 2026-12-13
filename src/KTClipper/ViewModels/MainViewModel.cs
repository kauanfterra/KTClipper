using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using KTClipper.Core.Downloads;
using KTClipper.Core.Storage;
using KTClipper.Services;

namespace KTClipper.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IShell
{
    private const int MaxToasts = 3;
    private static readonly TimeSpan ToastLifetime = TimeSpan.FromSeconds(4);

    private readonly AppServices _services;
    private readonly Dictionary<string, IPage> _pages;

    public MainViewModel(AppServices services)
    {
        _services = services;

        var ffmpeg = new FfmpegSetupViewModel(services.Ffmpeg, services.FfmpegInstaller, this);
        DownloadPage = new DownloadPageViewModel(services, this, ffmpeg);
        QueuePage = new QueuePageViewModel(services.Queue, this);
        HistoryPage = new HistoryPageViewModel(services.History, this);
        SettingsPage = new SettingsPageViewModel(services, this, ffmpeg);

        _pages = new Dictionary<string, IPage>
        {
            [Pages.Download] = DownloadPage,
            [Pages.Queue] = QueuePage,
            [Pages.History] = HistoryPage,
            [Pages.Settings] = SettingsPage,
        };

        services.Queue.PropertyChanged += OnQueuePropertyChanged;
        services.Queue.ItemCompleted += OnDownloadCompleted;
        services.Queue.ItemFailed += OnDownloadFailed;

        CurrentPage = DownloadPage;
    }

    public DownloadPageViewModel DownloadPage { get; }
    public QueuePageViewModel QueuePage { get; }
    public HistoryPageViewModel HistoryPage { get; }
    public SettingsPageViewModel SettingsPage { get; }

    public DownloadQueue Queue => _services.Queue;

    public ObservableCollection<ToastViewModel> Toasts { get; } = [];

    public string VersionText { get; } =
        $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"}";

    /// <summary>Key of the open page; the sidebar RadioButtons bind to it.</summary>
    [ObservableProperty]
    private string _selectedPage = Pages.Download;

    [ObservableProperty]
    private object _currentPage = null!;

    [ObservableProperty]
    private DialogViewModel? _dialog;

    public int ActiveDownloads => _services.Queue.ActiveCount;

    public double OverallProgress => _services.Queue.OverallProgress;

    /// <summary>Called once the window is shown.</summary>
    public void Start() => DownloadPage.OnNavigatedTo();

    partial void OnSelectedPageChanged(string value)
    {
        if (!_pages.TryGetValue(value, out var page))
            return;
        CurrentPage = page;
        page.OnNavigatedTo();
    }

    public void Navigate(string page) => SelectedPage = page;

    public void ShowToast(string message, ToastKind kind = ToastKind.Info)
    {
        var toast = new ToastViewModel(message, kind);
        Toasts.Add(toast);
        while (Toasts.Count > MaxToasts)
            Toasts.RemoveAt(0);
        _ = DismissLaterAsync(toast);
    }

    private async Task DismissLaterAsync(ToastViewModel toast)
    {
        await Task.Delay(ToastLifetime);
        Toasts.Remove(toast);
    }

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText, string cancelText)
    {
        var dialog = new DialogViewModel(title, message, confirmText, cancelText);
        Dialog = dialog;
        try
        {
            return await dialog.Result;
        }
        finally
        {
            Dialog = null;
        }
    }

    private void OnQueuePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DownloadQueue.ActiveCount))
            OnPropertyChanged(nameof(ActiveDownloads));
        else if (e.PropertyName == nameof(DownloadQueue.OverallProgress))
            OnPropertyChanged(nameof(OverallProgress));
    }

    private async void OnDownloadCompleted(DownloadItem item)
    {
        if (item.OutputPath is null)
            return;

        var request = item.Request;
        var entry = new HistoryEntry(
            request.VideoId,
            request.Title,
            request.Author,
            item.OutputPath,
            request.Kind,
            DateTimeOffset.Now,
            request.ThumbnailUrl);

        HistoryPage.Prepend(entry);

        if (_services.Settings.Current.NotifyOnComplete)
            ShowToast($"Saved “{request.Title}”", ToastKind.Success);

        try
        {
            await _services.History.AddAsync(entry);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The download itself worked; history just won't remember it after a restart.
        }
    }

    private void OnDownloadFailed(DownloadItem item) =>
        ShowToast($"Couldn't download “{item.Request.Title}”. {item.Error}", ToastKind.Error);
}
