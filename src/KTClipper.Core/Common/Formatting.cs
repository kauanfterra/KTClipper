using System.Globalization;

namespace KTClipper.Core.Common;

/// <summary>Human-friendly text for sizes, speeds and times shown in the UI.</summary>
public static class Formatting
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public static string Size(double bytes)
    {
        if (bytes < 0 || double.IsNaN(bytes))
            bytes = 0;

        var unit = 0;
        while (bytes >= 1024 && unit < Units.Length - 1)
        {
            bytes /= 1024;
            unit++;
        }

        return unit == 0
            ? $"{bytes.ToString("0", Culture)} {Units[unit]}"
            : $"{bytes.ToString("0.0", Culture)} {Units[unit]}";
    }

    public static string Speed(double bytesPerSecond) => $"{Size(bytesPerSecond)}/s";

    /// <summary>12:34 or 1:02:03.</summary>
    public static string Duration(TimeSpan? duration)
    {
        if (duration is not { } d || d < TimeSpan.Zero)
            return "Live";

        return d.TotalHours >= 1
            ? $"{(int)d.TotalHours}:{d.Minutes:00}:{d.Seconds:00}"
            : $"{d.Minutes}:{d.Seconds:00}";
    }

    /// <summary>"0:35 left", "about 3 min left".</summary>
    public static string Eta(TimeSpan eta)
    {
        if (eta < TimeSpan.Zero)
            eta = TimeSpan.Zero;

        return eta.TotalMinutes < 10
            ? $"{(int)eta.TotalMinutes}:{eta.Seconds:00} left"
            : $"about {(int)Math.Round(eta.TotalMinutes)} min left";
    }

    public static string RelativeDate(DateTimeOffset when, DateTimeOffset now)
    {
        var diff = now - when;
        if (diff < TimeSpan.FromMinutes(1)) return "just now";
        if (diff < TimeSpan.FromHours(1)) return $"{(int)diff.TotalMinutes} min ago";
        if (when.LocalDateTime.Date == now.LocalDateTime.Date) return $"today, {when.LocalDateTime.ToString("HH:mm", Culture)}";
        if (when.LocalDateTime.Date == now.LocalDateTime.Date.AddDays(-1)) return $"yesterday, {when.LocalDateTime.ToString("HH:mm", Culture)}";
        return when.LocalDateTime.ToString("MMM d, yyyy", Culture);
    }
}
