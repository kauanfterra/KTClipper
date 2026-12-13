namespace KTClipper.Core.Media;

public enum MediaKind
{
    VideoMp4,
    AudioMp3,
}

public static class MediaKindExtensions
{
    public static string FileExtension(this MediaKind kind) => kind switch
    {
        MediaKind.AudioMp3 => ".mp3",
        _ => ".mp4",
    };
}

/// <summary>What the Download page shows after a link is pasted.</summary>
public sealed record VideoPreview(
    string VideoId,
    string Title,
    string Author,
    TimeSpan? Duration,
    string ThumbnailUrl,
    IReadOnlyList<string> VideoQualities);

public static class MediaMessages
{
    public const string Unavailable = "This video is unavailable (private, removed or region-locked).";
    public const string RateLimited = "YouTube is limiting requests right now. Wait a few minutes and try again.";
}

/// <summary>The video exists but can't be downloaded (private, removed, region-locked, paid...).</summary>
public sealed class MediaUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);

/// <summary>FFmpeg is needed to save the file but wasn't found.</summary>
public sealed class FfmpegMissingException()
    : Exception("FFmpeg is missing.");
