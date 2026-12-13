using KTClipper.Core.Files;

namespace KTClipper.Tests;

public class FileNameHelperTests
{
    [Fact]
    public void Sanitize_RemovesInvalidChars() =>
        Assert.Equal("AC DC - Live", FileNameHelper.Sanitize("AC/DC - Live?"));

    [Fact]
    public void Sanitize_CollapsesSpacesAndTrailingDots() =>
        Assert.Equal("My video", FileNameHelper.Sanitize("  My   video...  "));

    [Theory]
    [InlineData("???")]
    [InlineData("")]
    [InlineData(null)]
    public void Sanitize_NothingLeft_ReturnsFallback(string? title) =>
        Assert.Equal(FileNameHelper.Fallback, FileNameHelper.Sanitize(title));

    [Fact]
    public void Sanitize_TruncatesLongTitles() =>
        Assert.True(FileNameHelper.Sanitize(new string('a', 300)).Length <= FileNameHelper.MaxLength);

    [Fact]
    public void Sanitize_ReservedWindowsName_GetsSuffix() =>
        Assert.Equal("CON_", FileNameHelper.Sanitize("CON"));

    [Fact]
    public void GetUniquePath_FreeName_IsUnchanged()
    {
        using var temp = new TempFolder();
        Assert.Equal(temp.File("x.mp4"), FileNameHelper.GetUniquePath(temp.Path, "x", ".mp4"));
    }

    [Fact]
    public void GetUniquePath_AddsSuffixWhenFileExists()
    {
        using var temp = new TempFolder();
        File.WriteAllText(temp.File("x.mp4"), "");
        Assert.Equal(temp.File("x (1).mp4"), FileNameHelper.GetUniquePath(temp.Path, "x", ".mp4"));

        File.WriteAllText(temp.File("x (1).mp4"), "");
        Assert.Equal(temp.File("x (2).mp4"), FileNameHelper.GetUniquePath(temp.Path, "x", "mp4"));
    }

    [Fact]
    public void GetUniquePath_SkipsReservedPaths()
    {
        using var temp = new TempFolder();
        var reserved = new HashSet<string> { temp.File("x.mp4") };
        Assert.Equal(temp.File("x (1).mp4"), FileNameHelper.GetUniquePath(temp.Path, "x", ".mp4", reserved.Contains));
    }
}
