using System.Text.RegularExpressions;

namespace KTClipper.Core.Links;

/// <summary>Result of reading a pasted link.</summary>
public sealed record LinkParseResult(bool IsValid, string? VideoId, string? Error)
{
    public static LinkParseResult Valid(string videoId) => new(true, videoId, null);
    public static LinkParseResult Invalid(string error) => new(false, null, error);
}

/// <summary>
/// Extracts a YouTube video id from the many URL shapes people paste
/// (watch, youtu.be, shorts, embed, live, mobile and music hosts).
/// </summary>
public static partial class LinkParser
{
    public const string EmptyError = "Paste a YouTube video link to get started.";
    public const string NotYoutubeError = "This doesn't look like a YouTube video link.";
    public const string PlaylistOrChannelError = "That's a playlist or channel link. Paste a link to a single video.";

    private static readonly string[] IdPathPrefixes = ["shorts", "embed", "live", "v", "e"];
    private static readonly string[] ChannelPathPrefixes = ["channel", "c", "user"];

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex VideoIdRegex();

    public static LinkParseResult Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return LinkParseResult.Invalid(EmptyError);

        var trimmed = text.Trim();
        if (!trimmed.Contains("://", StringComparison.Ordinal))
            trimmed = "https://" + trimmed;

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return LinkParseResult.Invalid(NotYoutubeError);

        var host = NormalizeHost(uri.Host);
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var query = ParseQuery(uri.Query);

        string? id = null;

        if (host == "youtu.be")
        {
            id = segments.FirstOrDefault();
        }
        else if (host is "youtube.com" or "youtube-nocookie.com")
        {
            if (segments.Length == 0)
                return LinkParseResult.Invalid(NotYoutubeError);

            var first = segments[0];

            if (first.Equals("watch", StringComparison.OrdinalIgnoreCase))
                id = query.GetValueOrDefault("v");
            else if (segments.Length >= 2 && IdPathPrefixes.Contains(first, StringComparer.OrdinalIgnoreCase))
                id = segments[1];
            else if (first.Equals("playlist", StringComparison.OrdinalIgnoreCase) ||
                     first.StartsWith('@') ||
                     ChannelPathPrefixes.Contains(first, StringComparer.OrdinalIgnoreCase))
                return LinkParseResult.Invalid(PlaylistOrChannelError);

            if (id is null && query.ContainsKey("list"))
                return LinkParseResult.Invalid(PlaylistOrChannelError);
        }
        else
        {
            return LinkParseResult.Invalid(NotYoutubeError);
        }

        return id is not null && VideoIdRegex().IsMatch(id)
            ? LinkParseResult.Valid(id)
            : LinkParseResult.Invalid(NotYoutubeError);
    }

    public static string ToWatchUrl(string videoId) => $"https://www.youtube.com/watch?v={videoId}";

    private static string NormalizeHost(string host)
    {
        host = host.ToLowerInvariant();
        foreach (var prefix in new[] { "www.", "m.", "music." })
        {
            if (host.StartsWith(prefix, StringComparison.Ordinal))
                return host[prefix.Length..];
        }
        return host;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0]);
            var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
            result.TryAdd(key, value);
        }
        return result;
    }
}
