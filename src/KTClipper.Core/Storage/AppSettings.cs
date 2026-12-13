namespace KTClipper.Core.Storage;

public enum AppTheme
{
    Dark,
    Light,
}

public sealed record AppSettings
{
    public const int MinConcurrent = 1;
    public const int MaxConcurrentLimit = 5;

    public string DownloadFolder { get; init; } = DefaultDownloadFolder;
    public int MaxConcurrent { get; init; } = 3;
    public AppTheme Theme { get; init; } = AppTheme.Dark;
    public bool NotifyOnComplete { get; init; } = true;

    public static string DefaultDownloadFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "KTClipper");

    /// <summary>Fixes values that are out of range (e.g. a hand-edited settings file).</summary>
    public AppSettings Normalize() => this with
    {
        MaxConcurrent = Math.Clamp(MaxConcurrent, MinConcurrent, MaxConcurrentLimit),
        DownloadFolder = string.IsNullOrWhiteSpace(DownloadFolder) ? DefaultDownloadFolder : DownloadFolder,
        Theme = Enum.IsDefined(Theme) ? Theme : AppTheme.Dark,
    };
}
