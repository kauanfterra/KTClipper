using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KTClipper.Core.Downloads;
using KTClipper.Core.Media;

namespace KTClipper.ViewModels;

/// <summary>FFmpeg status and one-click install, shared by the Download and Settings pages.</summary>
public sealed partial class FfmpegSetupViewModel : ObservableObject
{
    private readonly FfmpegLocator _locator;
    private readonly FfmpegInstaller _installer;
    private readonly IShell _shell;

    public FfmpegSetupViewModel(FfmpegLocator locator, FfmpegInstaller installer, IShell shell)
    {
        _locator = locator;
        _installer = installer;
        _shell = shell;
        Refresh();
    }

    /// <summary>Raised after a successful install.</summary>
    public event Action? Installed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private string? _path;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
    private bool _isInstalling;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string? _error;

    public bool IsInstalled => Path is not null;

    public string StatusText => Path is null
        ? "Not installed. KTClipper needs it to save videos and convert audio."
        : $"Found at {Path}";

    public void Refresh()
    {
        Path = _locator.Find();
        OnPropertyChanged(nameof(IsInstalled));
    }

    private bool CanInstall() => !IsInstalling;

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        IsInstalling = true;
        Error = null;
        Progress = 0;
        try
        {
            await _installer.InstallAsync(new Progress<double>(v => Progress = v), CancellationToken.None);
            Refresh();
            _shell.ShowToast("FFmpeg installed", ToastKind.Success);
            Installed?.Invoke();
        }
        catch (Exception ex)
        {
            Error = $"Couldn't install FFmpeg. {ErrorMessages.ToFriendly(ex)}";
        }
        finally
        {
            IsInstalling = false;
        }
    }
}
