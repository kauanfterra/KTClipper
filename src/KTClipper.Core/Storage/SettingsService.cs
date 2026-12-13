namespace KTClipper.Core.Storage;

/// <summary>Holds the current settings in memory and saves every change to disk.</summary>
public sealed class SettingsService
{
    private readonly JsonStore<AppSettings> _store;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    public SettingsService(AppPaths paths)
    {
        _store = new JsonStore<AppSettings>(paths.SettingsFile, () => new AppSettings());
    }

    public AppSettings Current { get; private set; } = new();

    public event Action<AppSettings>? Changed;

    public async Task LoadAsync()
    {
        Current = (await _store.LoadAsync()).Normalize();
        Changed?.Invoke(Current);
    }

    public async Task UpdateAsync(Func<AppSettings, AppSettings> change)
    {
        Current = change(Current).Normalize();
        Changed?.Invoke(Current);

        await _saveLock.WaitAsync();
        try
        {
            await _store.SaveAsync(Current);
        }
        finally
        {
            _saveLock.Release();
        }
    }
}
