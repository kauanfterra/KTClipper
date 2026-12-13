using System.Net.Sockets;
using KTClipper.Core.Common;
using KTClipper.Core.Downloads;
using KTClipper.Core.Media;
using KTClipper.Core.Storage;

namespace KTClipper.Tests;

public class ErrorMessagesTests
{
    [Fact]
    public void UnauthorizedAccess_PointsToSettings() =>
        Assert.Equal(ErrorMessages.FolderNotWritable, ErrorMessages.ToFriendly(new UnauthorizedAccessException()));

    [Fact]
    public void DirectoryNotFound_PointsToSettings() =>
        Assert.Equal(ErrorMessages.FolderNotWritable, ErrorMessages.ToFriendly(new DirectoryNotFoundException()));

    [Fact]
    public void Network_IsConnectionMessage()
    {
        Assert.Equal(ErrorMessages.Connection, ErrorMessages.ToFriendly(new HttpRequestException()));
        Assert.Equal(ErrorMessages.Connection, ErrorMessages.ToFriendly(new IOException("x", new SocketException())));
        Assert.Equal(ErrorMessages.Connection, ErrorMessages.ToFriendly(new TaskCanceledException("t", new TimeoutException())));
    }

    [Fact]
    public void Unavailable_KeepsItsMessage() =>
        Assert.Equal(MediaMessages.Unavailable,
            ErrorMessages.ToFriendly(new MediaUnavailableException(MediaMessages.Unavailable)));

    [Fact]
    public void Aggregate_IsUnwrapped() =>
        Assert.Equal(ErrorMessages.FfmpegMissing, ErrorMessages.ToFriendly(new AggregateException(new FfmpegMissingException())));

    [Fact]
    public void Unknown_ShowsDetails() =>
        Assert.Equal("Something went wrong: boom", ErrorMessages.ToFriendly(new InvalidOperationException("boom")));
}

public class FfmpegLocatorTests
{
    [Fact]
    public void FindsExeInDataFolder()
    {
        using var temp = new TempFolder();
        var paths = new AppPaths(temp.Path);
        var locator = new FfmpegLocator(paths, () => null, appFolder: Path.Combine(temp.Path, "app"));
        Directory.CreateDirectory(paths.FfmpegFolder);
        File.WriteAllText(locator.InstallPath, "");

        Assert.Equal(locator.InstallPath, locator.Find());
    }

    [Fact]
    public void FindsExeOnPath()
    {
        using var temp = new TempFolder();
        var bin = Path.Combine(temp.Path, "bin");
        Directory.CreateDirectory(bin);
        File.WriteAllText(Path.Combine(bin, FfmpegLocator.ExecutableName), "");
        var locator = new FfmpegLocator(new AppPaths(temp.File("data")), () => "/nowhere" + Path.PathSeparator + bin, temp.File("app"));

        Assert.Equal(Path.Combine(bin, FfmpegLocator.ExecutableName), locator.Find());
    }

    [Fact]
    public void ReturnsNull_WhenAbsent()
    {
        using var temp = new TempFolder();
        var locator = new FfmpegLocator(new AppPaths(temp.Path), () => null, temp.File("app"));

        Assert.Null(locator.Find());
    }
}

public class FormattingTests
{
    [Theory]
    [InlineData(500, "500 B")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(2.5 * 1024 * 1024, "2.5 MB")]
    public void Size(double bytes, string expected) => Assert.Equal(expected, Formatting.Size(bytes));

    [Fact]
    public void Duration()
    {
        Assert.Equal("3:07", Formatting.Duration(TimeSpan.FromSeconds(187)));
        Assert.Equal("1:02:03", Formatting.Duration(new TimeSpan(1, 2, 3)));
        Assert.Equal("Live", Formatting.Duration(null));
    }

    [Fact]
    public void Eta()
    {
        Assert.Equal("0:35 left", Formatting.Eta(TimeSpan.FromSeconds(35)));
        Assert.Equal("about 25 min left", Formatting.Eta(TimeSpan.FromMinutes(25)));
    }
}
