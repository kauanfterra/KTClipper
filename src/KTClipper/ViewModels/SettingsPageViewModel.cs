using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KTClipper.Core.Storage;
using KTClipper.Services;
using KTClipper.Themes;
using Microsoft.Win32;

namespace KTClipper.ViewModels;

public sealed partial class SettingsPageViewModel : ObservableObject, IPage
{
    private readonly AppServices _services;
    private readonly IShell _shell;
    private bool _loading;

    public SettingsPageViewModel(AppServices services, IShell shell, FfmpegSetupViewModel ffmpeg)
    {
        _services = services;
        _shell = shell;
        Ffmpeg = ffmpeg;
        LoadFromSettings();
    }

    public FfmpegSetupViewModel Ffmpeg { get; }

    public string VersionText { get; } =
        $"KTClipper {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"} by kauanfterra";

    [ObservableProperty]
    private string _downloadFolder = string.Empty;

    [ObservableProperty]
    private int _maxConcurrent;

    [ObservableProperty]
    private AppTheme _theme;

    [ObservableProperty]
    private bool _notifyOnComplete;

    public void OnNavigatedTo()
    {
        LoadFromSettings();
        Ffmpeg.Refresh();
    }

    private void LoadFromSettings()
    {
        _loading = true;
        var s = _services.Settings.Current;
        DownloadFolder = s.DownloadFolder;
        MaxConcurrent = s.MaxConcurrent;
        Theme = s.Theme;
        NotifyOnComplete = s.NotifyOnComplete;
        _loading = false;
    }

    partial void OnDownloadFolderChanged(string value) => Save(s => s with { DownloadFolder = value });

    partial void OnMaxConcurrentChanged(int value)
    {
        Save(s => s with { MaxConcurrent = value });
        if (!_loading)
            _services.Queue.Pump(); // start waiting downloads right away if the limit went up
    }

    partial void OnThemeChanged(AppTheme value)
    {
        if (_loading) return;
        ThemeManager.Apply(value);
        Save(s => s with { Theme = value });
    }

    partial void OnNotifyOnCompleteChanged(bool value) => Save(s => s with { NotifyOnComplete = value });

    private async void Save(Func<AppSettings, AppSettings> change)
    {
        if (_loading)
            return;

        try
        {
            await _services.Settings.UpdateAsync(change);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _shell.ShowToast("Couldn't save settings. They'll apply until you close KTClipper.", ToastKind.Error);
        }
    }

    [RelayCommand]
    private void ChangeFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose where KTClipper saves downloads",
            InitialDirectory = Directory.Exists(DownloadFolder) ? DownloadFolder : string.Empty,
        };

        if (dialog.ShowDialog() == true)
            DownloadFolder = dialog.FolderName;
    }

    [RelayCommand]
    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(DownloadFolder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // OpenFolder below reports the problem.
        }

        if (!ShellService.OpenFolder(DownloadFolder))
            _shell.ShowToast("Couldn't open the download folder.", ToastKind.Error);
    }
}
