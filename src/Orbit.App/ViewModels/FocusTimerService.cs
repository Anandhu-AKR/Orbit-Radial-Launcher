using System.Windows.Threading;
using Orbit.Core.Interfaces;

namespace Orbit.App.ViewModels;

public sealed class FocusTimerService
{
    private readonly INotificationService _notifications;
    private readonly DispatcherTimer _timer;
    private TimeSpan _remaining;
    private TimeSpan _total;
    private bool _running;
    private bool _paused;

    public event EventHandler? Tick;

    public bool IsRunning => _running;
    public bool IsPaused => _paused;
    public bool HasActiveTimer => _running || _paused;
    public TimeSpan Remaining => _remaining;
    public string FormattedRemaining => _remaining.TotalHours >= 1
        ? _remaining.ToString(@"h\:mm\:ss")
        : _remaining.ToString(@"mm\:ss");

    public FocusTimerService(Dispatcher dispatcher, INotificationService notifications)
    {
        _notifications = notifications;
        _timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += OnTick;
    }

    public void Start(TimeSpan duration)
    {
        _total = duration;
        _remaining = duration;
        _paused = false;
        _running = true;
        _timer.Start();
        Tick?.Invoke(this, EventArgs.Empty);
    }

    public void TogglePause()
    {
        if (!HasActiveTimer) return;
        if (_running)
        {
            _running = false;
            _paused = true;
            _timer.Stop();
        }
        else
        {
            _paused = false;
            _running = true;
            _timer.Start();
        }
        Tick?.Invoke(this, EventArgs.Empty);
    }

    public void Reset()
    {
        _timer.Stop();
        _running = false;
        _paused = false;
        _remaining = TimeSpan.Zero;
        _total = TimeSpan.Zero;
        Tick?.Invoke(this, EventArgs.Empty);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!_running) return;
        _remaining -= TimeSpan.FromSeconds(1);
        if (_remaining <= TimeSpan.Zero)
        {
            _timer.Stop();
            _running = false;
            _paused = false;
            _remaining = TimeSpan.Zero;
            Tick?.Invoke(this, EventArgs.Empty);
            _notifications.ShowSuccess(
                $"Completed {_total.TotalMinutes:0}-minute focus session!",
                "Orbit Focus Timer");
            return;
        }
        Tick?.Invoke(this, EventArgs.Empty);
    }
}
