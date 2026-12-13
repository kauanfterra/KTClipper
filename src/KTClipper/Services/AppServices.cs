using KTClipper.Core.Downloads;
using KTClipper.Core.Media;
using KTClipper.Core.Storage;

namespace KTClipper.Services;

/// <summary>Composition root: creates every service once. Must be created on the UI thread.</summary>
public sealed class AppServices
{
    private AppServices(AppPaths paths)
    {
        Paths = paths;
        Http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("KTClipper/1.0 (+https://github.com/kauanfterra/KTClipper)");

        Settings = new SettingsService(paths);
        History = new HistoryStore(paths);
        Ffmpeg = new FfmpegLocator(paths);
        FfmpegInstaller = new FfmpegInstaller(Ffmpeg, Http);
        Youtube = new YoutubeService(Ffmpeg);
        Queue = new DownloadQueue(Youtube, () => Settings.Current.MaxConcurrent);
        Clipboard = new WpfClipboardService();
    }

    public AppPaths Paths { get; }
    public HttpClient Http { get; }
    public SettingsService Settings { get; }
    public HistoryStore History { get; }
    public FfmpegLocator Ffmpeg { get; }
    public FfmpegInstaller FfmpegInstaller { get; }
    public YoutubeService Youtube { get; }
    public DownloadQueue Queue { get; }
    public IClipboardService Clipboard { get; }

    public static AppServices Create() => new(AppPaths.Default);
}
