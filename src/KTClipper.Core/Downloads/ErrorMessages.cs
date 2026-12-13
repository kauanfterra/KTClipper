using System.Net.Sockets;
using KTClipper.Core.Media;

namespace KTClipper.Core.Downloads;

/// <summary>Turns exceptions into short messages a user can act on.</summary>
public static class ErrorMessages
{
    public const string Connection = "Connection lost. Check your internet and try Retry.";
    public const string FolderNotWritable = "Can't write to the download folder. Pick another one in Settings.";
    public const string Canceled = "Download canceled.";
    public const string FfmpegMissing = "FFmpeg is missing. Install it from the Download page or Settings.";
    public const string DiskFull = "Not enough disk space to save this file.";

    public static string ToFriendly(Exception ex)
    {
        // Unwrap the single real cause of aggregate/wrapper exceptions.
        while (ex is AggregateException { InnerExceptions.Count: 1 } agg)
            ex = agg.InnerExceptions[0];

        return ex switch
        {
            MediaUnavailableException => ex.Message,
            FfmpegMissingException => FfmpegMissing,
            UnauthorizedAccessException or DirectoryNotFoundException => FolderNotWritable,
            HttpRequestException or SocketException => Connection,
            IOException { InnerException: SocketException } => Connection,
            IOException io when IsDiskFull(io) => DiskFull,
            // Timeouts surface as TaskCanceledException without the user canceling.
            TaskCanceledException { InnerException: TimeoutException } => Connection,
            OperationCanceledException => Canceled,
            _ => $"Something went wrong: {ex.Message}",
        };
    }

    // ERROR_DISK_FULL (0x70) and ERROR_HANDLE_DISK_FULL (0x27) as HRESULTs.
    private static bool IsDiskFull(IOException io) =>
        (io.HResult & 0xFFFF) is 0x70 or 0x27;
}
