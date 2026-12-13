using System.Text.Json;
using System.Text.Json.Serialization;

namespace KTClipper.Core.Storage;

/// <summary>
/// Reads and writes one JSON file. A missing or corrupted file never crashes the app:
/// loading falls back to a default value. Saving is atomic (write temp file, then replace).
/// </summary>
public sealed class JsonStore<T>
{
    internal static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;
    private readonly Func<T> _fallback;

    public JsonStore(string path, Func<T> fallback)
    {
        _path = path;
        _fallback = fallback;
    }

    public async Task<T> LoadAsync(CancellationToken ct = default)
    {
        if (!File.Exists(_path))
            return _fallback();

        try
        {
            await using var stream = File.OpenRead(_path);
            return await JsonSerializer.DeserializeAsync<T>(stream, Options, ct) ?? _fallback();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return _fallback();
        }
    }

    public async Task SaveAsync(T value, CancellationToken ct = default)
    {
        var folder = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        var temp = _path + ".tmp";
        await using (var stream = File.Create(temp))
        {
            await JsonSerializer.SerializeAsync(stream, value, Options, ct);
        }

        File.Move(temp, _path, overwrite: true);
    }
}
