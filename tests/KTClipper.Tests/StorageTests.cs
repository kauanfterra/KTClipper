using KTClipper.Core.Media;
using KTClipper.Core.Storage;

namespace KTClipper.Tests;

public class StorageTests
{
    private static HistoryEntry Entry(string file, int minutesAgo = 0) => new(
        "dQw4w9WgXcQ", "Title " + file, "Author", file, MediaKind.VideoMp4,
        DateTimeOffset.UtcNow.AddMinutes(-minutesAgo), "https://example.com/t.jpg");

    [Fact]
    public async Task Load_MissingFile_ReturnsFallback()
    {
        using var temp = new TempFolder();
        var store = new JsonStore<AppSettings>(temp.File("settings.json"), () => new AppSettings { MaxConcurrent = 2 });

        var loaded = await store.LoadAsync();

        Assert.Equal(2, loaded.MaxConcurrent);
    }

    [Fact]
    public async Task Load_CorruptJson_ReturnsFallback()
    {
        using var temp = new TempFolder();
        File.WriteAllText(temp.File("settings.json"), "{not json");
        var store = new JsonStore<AppSettings>(temp.File("settings.json"), () => new AppSettings());

        var loaded = await store.LoadAsync();

        Assert.Equal(3, loaded.MaxConcurrent);
    }

    [Fact]
    public async Task SaveThenLoad_RoundTrips()
    {
        using var temp = new TempFolder();
        var store = new JsonStore<AppSettings>(temp.File("sub/settings.json"), () => new AppSettings());
        var settings = new AppSettings { DownloadFolder = "D:\\Videos", MaxConcurrent = 4, Theme = AppTheme.Light, NotifyOnComplete = false };

        await store.SaveAsync(settings);
        var loaded = await store.LoadAsync();

        Assert.Equal(settings, loaded);
        Assert.False(File.Exists(temp.File("sub/settings.json.tmp")));
    }

    [Theory]
    [InlineData(9, 5)]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(4, 4)]
    public void Settings_MaxConcurrent_IsClamped(int stored, int expected) =>
        Assert.Equal(expected, new AppSettings { MaxConcurrent = stored }.Normalize().MaxConcurrent);

    [Fact]
    public void Settings_EmptyFolder_FallsBackToDefault() =>
        Assert.Equal(AppSettings.DefaultDownloadFolder, new AppSettings { DownloadFolder = " " }.Normalize().DownloadFolder);

    [Fact]
    public async Task SettingsService_Update_SavesAndRaisesChanged()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        var service = new SettingsService(paths);
        AppSettings? raised = null;
        service.Changed += s => raised = s;

        await service.UpdateAsync(s => s with { MaxConcurrent = 7 });

        Assert.Equal(5, service.Current.MaxConcurrent);
        Assert.Equal(5, raised?.MaxConcurrent);

        var reloaded = new SettingsService(paths);
        await reloaded.LoadAsync();
        Assert.Equal(5, reloaded.Current.MaxConcurrent);
    }

    [Fact]
    public async Task History_Add_NewestFirst_AndPersists()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        var store = new HistoryStore(paths);

        await store.AddAsync(Entry("a.mp4", minutesAgo: 5));
        await store.AddAsync(Entry("b.mp4"));

        var reloaded = await new HistoryStore(paths).LoadAsync();
        Assert.Equal(new[] { "b.mp4", "a.mp4" }, reloaded.Select(e => e.FilePath).ToArray());
    }

    [Fact]
    public async Task History_Remove_ByFilePath()
    {
        using var temp = new TempFolder();
        var store = new HistoryStore(new AppPaths(temp.Path));
        await store.AddAsync(Entry("a.mp4"));
        await store.AddAsync(Entry("b.mp4"));

        await store.RemoveAsync("a.mp4");

        Assert.Equal(new[] { "b.mp4" }, (await store.LoadAsync()).Select(e => e.FilePath).ToArray());
    }

    [Fact]
    public async Task History_CorruptFile_StartsEmpty()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        File.WriteAllText(paths.HistoryFile, "[{\"oops\"");

        Assert.Empty(await new HistoryStore(paths).LoadAsync());
    }
}
