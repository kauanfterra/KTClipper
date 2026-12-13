using KTClipper.Core.Common;

namespace KTClipper.Core.Downloads;

/// <summary>One entry in the queue. The UI binds straight to it.</summary>
public sealed class DownloadItem : ObservableBase
{
    private DownloadStatus _status = DownloadStatus.Queued;
    private double _progress;
    private double? _bytesPerSecond;
    private TimeSpan? _eta;
    private string? _outputPath;
    private string? _error;

    internal DownloadItem(DownloadRequest request)
    {
        Request = request;
    }

    public DownloadRequest Request { get; }

    public DownloadStatus Status
    {
        get => _status;
        internal set
        {
            if (!Set(ref _status, value)) return;
            OnPropertyChanged(nameof(IsActive));
            OnPropertyChanged(nameof(CanCancel));
            OnPropertyChanged(nameof(CanRetry));
            OnPropertyChanged(nameof(IsCompleted));
            OnPropertyChanged(nameof(IsFailed));
            OnPropertyChanged(nameof(DetailText));
        }
    }

    /// <summary>0 to 1.</summary>
    public double Progress
    {
        get => _progress;
        internal set
        {
            if (Set(ref _progress, Math.Clamp(value, 0, 1)))
            {
                OnPropertyChanged(nameof(ProgressPercent));
                OnPropertyChanged(nameof(DetailText));
            }
        }
    }

    public int ProgressPercent => (int)Math.Round(Progress * 100);

    public double? BytesPerSecond
    {
        get => _bytesPerSecond;
        internal set { if (Set(ref _bytesPerSecond, value)) OnPropertyChanged(nameof(DetailText)); }
    }

    public TimeSpan? Eta
    {
        get => _eta;
        internal set { if (Set(ref _eta, value)) OnPropertyChanged(nameof(DetailText)); }
    }

    public string? OutputPath
    {
        get => _outputPath;
        internal set => Set(ref _outputPath, value);
    }

    public string? Error
    {
        get => _error;
        internal set { if (Set(ref _error, value)) OnPropertyChanged(nameof(DetailText)); }
    }

    public bool IsActive => Status is DownloadStatus.Queued or DownloadStatus.Downloading;
    public bool CanCancel => IsActive;
    public bool CanRetry => Status is DownloadStatus.Failed or DownloadStatus.Canceled;
    public bool IsCompleted => Status == DownloadStatus.Completed;
    public bool IsFailed => Status == DownloadStatus.Failed;

    /// <summary>The small grey line under the title: "42%, 2.4 MB/s, 0:35 left".</summary>
    public string DetailText => Status switch
    {
        DownloadStatus.Queued => "Waiting in line…",
        DownloadStatus.Downloading => BuildDownloadingText(),
        DownloadStatus.Completed => "Done",
        DownloadStatus.Failed => Error ?? "Failed",
        DownloadStatus.Canceled => "Canceled",
        _ => string.Empty,
    };

    private string BuildDownloadingText()
    {
        var parts = new List<string> { $"{ProgressPercent}%" };
        if (BytesPerSecond is double speed && speed > 0)
            parts.Add(Formatting.Speed(speed));
        if (Eta is { } eta)
            parts.Add(Formatting.Eta(eta));
        return string.Join(", ", parts);
    }

    internal void ResetForRetry()
    {
        Error = null;
        Progress = 0;
        BytesPerSecond = null;
        Eta = null;
        OutputPath = null;
        Status = DownloadStatus.Queued;
    }
}
