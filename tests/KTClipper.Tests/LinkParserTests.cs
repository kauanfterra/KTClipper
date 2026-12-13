using KTClipper.Core.Links;

namespace KTClipper.Tests;

public class LinkParserTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?t=42", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("  https://m.youtube.com/watch?v=dQw4w9WgXcQ&list=PL123  ", "dQw4w9WgXcQ")]
    [InlineData("youtube.com/watch?feature=share&v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://music.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ?si=abc", "dQw4w9WgXcQ")]
    public void Parse_ValidLinks_ReturnsId(string input, string expectedId)
    {
        var result = LinkParser.Parse(input);

        Assert.True(result.IsValid);
        Assert.Equal(expectedId, result.VideoId);
        Assert.Null(result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("hello")]
    [InlineData("https://vimeo.com/123")]
    [InlineData("https://www.youtube.com/watch?v=tooShort")]
    [InlineData("ftp://youtube.com/watch?v=dQw4w9WgXcQ")]
    public void Parse_Invalid_ReturnsErrorWithoutThrowing(string? input)
    {
        var result = LinkParser.Parse(input);

        Assert.False(result.IsValid);
        Assert.Null(result.VideoId);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Theory]
    [InlineData("https://www.youtube.com/playlist?list=PL123")]
    [InlineData("https://www.youtube.com/@somechannel")]
    [InlineData("https://www.youtube.com/channel/UC123")]
    [InlineData("https://www.youtube.com/watch?list=PL123")]
    public void Parse_PlaylistOrChannel_ExplainsWhy(string input)
    {
        Assert.Equal(LinkParser.PlaylistOrChannelError, LinkParser.Parse(input).Error);
    }
}
