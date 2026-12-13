using System.Text;

namespace KTClipper.Core.Files;

/// <summary>Turns video titles into safe Windows file names and avoids overwriting files.</summary>
public static class FileNameHelper
{
    public const int MaxLength = 120;
    public const string Fallback = "video";

    // Windows-invalid characters, listed explicitly so behavior is the same on every OS.
    private static readonly HashSet<char> InvalidChars =
        [.. "\\/:*?\"<>|", .. Path.GetInvalidFileNameChars()];

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static string Sanitize(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return Fallback;

        var builder = new StringBuilder(title.Length);
        var lastWasSpace = false;
        foreach (var c in title)
        {
            var isSpace = char.IsWhiteSpace(c) || char.IsControl(c) || InvalidChars.Contains(c);
            if (isSpace)
            {
                if (!lastWasSpace && builder.Length > 0)
                    builder.Append(' ');
                lastWasSpace = true;
            }
            else
            {
                builder.Append(c);
                lastWasSpace = false;
            }
        }

        var name = builder.ToString().Trim().TrimEnd('.', ' ');
        if (name.Length > MaxLength)
            name = name[..MaxLength].TrimEnd('.', ' ');

        if (name.Length == 0)
            return Fallback;

        return ReservedNames.Contains(name) ? name + "_" : name;
    }

    /// <summary>
    /// Returns "folder/name.ext", or "folder/name (1).ext", "(2)"... when the path is already taken
    /// on disk or by <paramref name="isReserved"/> (downloads that haven't created their file yet).
    /// </summary>
    public static string GetUniquePath(string folder, string baseName, string extension, Func<string, bool>? isReserved = null)
    {
        if (!extension.StartsWith('.'))
            extension = "." + extension;

        bool Taken(string path) =>
            File.Exists(path) || (isReserved?.Invoke(path) ?? false);

        var candidate = Path.Combine(folder, baseName + extension);
        for (var i = 1; Taken(candidate); i++)
            candidate = Path.Combine(folder, $"{baseName} ({i}){extension}");

        return candidate;
    }
}
