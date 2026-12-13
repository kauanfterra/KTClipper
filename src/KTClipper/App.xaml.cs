using System.Windows;
using System.Windows.Threading;
using KTClipper.Services;
using KTClipper.Themes;
using KTClipper.ViewModels;

namespace KTClipper;

public partial class App : Application
{
    private MainViewModel? _main;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        var services = AppServices.Create();
        await services.Settings.LoadAsync();
        ThemeManager.Apply(services.Settings.Current.Theme);

        _main = new MainViewModel(services);
        var window = new MainWindow { DataContext = _main };
        MainWindow = window;
        window.Show();
        _main.Start();
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Keep the app alive and say what happened instead of crashing.
        if (_main is not null)
        {
            _main.ShowToast($"Something went wrong: {e.Exception.Message}", ToastKind.Error);
            e.Handled = true;
        }
    }
}
