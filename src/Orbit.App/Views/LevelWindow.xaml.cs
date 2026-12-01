using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Radial.Rendering;
using Point = System.Windows.Point;

namespace Orbit.App.Views;

public partial class LevelWindow : OverlayWindow
{
    private readonly ISystemLevel _level;
    private readonly bool _audio;
    private readonly WheelNotches _wheel = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(160) };
    private readonly CancellationTokenSource _closed = new();
    private readonly CancellationToken _token;
    private LevelDevice? _device;
    private bool _writingView;
    private bool _busy;
    private double? _pending;
    private DateTime _nextRead;

    internal LevelWindow(string title, ISystemLevel level, bool audio, int step)
    {
        _level = level;
        _audio = audio;
        step = Math.Clamp(step, 1, 25);
        _token = _closed.Token;
        InitializeComponent();
        Title = $"Orbit {title}";
        Heading.Text = title;
        Mute.Visibility = audio ? Visibility.Visible : Visibility.Collapsed;
        Slider.SmallChange = step;
        Slider.LargeChange = Math.Min(step * 2, 100);
        Knob.MouseLeave += (_, _) => _wheel.Reset();
        Track.Data = RadialGeometry.CreateSectorGeometry(new Point(82, 82), 69, 73, 225, 495);
        SetAvailable(false);
        Loaded += async (_, _) => await DiscoverAsync();
        _timer.Tick += Tick;
    }

    private async Task DiscoverAsync()
    {
        if (_busy) return;
        _busy = true;
        _pending = null;
        _device = null;
        SetAvailable(false);
        Status.Text = _audio ? "Finding active audio devices…" : "Checking hardware brightness support…";
        try
        {
            var devices = await _level.DiscoverAsync(_token);
            if (_token.IsCancellationRequested) return;
            Devices.ItemsSource = devices;
            Devices.SelectedIndex = devices.Count == 0 ? -1 : 0;
            if (_device == null)
            {
                Status.Text = _audio ? "No active audio device is available." : "No connected monitor reports hardware brightness support.";
                return;
            }
            await ReadAsync(_device);
        }
        catch (OperationCanceledException) when (_token.IsCancellationRequested) { }
        catch (Exception e) when (e is COMException or InvalidOperationException)
        {
            ShowFailure(e);
        }
        finally
        {
            _busy = false;
            if (!_token.IsCancellationRequested) _timer.Start();
        }
    }

    private void DeviceChanged(object sender, SelectionChangedEventArgs e)
    {
        _wheel.Reset();
        _pending = null;
        _device = Devices.SelectedItem as LevelDevice;
        _nextRead = DateTime.MinValue;
        SetAvailable(false);
    }

    private async void Tick(object? sender, EventArgs e)
    {
        if (_busy || _device is not { } requested || _token.IsCancellationRequested) return;
        if (_pending == null && DateTime.UtcNow < _nextRead) return;
        _busy = true;
        try
        {
            if (_pending is { } value)
            {
                _pending = null;
                await _level.SetAsync(requested.Id, value, _token);
            }
            if (_pending == null) await ReadAsync(requested);
        }
        catch (OperationCanceledException) when (_token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is COMException or InvalidOperationException) { ShowFailure(ex); }
        finally { _busy = false; }
    }

    private async Task ReadAsync(LevelDevice device)
    {
        var value = await _level.ReadAsync(device.Id, _token);
        if (_token.IsCancellationRequested || device != _device || _pending != null) return;
        _writingView = true;
        Slider.Value = value.Percent;
        Draw(value.Percent);
        _writingView = false;
        Mute.Content = value.Muted == true ? "Unmute" : "Mute";
        Status.Text = value.Muted == true ? "Audio is muted" : "";
        SetAvailable(true);
        _nextRead = DateTime.UtcNow.AddMilliseconds(_audio ? 450 : 2000);
    }

    private void ShowFailure(Exception ex)
    {
        if (_token.IsCancellationRequested) return;
        _device = null;
        _pending = null;
        SetAvailable(false);
        Status.Text = ex is COMException ? (_audio ? "Windows could not access the audio device. Select Refresh to retry." :
            "Windows could not access display brightness. Select Refresh to retry.") : ex.Message;
    }

    private void SetAvailable(bool available)
    {
        Slider.IsEnabled = Presets.IsEnabled = Knob.IsEnabled = Mute.IsEnabled = available;
        if (!available) { Reading.Text = "—"; Arc.Data = null; }
    }

    private void Draw(double value)
    {
        Reading.Text = $"{Math.Round(value)}%";
        Arc.Data = value > 0 ? RadialGeometry.CreateSectorGeometry(new Point(82, 82), 68, 74, 225, 225 + value * 2.7) : null;
    }

    private void LevelChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_writingView || _device == null) return;
        _pending = e.NewValue;
        Status.Text = $"Applying {Math.Round(e.NewValue)}%…";
    }

    private void DialDown(object sender, MouseButtonEventArgs e)
    {
        Knob.CaptureMouse();
        ApplyAngle(e.GetPosition(Knob));
    }
    private void DialMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (Knob.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) ApplyAngle(e.GetPosition(Knob));
    }
    private void DialUp(object sender, MouseButtonEventArgs e) => Knob.ReleaseMouseCapture();
    private void DialWheel(object sender, MouseWheelEventArgs e)
    {
        if (!Slider.IsEnabled) return;
        Slider.Value += _wheel.Add(e.Delta);
        e.Handled = true;
    }
    private void ApplyAngle(Point point)
    {
        var angle = (Math.Atan2(point.Y - 82, point.X - 82) * 180 / Math.PI + 585) % 360;
        Slider.Value = angle <= 270 ? angle / 2.7 : angle < 315 ? 100 : 0;
    }
    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string value } && int.TryParse(value, out var percent)) Slider.Value = percent;
    }
    private async void Mute_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _device is not { } device || _pending != null) return;
        _busy = true;
        try
        {
            await _level.ToggleMuteAsync(device.Id, _token);
            await ReadAsync(device);
        }
        catch (OperationCanceledException) when (_token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is COMException or InvalidOperationException) { ShowFailure(ex); }
        finally { _busy = false; }
    }
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await DiscoverAsync();
    private void Close_Click(object sender, RoutedEventArgs e) => Dismiss();
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Dismiss(); }
        base.OnPreviewKeyDown(e);
    }
    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _timer.Tick -= Tick;
        _closed.Cancel();
        _closed.Dispose();
        base.OnClosed(e);
    }
}
