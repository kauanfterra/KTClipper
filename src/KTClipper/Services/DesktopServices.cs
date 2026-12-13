using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;

namespace KTClipper.Services;

public interface IClipboardService
{
    string? GetText();
}

/// <summary>Reads the clipboard; returns null instead of throwing when another app has it locked.</summary>
public sealed class WpfClipboardService : IClipboardService
{
    public string? GetText()
    {
        try
        {
            return Clipboard.ContainsText() ? Clipboard.GetText() : null;
        }
        catch (COMException)
        {
            return null;
        }
        catch (ExternalException)
        {
            return null;
        }
    }
}

/// <summary>Opens files and folders with Windows Explorer.</summary>
public static class ShellService
{
    /// <returns>false if Windows couldn't open it.</returns>
    public static bool OpenFile(string path) => Start(new ProcessStartInfo(path) { UseShellExecute = true });

    public static bool ShowInFolder(string path) =>
        File.Exists(path)
            ? Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true })
            : OpenFolder(Path.GetDirectoryName(path) ?? path);

    public static bool OpenFolder(string folder)
    {
        if (!Directory.Exists(folder))
            return false;
        return Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private static bool Start(ProcessStartInfo info)
    {
        try
        {
            using var _ = Process.Start(info);
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            return false;
        }
    }
}
