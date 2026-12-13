using CommunityToolkit.Mvvm.ComponentModel;

namespace KTClipper.ViewModels;

public enum ToastKind
{
    Info,
    Success,
    Error,
}

/// <summary>What pages can ask of the main window.</summary>
public interface IShell
{
    void ShowToast(string message, ToastKind kind = ToastKind.Info);
    void Navigate(string page);
}

/// <summary>A page in the sidebar.</summary>
public interface IPage
{
    /// <summary>Called every time the user opens the page.</summary>
    void OnNavigatedTo();
}

public static class Pages
{
    public const string Download = "Download";
    public const string Queue = "Queue";
    public const string History = "History";
    public const string Settings = "Settings";
}

public sealed partial class ToastViewModel : ObservableObject
{
    public ToastViewModel(string message, ToastKind kind)
    {
        Message = message;
        Kind = kind;
    }

    public string Message { get; }
    public ToastKind Kind { get; }

    public string Glyph => Kind switch
    {
        ToastKind.Success => "", // CheckMark
        ToastKind.Error => "",   // Error badge
        _ => "",                 // Info
    };
}

/// <summary>An in-window confirmation dialog.</summary>
public sealed partial class DialogViewModel : ObservableObject
{
    private readonly TaskCompletionSource<bool> _result = new();

    public DialogViewModel(string title, string message, string confirmText, string cancelText)
    {
        Title = title;
        Message = message;
        ConfirmText = confirmText;
        CancelText = cancelText;
    }

    public string Title { get; }
    public string Message { get; }
    public string ConfirmText { get; }
    public string CancelText { get; }

    public Task<bool> Result => _result.Task;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Confirm() => _result.TrySetResult(true);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Cancel() => _result.TrySetResult(false);
}
