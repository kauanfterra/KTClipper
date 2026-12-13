using System.Collections.ObjectModel;
using System.ComponentModel;
using KTClipper.Core.Common;
using KTClipper.Core.Files;
using KTClipper.Core.Media;

namespace KTClipper.Core.Downloads;

/// <summary>
/// Runs downloads with a limit on how many go at once, and supports cancel and retry.
/// Call its public members from one thread (the UI thread in the app). When created on the
/// UI thread, all item updates also arrive on the UI thread, so the UI can bind directly.
/// </summary>
public sealed class DownloadQueue : ObservableBase
{
    private readonly IMediaDownloader _downloader;
    private readonly Func<int> _maxConcurrent;
    private readonly TimeProvider _time;

    private readonly object _gate = new();
    private readonly LinkedList<DownloadItem> _pending = new();
    private readonly Dictionary<DownloadItem, CancellationTokenSource> _running = [];
    private readonly Dictionary<DownloadItem, Task> _tasks = [];
    private readonly HashSet<string> _reservedPaths = new(StringComparer.OrdinalIgnoreCase);

    public DownloadQueue(IMediaDownloader downloader, Func<int> maxConcurrent, TimeProvider? time = null)
    {
        _downloader = downloader;
        _maxConcurrent = maxConcurrent;
        _time = time ?? TimeProvider.System;
    }

    public ObservableCollection<DownloadItem> Items { get; } = [];

    public event Action<DownloadItem>? ItemCompleted;
    public event Action<DownloadItem>? ItemFailed;

    /// <summary>Queued + downloading.</summary>
    public int ActiveCount => Items.Count(i => i.IsActive);

    /// <summary>Average progress of active items (0 to 1), for the taskbar.</summary>
    public double OverallProgress
    {
        get
        {
            var active = Items.Where(i => i.IsActive).ToList();
            return active.Count == 0 ? 0 : active.Average(i => i.Progress);
        }
    }

    public DownloadItem Enqueue(DownloadRequest request)
    {
        var item = new DownloadItem(request);
        item.PropertyChanged += OnItemPropertyChanged;
        Items.Add(item);
        lock (_gate)
            _pending.AddLast(item);

        RaiseAggregates();
        Pump();
        return item;
    }

    public void Cancel(DownloadItem item)
    {
        CancellationTokenSource? cts;
        lock (_gate)
        {
            _running.TryGetValue(item, out cts);
            if (cts is null)
                _pending.Remove(item);
        }

        if (cts is not null)
        {
            try { cts.Cancel(); }
            catch (ObjectDisposedException) { /* finished at the same moment */ }
        }
        else if (item.Status == DownloadStatus.Queued)
        {
            item.Status = DownloadStatus.Canceled;
        }
    }

    public void Retry(DownloadItem item)
    {
        if (!item.CanRetry)
            return;

        item.ResetForRetry();
        lock (_gate)
            _pending.AddLast(item);
        Pump();
    }

    /// <summary>Removes finished, failed and canceled items from the list.</summary>
    public void ClearFinished()
    {
        foreach (var item in Items.Where(i => !i.IsActive).ToList())
        {
            item.PropertyChanged -= OnItemPropertyChanged;
            Items.Remove(item);
        }
        RaiseAggregates();
    }

    /// <summary>Cancels everything and waits (up to <paramref name="timeout"/>) for partial files to be cleaned up.</summary>
    public async Task CancelAllAsync(TimeSpan timeout)
    {
        foreach (var item in Items.Where(i => i.IsActive).ToList())
            Cancel(item);

        Task[] running;
        lock (_gate)
            running = [.. _tasks.Values];

        await Task.WhenAny(Task.WhenAll(running), Task.Delay(timeout));
    }

    /// <summary>Re-checks the concurrency limit (e.g. after the user changes it in Settings).</summary>
    public void Pump()
    {
        var toStart = new List<(DownloadItem Item, CancellationTokenSource Cts)>();
        lock (_gate)
        {
            var limit = Math.Max(1, _maxConcurrent());
            while (_running.Count < limit && _pending.First is { } node)
            {
                _pending.RemoveFirst();
                var item = node.Value;
                if (item.Status != DownloadStatus.Queued)
                    continue;

                var cts = new CancellationTokenSource();
                _running[item] = cts;
                toStart.Add((item, cts));
            }
        }

        foreach (var (item, cts) in toStart)
        {
            var task = RunAsync(item, cts);
            lock (_gate)
            {
                if (!task.IsCompleted)
                    _tasks[item] = task;
            }
        }
    }

    private async Task RunAsync(DownloadItem item, CancellationTokenSource cts)
    {
        // Let Enqueue/Pump return before any work happens.
        await Task.Yield();

        string? outputPath = null;
        try
        {
            var request = item.Request;
            Directory.CreateDirectory(request.DestinationFolder);

            lock (_gate)
            {
                outputPath = FileNameHelper.GetUniquePath(
                    request.DestinationFolder,
                    FileNameHelper.Sanitize(request.Title),
                    request.Kind.FileExtension(),
                    _reservedPaths.Contains);
                _reservedPaths.Add(outputPath);
            }

            item.OutputPath = outputPath;
            item.Status = DownloadStatus.Downloading;

            var tracker = new SpeedTracker(_time);
            var progress = new Progress<DownloadProgress>(p =>
            {
                if (item.Status != DownloadStatus.Downloading)
                    return;
                item.Progress = p.Fraction;
                var (speed, eta) = tracker.Update(p.Fraction, p.TotalBytes);
                item.BytesPerSecond = speed;
                item.Eta = eta;
            });

            await _downloader.DownloadAsync(request, outputPath, progress, cts.Token);
            cts.Token.ThrowIfCancellationRequested();

            item.BytesPerSecond = null;
            item.Eta = null;
            item.Status = DownloadStatus.Completed;
            item.Progress = 1;
            ItemCompleted?.Invoke(item);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            await DeletePartialFilesAsync(outputPath);
            item.BytesPerSecond = null;
            item.Eta = null;
            item.Status = DownloadStatus.Canceled;
        }
        catch (Exception ex)
        {
            await DeletePartialFilesAsync(outputPath);
            item.BytesPerSecond = null;
            item.Eta = null;
            item.Error = ErrorMessages.ToFriendly(ex);
            item.Status = DownloadStatus.Failed;
            ItemFailed?.Invoke(item);
        }
        finally
        {
            lock (_gate)
            {
                _running.Remove(item);
                _tasks.Remove(item);
                if (outputPath is not null)
                    _reservedPaths.Remove(outputPath);
            }
            cts.Dispose();
            Pump();
        }
    }

    /// <summary>Deletes the half-written output and any temp stream files next to it. Best effort.</summary>
    private static async Task DeletePartialFilesAsync(string? outputPath)
    {
        if (outputPath is null)
            return;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (File.Exists(outputPath))
                    File.Delete(outputPath);

                var folder = Path.GetDirectoryName(outputPath);
                if (folder is not null && Directory.Exists(folder))
                {
                    foreach (var temp in Directory.EnumerateFiles(folder, Path.GetFileName(outputPath) + ".stream-*.tmp"))
                        File.Delete(temp);
                }
                return;
            }
            catch (IOException)
            {
                // FFmpeg may still hold the file for a moment.
                await Task.Delay(200);
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }
        }
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DownloadItem.Status) or nameof(DownloadItem.Progress))
            RaiseAggregates();
    }

    private void RaiseAggregates()
    {
        OnPropertyChanged(nameof(ActiveCount));
        OnPropertyChanged(nameof(OverallProgress));
    }
}

/// <summary>Smoothed download speed and time left from progress samples.</summary>
internal sealed class SpeedTracker(TimeProvider time)
{
    private static readonly TimeSpan MinSampleInterval = TimeSpan.FromMilliseconds(500);

    private long? _lastTimestamp;
    private double _lastFraction;
    private double? _speed;

    public (double? BytesPerSecond, TimeSpan? Eta) Update(double fraction, long? totalBytes)
    {
        if (totalBytes is not long total || total <= 0)
            return (null, null);

        var now = time.GetTimestamp();
        if (_lastTimestamp is not long last)
        {
            _lastTimestamp = now;
            _lastFraction = fraction;
            return (null, null);
        }

        var elapsed = time.GetElapsedTime(last, now);
        if (elapsed >= MinSampleInterval)
        {
            var instant = (fraction - _lastFraction) * total / elapsed.TotalSeconds;
            if (instant >= 0)
                _speed = _speed is double s ? (s * 0.7) + (instant * 0.3) : instant;

            _lastTimestamp = now;
            _lastFraction = fraction;
        }

        TimeSpan? eta = _speed is double speed && speed > 1
            ? TimeSpan.FromSeconds(Math.Min((1 - fraction) * total / speed, TimeSpan.FromDays(1).TotalSeconds))
            : null;

        return (_speed, eta);
    }
}
