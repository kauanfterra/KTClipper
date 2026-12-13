using KTClipper.Core.Media;

namespace KTClipper.Core.Downloads;

public sealed record DownloadRequest(
    string VideoId,
    string Title,
    string Author,
    string ThumbnailUrl,
    MediaKind Kind,
    string? QualityLabel,
    string DestinationFolder);

/// <param name="Fraction">0 to 1.</param>
/// <param name="TotalBytes">Total size being downloaded, when known (used for speed and time left).</param>
public readonly record struct DownloadProgress(double Fraction, long? TotalBytes);

/// <summary>Something that can save a video to disk. Implemented by YoutubeService; faked in tests.</summary>
public interface IMediaDownloader
{
    Task DownloadAsync(DownloadRequest request, string outputPath, IProgress<DownloadProgress> progress, CancellationToken ct);
}

public enum DownloadStatus
{
    Queued,
    Downloading,
    Completed,
    Failed,
    Canceled,
}
