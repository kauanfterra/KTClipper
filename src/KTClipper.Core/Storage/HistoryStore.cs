using KTClipper.Core.Media;

namespace KTClipper.Core.Storage;

public sealed record HistoryEntry(
    string VideoId,
    string Title,
    string Author,
    string FilePath,
    MediaKind Kind,
    DateTimeOffset CompletedAt,
    string ThumbnailUrl);

/// <summary>Remembers finished downloads, newest first.</summary>
public sealed class HistoryStore
{
    public const int MaxEntries = 500;

    private readonly JsonStore<List<HistoryEntry>> _store;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<HistoryEntry>? _entries;

    public HistoryStore(AppPaths paths)
    {
        _store = new JsonStore<List<HistoryEntry>>(paths.HistoryFile, () => []);
    }

    public async Task<IReadOnlyList<HistoryEntry>> LoadAsync()
    {
        await _lock.WaitAsync();
        try
        {
            return (await EnsureLoadedAsync()).ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task AddAsync(HistoryEntry entry) => MutateAsync(list =>
    {
        list.RemoveAll(e => string.Equals(e.FilePath, entry.FilePath, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, entry);
        if (list.Count > MaxEntries)
            list.RemoveRange(MaxEntries, list.Count - MaxEntries);
    });

    public Task RemoveAsync(string filePath) => MutateAsync(list =>
        list.RemoveAll(e => string.Equals(e.FilePath, filePath, StringComparison.OrdinalIgnoreCase)));

    public Task ClearAsync() => MutateAsync(list => list.Clear());

    private async Task MutateAsync(Action<List<HistoryEntry>> change)
    {
        await _lock.WaitAsync();
        try
        {
            var list = await EnsureLoadedAsync();
            change(list);
            await _store.SaveAsync(list);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<List<HistoryEntry>> EnsureLoadedAsync()
    {
        if (_entries is null)
        {
            var loaded = await _store.LoadAsync();
            _entries = loaded
                .Where(e => e is not null && !string.IsNullOrWhiteSpace(e.FilePath))
                .OrderByDescending(e => e.CompletedAt)
                .ToList();
        }
        return _entries;
    }
}
