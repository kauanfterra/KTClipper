using System.Collections.Concurrent;
using KTClipper.Core.Downloads;
using KTClipper.Core.Media;

namespace KTClipper.Tests;

public class DownloadQueueTests
{
    /// <summary>Downloader whose calls stay open until the test finishes or fails them.</summary>
    private sealed class FakeDownloader : IMediaDownloader
    {
        public ConcurrentDictionary<string, TaskCompletionSource> Calls { get; } = new();
        public Func<DownloadRequest, Exception?> FailWith { get; set; } = _ => null;

        public async Task DownloadAsync(DownloadRequest request, string outputPath, IProgress<DownloadProgress> progress, CancellationToken ct)
        {
            var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Calls[request.Title] = tcs;

            File.WriteAllText(outputPath, "partial");
            progress.Report(new DownloadProgress(0.5, 1000));

            if (FailWith(request) is { } ex)
                throw ex;

            using (ct.Register(() => tcs.TrySetCanceled(ct)))
                await tcs.Task;
        }

        public void Finish(string title) => Calls[title].TrySetResult();
    }

    private static DownloadRequest Request(string title, string folder) =>
        new("dQw4w9WgXcQ", title, "Author", "", MediaKind.VideoMp4, "720p", folder);

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task Enqueue_RespectsMaxConcurrent()
    {
        using var temp = new TempFolder();
        var fake = new FakeDownloader();
        var queue = new DownloadQueue(fake, () => 2);

        var items = Enumerable.Range(1, 4).Select(i => queue.Enqueue(Request($"v{i}", temp.Path))).ToList();
        await WaitUntil(() => fake.Calls.Count == 2);
        await Task.Delay(100);

        Assert.Equal(2, items.Count(i => i.Status == DownloadStatus.Downloading));
        Assert.Equal(2, items.Count(i => i.Status == DownloadStatus.Queued));
        Assert.Equal(4, queue.ActiveCount);
    }

    [Fact]
    public async Task Completed_StartsNextQueued()
    {
        using var temp = new TempFolder();
        var fake = new FakeDownloader();
        var queue = new DownloadQueue(fake, () => 1);
        DownloadItem? completed = null;
        queue.ItemCompleted += i => completed = i;

        var first = queue.Enqueue(Request("first", temp.Path));
        var second = queue.Enqueue(Request("second", temp.Path));
        await WaitUntil(() => fake.Calls.ContainsKey("first"));

        fake.Finish("first");
        await WaitUntil(() => fake.Calls.ContainsKey("second"));

        Assert.Equal(DownloadStatus.Completed, first.Status);
        Assert.Equal(1, first.Progress);
        Assert.Same(first, completed);
        Assert.Equal(DownloadStatus.Downloading, second.Status);
    }

    [Fact]
    public async Task Cancel_SetsCanceled_AndDeletesPartialFile()
    {
        using var temp = new TempFolder();
        var fake = new FakeDownloader();
        var queue = new DownloadQueue(fake, () => 1);

        var item = queue.Enqueue(Request("clip", temp.Path));
        await WaitUntil(() => fake.Calls.ContainsKey("clip"));
        Assert.True(File.Exists(item.OutputPath));

        queue.Cancel(item);
        await WaitUntil(() => item.Status == DownloadStatus.Canceled);

        Assert.False(File.Exists(item.OutputPath));
        Assert.True(item.CanRetry);
    }

    [Fact]
    public async Task Cancel_QueuedItem_NeverStarts()
    {
        using var temp = new TempFolder();
        var fake = new FakeDownloader();
        var queue = new DownloadQueue(fake, () => 1);

        queue.Enqueue(Request("running", temp.Path));
        var waiting = queue.Enqueue(Request("waiting", temp.Path));
        queue.Cancel(waiting);

        await WaitUntil(() => fake.Calls.ContainsKey("running"));
        fake.Finish("running");
        await Task.Delay(150);

        Assert.Equal(DownloadStatus.Canceled, waiting.Status);
        Assert.False(fake.Calls.ContainsKey("waiting"));
    }

    [Fact]
    public async Task ConnectionError_SetsFailed_WithFriendlyMessage_AndDeletesPartialFile()
    {
        using var temp = new TempFolder();
        var fake = new FakeDownloader { FailWith = _ => new HttpRequestException("socket closed") };
        var queue = new DownloadQueue(fake, () => 1);
        DownloadItem? failed = null;
        queue.ItemFailed += i => failed = i;

        var item = queue.Enqueue(Request("clip", temp.Path));
        await WaitUntil(() => item.Status == DownloadStatus.Failed);

        Assert.Equal(ErrorMessages.Connection, item.Error);
        Assert.Equal(ErrorMessages.Connection, item.DetailText);
        Assert.False(File.Exists(item.OutputPath));
        Assert.Same(item, failed);
    }

    [Fact]
    public async Task Retry_FailedItem_RunsAgain()
    {
        using var temp = new TempFolder();
        var fail = true;
        var fake = new FakeDownloader { FailWith = _ => fail ? new HttpRequestException() : null };
        var queue = new DownloadQueue(fake, () => 1);

        var item = queue.Enqueue(Request("clip", temp.Path));
        await WaitUntil(() => item.Status == DownloadStatus.Failed);

        fail = false;
        queue.Retry(item);
        await WaitUntil(() => item.Status == DownloadStatus.Downloading);
        fake.Finish("clip");
        await WaitUntil(() => item.Status == DownloadStatus.Completed);

        Assert.Null(item.Error);
    }

    [Fact]
    public async Task SameVideoTwice_GetsDifferentFiles()
    {
        using var temp = new TempFolder();
        File.WriteAllText(temp.File("clip.mp4"), "already here");
        var fake = new FakeDownloader();
        var queue = new DownloadQueue(fake, () => 2);

        var a = queue.Enqueue(Request("clip", temp.Path));
        var b = queue.Enqueue(Request("clip", temp.Path));
        await WaitUntil(() => a.OutputPath is not null && b.OutputPath is not null);

        Assert.NotEqual(a.OutputPath, b.OutputPath);
        Assert.DoesNotContain(temp.File("clip.mp4"), new[] { a.OutputPath, b.OutputPath });
        Assert.Equal("already here", File.ReadAllText(temp.File("clip.mp4")));
    }

    [Fact]
    public async Task MissingDestinationFolder_IsCreated()
    {
        using var temp = new TempFolder();
        var folder = Path.Combine(temp.Path, "deleted", "later");
        var fake = new FakeDownloader();
        var queue = new DownloadQueue(fake, () => 1);

        var item = queue.Enqueue(Request("clip", folder));
        await WaitUntil(() => fake.Calls.ContainsKey("clip"));

        Assert.True(Directory.Exists(folder));
        Assert.Equal(DownloadStatus.Downloading, item.Status);
    }

    [Fact]
    public async Task ClearFinished_KeepsActiveItems()
    {
        using var temp = new TempFolder();
        var fake = new FakeDownloader();
        var queue = new DownloadQueue(fake, () => 1);

        var done = queue.Enqueue(Request("done", temp.Path));
        await WaitUntil(() => fake.Calls.ContainsKey("done"));
        fake.Finish("done");
        await WaitUntil(() => done.IsCompleted);
        var active = queue.Enqueue(Request("active", temp.Path));

        queue.ClearFinished();

        Assert.Equal(new[] { active }, queue.Items.ToArray());
    }
}
