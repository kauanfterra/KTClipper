using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KTClipper.Core.Common;
using KTClipper.Core.Downloads;
using KTClipper.Core.Links;
using KTClipper.Core.Media;
using KTClipper.Services;

namespace KTClipper.ViewModels;

public sealed partial class DownloadPageViewModel : ObservableObject, IPage
{
    private static readonly TimeSpan PreviewDelay = TimeSpan.FromMilliseconds(400);

    private readonly AppServices _services;
    private readonly IShell _shell;
    private CancellationTokenSource? _previewCts;
    private string? _lastClipboardLink;
    private DownloadRequest? _waitingForFfmpeg;

    public DownloadPageViewModel(AppServices services, IShell shell, FfmpegSetupViewModel ffmpeg)
    {
        _services = services;
        _shell = shell;
        Ffmpeg = ffmpeg;
        Ffmpeg.Installed += OnFfmpegInstalled;
        _services.Settings.Changed += _ => OnPropertyChanged(nameof(SaveLocationText));
    }

    public FfmpegSetupViewModel Ffmpeg { get; }

    public ObservableCollection<string> Qualities { get; } = [];

    [ObservableProperty]
    private string _linkText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private bool _isLoadingPreview;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview), nameof(DurationText), nameof(ShowEmptyHint))]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private VideoPreview? _preview;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowEmptyHint))]
    private string? _inlineError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVideo), nameof(IsAudio))]
    private MediaKind _selectedKind = MediaKind.VideoMp4;

    [ObservableProperty]
    private string? _selectedQuality;

    [ObservableProperty]
    private bool _needsFfmpeg;

    public bool HasPreview => Preview is not null;

    public string DurationText => Formatting.Duration(Preview?.Duration);

    public bool ShowEmptyHint => Preview is null && !IsLoadingPreview && string.IsNullOrEmpty(InlineError);

    public string SaveLocationText => $"Saves to {_services.Settings.Current.DownloadFolder}";

    public bool IsVideo
    {
        get => SelectedKind == MediaKind.VideoMp4;
        set { if (value) SelectedKind = MediaKind.VideoMp4; }
    }

    public bool IsAudio
    {
        get => SelectedKind == MediaKind.AudioMp3;
        set { if (value) SelectedKind = MediaKind.AudioMp3; }
    }

    public void OnNavigatedTo()
    {
        // Copied a link before opening the app? Fill it in.
        if (!string.IsNullOrWhiteSpace(LinkText))
            return;

        var text = _services.Clipboard.GetText()?.Trim();
        if (text is not null && text != _lastClipboardLink && LinkParser.Parse(text).IsValid)
        {
            _lastClipboardLink = text;
            LinkText = text;
        }
    }

    partial void OnLinkTextChanged(string value) => _ = LoadPreviewAsync(value);

    partial void OnIsLoadingPreviewChanged(bool value) => OnPropertyChanged(nameof(ShowEmptyHint));

    private async Task LoadPreviewAsync(string text)
    {
        _previewCts?.Cancel();
        var cts = new CancellationTokenSource();
        _previewCts = cts;

        InlineError = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            Preview = null;
            IsLoadingPreview = false;
            return;
        }

        var parsed = LinkParser.Parse(text);
        if (!parsed.IsValid)
        {
            Preview = null;
            IsLoadingPreview = false;
            InlineError = parsed.Error;
            return;
        }

        if (Preview?.VideoId == parsed.VideoId)
            return;

        Preview = null;
        IsLoadingPreview = true;
        try
        {
            await Task.Delay(PreviewDelay, cts.Token);
            var preview = await _services.Youtube.GetPreviewAsync(parsed.VideoId!, cts.Token);
            if (cts.IsCancellationRequested)
                return;

            Qualities.Clear();
            foreach (var quality in preview.VideoQualities)
                Qualities.Add(quality);
            SelectedQuality = PickDefaultQuality(preview.VideoQualities);
            Preview = preview;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            // A newer link replaced this one.
        }
        catch (Exception ex)
        {
            if (!cts.IsCancellationRequested)
                InlineError = ErrorMessages.ToFriendly(ex);
        }
        finally
        {
            if (_previewCts == cts)
                IsLoadingPreview = false;
        }
    }

    /// <summary>Best quality up to 1080p: a sensible size for most people.</summary>
    internal static string? PickDefaultQuality(IReadOnlyList<string> qualities)
    {
        static int Height(string label) =>
            int.TryParse(new string(label.TakeWhile(char.IsDigit).ToArray()), out var h) ? h : 0;

        return qualities.FirstOrDefault(q => Height(q) is > 0 and <= 1080) ?? qualities.FirstOrDefault();
    }

    [RelayCommand]
    private void Paste()
    {
        var text = _services.Clipboard.GetText();
        if (string.IsNullOrWhiteSpace(text))
        {
            _shell.ShowToast("The clipboard has no text to paste.");
            return;
        }
        LinkText = text.Trim();
    }

    [RelayCommand]
    private void Clear() => LinkText = string.Empty;

    private bool CanDownload() => Preview is not null && !IsLoadingPreview;

    [RelayCommand(CanExecute = nameof(CanDownload))]
    private void Download()
    {
        if (Preview is not { } preview)
            return;

        var request = new DownloadRequest(
            preview.VideoId,
            preview.Title,
            preview.Author,
            preview.ThumbnailUrl,
            SelectedKind,
            SelectedKind == MediaKind.VideoMp4 ? SelectedQuality : null,
            _services.Settings.Current.DownloadFolder);

        Ffmpeg.Refresh();
        if (!Ffmpeg.IsInstalled)
        {
            _waitingForFfmpeg = request;
            NeedsFfmpeg = true;
            return;
        }

        Start(request);
    }

    [RelayCommand]
    private void DismissFfmpeg()
    {
        _waitingForFfmpeg = null;
        NeedsFfmpeg = false;
    }

    private void OnFfmpegInstalled()
    {
        NeedsFfmpeg = false;
        if (_waitingForFfmpeg is { } request)
        {
            _waitingForFfmpeg = null;
            Start(request);
        }
    }

    private void Start(DownloadRequest request)
    {
        _services.Queue.Enqueue(request);
        _shell.ShowToast($"Downloading “{request.Title}”");

        // Only clear the box if it still shows this video (the user may have pasted another meanwhile).
        if (LinkParser.Parse(LinkText).VideoId == request.VideoId)
        {
            _lastClipboardLink = LinkText.Trim();
            LinkText = string.Empty;
        }
    }
}
