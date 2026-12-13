using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KTClipper.Core.Downloads;
using KTClipper.Services;

namespace KTClipper.ViewModels;

public sealed partial class QueuePageViewModel : ObservableObject, IPage
{
    private readonly IShell _shell;

    public QueuePageViewModel(DownloadQueue queue, IShell shell)
    {
        Queue = queue;
        _shell = shell;
        Queue.Items.CollectionChanged += (_, _) => ClearFinishedCommand.NotifyCanExecuteChanged();
        Queue.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DownloadQueue.ActiveCount))
            {
                ClearFinishedCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(SummaryText));
            }
        };
    }

    public DownloadQueue Queue { get; }

    public string SummaryText => Queue.ActiveCount switch
    {
        0 => "Everything you've added here is done.",
        1 => "1 download in progress.",
        var n => $"{n} downloads in progress.",
    };

    public void OnNavigatedTo() => OnPropertyChanged(nameof(SummaryText));

    [RelayCommand]
    private void Cancel(DownloadItem? item)
    {
        if (item is not null)
            Queue.Cancel(item);
    }

    [RelayCommand]
    private void Retry(DownloadItem? item)
    {
        if (item is not null)
            Queue.Retry(item);
    }

    [RelayCommand]
    private void OpenFile(DownloadItem? item)
    {
        if (item?.OutputPath is { } path && !ShellService.OpenFile(path))
            _shell.ShowToast("Couldn't open the file. It may have been moved or deleted.", ToastKind.Error);
    }

    [RelayCommand]
    private void ShowInFolder(DownloadItem? item)
    {
        if (item?.OutputPath is { } path && !ShellService.ShowInFolder(path))
            _shell.ShowToast("Couldn't open the folder.", ToastKind.Error);
    }

    private bool CanClearFinished() => Queue.Items.Any(i => !i.IsActive);

    [RelayCommand(CanExecute = nameof(CanClearFinished))]
    private void ClearFinished() => Queue.ClearFinished();

    [RelayCommand]
    private void GoToDownload() => _shell.Navigate(Pages.Download);
}
