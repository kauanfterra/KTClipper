using KTClipper.Core.Downloads;
using YoutubeExplode;
using YoutubeExplode.Common;
using YoutubeExplode.Converter;
using YoutubeExplode.Exceptions;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.Streams;

namespace KTClipper.Core.Media;

/// <summary>Talks to YouTube through YoutubeExplode: previews and downloads.</summary>
public sealed class YoutubeService : IMediaDownloader
{
    private readonly YoutubeClient _client;
    private readonly FfmpegLocator _ffmpeg;

    public YoutubeService(FfmpegLocator ffmpeg, HttpClient? http = null)
    {
        _ffmpeg = ffmpeg;
        _client = http is null ? new YoutubeClient() : new YoutubeClient(http);
    }

    public async Task<VideoPreview> GetPreviewAsync(string videoId, CancellationToken ct)
    {
        return await TranslateErrors(async () =>
        {
            var id = ParseId(videoId);
            var videoTask = _client.Videos.GetAsync(id, ct).AsTask();
            var manifestTask = _client.Videos.Streams.GetManifestAsync(id, ct).AsTask();
            await Task.WhenAll(videoTask, manifestTask);

            var video = videoTask.Result;
            var manifest = manifestTask.Result;

            var qualities = manifest.GetVideoOnlyStreams()
                .Concat<IVideoStreamInfo>(manifest.GetMuxedStreams())
                .OrderByDescending(s => s.VideoQuality.MaxHeight)
                .ThenByDescending(s => s.VideoQuality.Framerate)
                .Select(s => s.VideoQuality.Label)
                .Distinct()
                .ToList();

            var thumbnail = video.Thumbnails.Count > 0
                ? video.Thumbnails.GetWithHighestResolution().Url
                : $"https://i.ytimg.com/vi/{videoId}/hqdefault.jpg";

            return new VideoPreview(
                videoId,
                video.Title,
                video.Author.ChannelTitle,
                video.Duration,
                thumbnail,
                qualities);
        });
    }

    public async Task DownloadAsync(DownloadRequest request, string outputPath, IProgress<DownloadProgress> progress, CancellationToken ct)
    {
        var ffmpegPath = _ffmpeg.Find() ?? throw new FfmpegMissingException();

        await TranslateErrors(async () =>
        {
            var manifest = await _client.Videos.Streams.GetManifestAsync(ParseId(request.VideoId), ct);
            var streams = SelectStreams(manifest, request.Kind, request.QualityLabel);
            var totalBytes = streams.Sum(s => s.Size.Bytes);

            var conversion = new ConversionRequestBuilder(outputPath)
                .SetContainer(request.Kind == MediaKind.AudioMp3 ? Container.Mp3 : Container.Mp4)
                .SetPreset(ConversionPreset.UltraFast)
                .SetFFmpegPath(ffmpegPath)
                .Build();

            var adapter = new InlineProgress(fraction => progress.Report(new DownloadProgress(fraction, totalBytes)));
            await _client.Videos.DownloadAsync(streams, conversion, adapter, ct);
            return true;
        });
    }

    /// <summary>
    /// Picks the streams to download. For MP4, prefers H.264 in MP4 so FFmpeg can copy
    /// instead of re-encoding (much faster), and AAC audio for the same reason.
    /// </summary>
    internal static IReadOnlyList<IStreamInfo> SelectStreams(StreamManifest manifest, MediaKind kind, string? qualityLabel)
    {
        var audio = manifest.GetAudioOnlyStreams().ToList();

        if (kind == MediaKind.AudioMp3)
        {
            var bestAudio = audio.OrderByDescending(s => s.Bitrate.BitsPerSecond).FirstOrDefault()
                ?? throw new MediaUnavailableException(MediaMessages.Unavailable);
            return [bestAudio];
        }

        var videoOnly = manifest.GetVideoOnlyStreams().ToList();
        if (videoOnly.Count == 0)
        {
            // Rare: only combined streams exist.
            var muxed = manifest.GetMuxedStreams()
                .OrderByDescending(s => s.VideoQuality.MaxHeight)
                .FirstOrDefault() ?? throw new MediaUnavailableException(MediaMessages.Unavailable);
            return [muxed];
        }

        var candidates = videoOnly.Where(s => s.VideoQuality.Label == qualityLabel).ToList();
        if (candidates.Count == 0)
            candidates = videoOnly; // quality no longer offered: take the best available

        var video = candidates
            .OrderByDescending(s => s.VideoQuality.MaxHeight)
            .ThenByDescending(s => s.VideoQuality.Framerate)
            .ThenByDescending(s => IsMp4(s.Container))
            .ThenByDescending(s => s.VideoCodec.StartsWith("avc1", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(s => s.Bitrate.BitsPerSecond)
            .First();

        var bestAudioForMp4 = audio
            .OrderByDescending(s => IsMp4(s.Container))
            .ThenByDescending(s => s.Bitrate.BitsPerSecond)
            .FirstOrDefault();

        return bestAudioForMp4 is null ? [video] : [video, bestAudioForMp4];
    }

    private static async Task<T> TranslateErrors<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (VideoUnplayableException ex)
        {
            throw new MediaUnavailableException(MediaMessages.Unavailable, ex);
        }
        catch (RequestLimitExceededException ex)
        {
            throw new MediaUnavailableException(MediaMessages.RateLimited, ex);
        }
    }

    private static VideoId ParseId(string videoId) =>
        VideoId.TryParse(videoId) ?? throw new MediaUnavailableException(MediaMessages.Unavailable);

    private static bool IsMp4(Container container) =>
        string.Equals(container.Name, "mp4", StringComparison.OrdinalIgnoreCase);

    /// <summary>IProgress that reports on the calling thread (Progress&lt;T&gt; would post twice).</summary>
    private sealed class InlineProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
