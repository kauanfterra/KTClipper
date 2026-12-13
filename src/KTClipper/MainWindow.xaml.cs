using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using KTClipper.ViewModels;

namespace KTClipper;

public partial class MainWindow : Window
{
    private bool _closeConfirmed;
    private bool _quitting;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => UseRoundedCorners();
        StateChanged += (_, _) => OnWindowStateChanged();
        DataContextChanged += OnDataContextChanged;
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    // ===== Title bar buttons =====

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnWindowStateChanged()
    {
        var maximized = WindowState == WindowState.Maximized;
        // A borderless maximized window hangs off the screen by the resize border; pad it back in.
        Root.Margin = maximized ? new Thickness(7) : new Thickness(0);
        MaximizeButton.Content = maximized ? "" : "";
        MaximizeButton.ToolTip = maximized ? "Restore" : "Maximize";
    }

    // ===== Quit while downloading =====

    protected override async void OnClosing(CancelEventArgs e)
    {
        if (_closeConfirmed || ViewModel is not { } vm || vm.ActiveDownloads == 0)
        {
            base.OnClosing(e);
            return;
        }

        e.Cancel = true;
        if (vm.Dialog is not null || _quitting)
            return; // already asking, or already shutting down

        var quit = await vm.ConfirmAsync(
            "Quit KTClipper?",
            vm.ActiveDownloads == 1
                ? "A download is still running. If you quit now, its unfinished file is deleted."
                : $"{vm.ActiveDownloads} downloads are still running. If you quit now, their unfinished files are deleted.",
            "Quit",
            "Keep downloading");

        if (!quit)
            return;

        _quitting = true;
        await vm.Queue.CancelAllAsync(TimeSpan.FromSeconds(3));
        _closeConfirmed = true;
        Close();
    }

    // ===== Page change fade =====

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is MainViewModel oldVm)
            oldVm.PropertyChanged -= OnViewModelPropertyChanged;
        if (e.NewValue is MainViewModel newVm)
            newVm.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.CurrentPage) || !SystemParameters.ClientAreaAnimation)
            return;

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        PageHost.BeginAnimation(OpacityProperty, fade);
    }

    // ===== Windows 11 rounded corners and shadow for the borderless window =====

    private void UseRoundedCorners()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            return;

        var hwnd = new WindowInteropHelper(this).Handle;
        var preference = DwmWindowCornerPreference.Round;
        _ = DwmSetWindowAttribute(hwnd, DwmWindowAttributeCornerPreference, ref preference, sizeof(int));
    }

    private const int DwmWindowAttributeCornerPreference = 33;

    private enum DwmWindowCornerPreference
    {
        Default = 0,
        DoNotRound = 1,
        Round = 2,
        RoundSmall = 3,
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref DwmWindowCornerPreference value, int size);
}
