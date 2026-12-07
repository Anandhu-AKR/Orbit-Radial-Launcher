using System.Windows.Threading;
using Orbit.Core.Models;

namespace Orbit.App.Views;

internal sealed class OverlaySession : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new();

    internal OverlaySession()
    {
        Token = _lifetime.Token;
    }

    internal Guid Id { get; } = Guid.NewGuid();
    internal CancellationToken Token { get; }
    internal WindowTarget Target { get; set; }
    internal bool CanUseOriginalTarget { get; set; } = true;
    internal WindowTarget InputTarget => CanUseOriginalTarget ? Target : default;
    internal OverlayWindow? Window { get; set; }
    internal TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Action? FollowUp { get; set; }

    public void Dispose() => _lifetime.Dispose();
    internal void Cancel() => _lifetime.Cancel();
}

internal sealed class OverlayCoordinator
{
    private readonly Dispatcher _dispatcher;
    private readonly Func<bool>? _escapeHeld;
    private OverlaySession? _active;
    private bool _stopping;
    internal OverlayWindow? ActiveWindow => _active?.Window;
    internal OverlaySession? CurrentSession => _active;

    internal OverlayCoordinator(Dispatcher dispatcher, Func<bool>? escapeHeld = null)
    {
        _dispatcher = dispatcher;
        _escapeHeld = escapeHeld;
    }

    internal async Task OpenAsync(Func<OverlaySession, Task<OverlayWindow?>> createWindow)
    {
        _dispatcher.VerifyAccess();
        if (_stopping || _active != null)
            return;

        var session = new OverlaySession();
        _active = session;
        var escapeTimer = WatchOpeningEscape(session);
        try
        {
            var window = await createWindow(session);
            escapeTimer?.Stop();
            if (window == null || session.Token.IsCancellationRequested)
            {
                window?.Dismiss();
                Release(session);
                return;
            }

            session.Window = window;
            window.Session = session;
            window.Closed += OnClosed;
            window.ActionCompleted += OnActionCompleted;

            void OnClosed(object? sender, EventArgs e)
            {
                window.Closed -= OnClosed;
                if (!window.IsCompletingAction)
                {
                    window.ActionCompleted -= OnActionCompleted;
                    Release(session);
                }
            }

            void OnActionCompleted(object? sender, EventArgs e)
            {
                if (window.IsDismissed)
                {
                    window.ActionCompleted -= OnActionCompleted;
                    Release(session);
                }
            }

            window.Show();
        }
        catch (OperationCanceledException) when (session.Token.IsCancellationRequested)
        {
            Release(session);
        }
        catch
        {
            session.Window?.Dismiss();
            Release(session);
            throw;
        }
        finally
        {
            escapeTimer?.Stop();
        }
    }

    private DispatcherTimer? WatchOpeningEscape(OverlaySession session)
    {
        if (_escapeHeld == null)
            return null;

        bool held = _escapeHeld();
        var timer = new DispatcherTimer(DispatcherPriority.Input, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(25)
        };
        timer.Tick += (_, _) =>
        {
            if (session.Token.IsCancellationRequested)
            {
                timer.Stop();
                return;
            }

            bool pressed = _escapeHeld();
            if (!held && pressed)
            {
                session.Cancel();
                timer.Stop();
            }
            held = pressed;
        };
        timer.Start();
        return timer;
    }

    internal Task Shutdown()
    {
        _dispatcher.VerifyAccess();
        _stopping = true;
        return CancelActive();
    }

    internal bool QueueFollowUp(OverlaySession session, Action open)
    {
        _dispatcher.VerifyAccess();
        if (_stopping || !ReferenceEquals(_active, session) || session.Token.IsCancellationRequested ||
            session.Window is not { IsDismissed: true, IsCompletingAction: true } || session.FollowUp != null)
            return false;
        session.FollowUp = open;
        return true;
    }

    internal Task CancelActive()
    {
        _dispatcher.VerifyAccess();
        var session = _active;
        if (session == null)
            return Task.CompletedTask;

        session.Cancel();
        session.Window?.Dismiss();
        return session.Completion.Task;
    }

    private void Release(OverlaySession session)
    {
        if (!ReferenceEquals(_active, session))
            return;

        var followUp = !_stopping && !session.Token.IsCancellationRequested ? session.FollowUp : null;
        _active = null;
        if (!session.Token.IsCancellationRequested)
            session.Cancel();
        session.Dispose();
        session.Completion.TrySetResult();
        if (followUp != null)
            followUp();
        else if (!_stopping)
            _dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                () => Orbit.Windows.SystemActions.WindowManager.TrimWorkingSet());
    }
}
