using System.Windows;
using KTClipper.Core.Storage;

namespace KTClipper.Themes;

/// <summary>
/// Swaps the color dictionary at runtime. Every brush in the app is a DynamicResource,
/// so the whole UI recolors instantly.
/// </summary>
public static class ThemeManager
{
    // App.xaml keeps the color dictionary as the first merged dictionary.
    private const int ColorsIndex = 0;

    public static void Apply(AppTheme theme)
    {
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var colors = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/KTClipper;component/Themes/Colors.{theme}.xaml", UriKind.Absolute),
        };

        if (dictionaries.Count > ColorsIndex)
            dictionaries[ColorsIndex] = colors;
        else
            dictionaries.Insert(ColorsIndex, colors);
    }
}
