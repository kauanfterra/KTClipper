using System.IO.Compression;
using KTClipper.Core.Storage;

namespace KTClipper.Core.Media;

/// <summary>Finds ffmpeg next to the app, in KTClipper's data folder, or on the PATH.</summary>
public sealed class FfmpegLocator
{
    private readonly AppPaths _paths;
    private readonly Func<string?> _getPathVariable;
    private readonly string _appFolder;

    public FfmpegLocator(AppPaths paths, Func<string?>? getPathVariable = null, string? appFolder = null)
    {
        _paths = paths;
        _getPathVariable = getPathVariable ?? (() => Environment.GetEnvironmentVariable("PATH"));
        _appFolder = appFolder ?? AppContext.BaseDirectory;
    }

    public static string ExecutableName => OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";

    /// <summary>Where the installer puts ffmpeg.</summary>
    public string InstallPath => Path.Combine(_paths.FfmpegFolder, ExecutableName);

    public string? Find()
    {
        var candidates = new List<string>
        {
            Path.Combine(_appFolder, ExecutableName),
            InstallPath,
        };

        var pathVariable = _getPathVariable();
        if (!string.IsNullOrWhiteSpace(pathVariable))
        {
            candidates.AddRange(pathVariable
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(dir => SafeCombine(dir.Trim('"'), ExecutableName))
                .OfType<string>());
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    private static string? SafeCombine(string folder, string file)
    {
        try { return Path.Combine(folder, file); }
        catch (ArgumentException) { return null; }
    }
}

/// <summary>Downloads a Windows FFmpeg build and extracts ffmpeg.exe into KTClipper's data folder.</summary>
public sealed class FfmpegInstaller
{
    /// <summary>Official "essentials" release build linked from ffmpeg.org (about 100 MB).</summary>
    public const string DownloadUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

    private readonly FfmpegLocator _locator;
    private readonly HttpClient _http;

    public FfmpegInstaller(FfmpegLocator locator, HttpClient http)
    {
        _locator = locator;
        _http = http;
    }

    /// <returns>Full path of the installed ffmpeg.exe.</returns>
    public async Task<string> InstallAsync(IProgress<double>? progress, CancellationToken ct)
    {
        var target = _locator.InstallPath;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        var zipPath = Path.Combine(Path.GetTempPath(), $"ktclipper-ffmpeg-{Guid.NewGuid():N}.zip");
        try
        {
            using (var response = await _http.GetAsync(DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength;

                await using var source = await response.Content.ReadAsStreamAsync(ct);
                await using var file = File.Create(zipPath);

                var buffer = new byte[81920];
                long readTotal = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), ct);
                    readTotal += read;
                    if (total is long size && size > 0)
                        progress?.Report(Math.Min(0.95, (double)readTotal / size * 0.95));
                }
            }

            using (var archive = ZipFile.OpenRead(zipPath))
            {
                var entry = archive.Entries.FirstOrDefault(e =>
                    e.Name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException("The FFmpeg download didn't contain ffmpeg.exe.");

                var temp = target + ".tmp";
                entry.ExtractToFile(temp, overwrite: true);
                File.Move(temp, target, overwrite: true);
            }

            progress?.Report(1);
            return target;
        }
        finally
        {
            try { File.Delete(zipPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
