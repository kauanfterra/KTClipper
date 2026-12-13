namespace KTClipper.Core.Storage;

/// <summary>Where KTClipper keeps its own files (settings, history, FFmpeg).</summary>
public sealed class AppPaths
{
    public AppPaths(string root)
    {
        Root = root;
    }

    public static AppPaths Default { get; } = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KTClipper"));

    public string Root { get; }
    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string HistoryFile => Path.Combine(Root, "history.json");
    public string FfmpegFolder => Path.Combine(Root, "ffmpeg");
}
