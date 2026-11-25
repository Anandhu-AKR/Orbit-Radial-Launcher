using System.ComponentModel;
using System.Windows;

namespace Orbit.App.Views;

/// <summary>A disposable WPF overlay. Each open creates a new window.</summary>
public class OverlayWindow : Window
{
    private bool _closing;

    internal bool IsDismissed { get; private set; }
    internal bool IsCompletingAction { get; private set; }
    internal OverlaySession? Session { get; set; }
    internal event EventHandler? ActionCompleted;
    protected CancellationToken SessionToken => Session?.Token ?? CancellationToken.None;
    protected bool CanInteract => !_closing && !IsDismissed;
    protected bool DismissOnDeactivation { get; init; }

    internal bool Dismiss()
    {
        Dispatcher.VerifyAccess();
        if (!CanInteract)
            return false;

        _closing = true;
        Close();
        return IsDismissed;
    }

    protected async Task ExecuteAfterDismissalAsync(Func<CancellationToken, Task> execute)
    {
        if (!CanInteract || IsCompletingAction || SessionToken.IsCancellationRequested)
            return;

        IsCompletingAction = true;
        try
        {
            if (Dismiss() && !SessionToken.IsCancellationRequested)
                await execute(SessionToken);
        }
        finally
        {
            IsCompletingAction = false;
            ActionCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (DismissOnDeactivation)
            Dismiss();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
        if (e.Cancel)
            _closing = false;
    }

    protected override void OnClosed(EventArgs e)
    {
        IsDismissed = true;
        base.OnClosed(e);
    }
}
