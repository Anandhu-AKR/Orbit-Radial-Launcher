using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Orbit.Actions.ActionRegistry;
using Orbit.App.Views;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Radial.Controls;
using Xunit;

namespace Orbit.App.Tests;

public class RadialLifecycleTests
{
    [Fact]
    public Task GlassSeparatesSectorTransparencyFromLegibleLabels() => OnSta(() =>
    {
        var dial = new RadialMenuControl();
        var menu = new RadialMenu { SectorCount = 8, Sectors = [new() { Label = "Applications", ActionId = "apps" }] };
        dial.SetMenu(menu);
        var canvas = Assert.IsType<Canvas>(dial.FindName("SectorsCanvas"));
        var segment = canvas.Children.OfType<System.Windows.Shapes.Path>().First();
        var label = canvas.Children.OfType<StackPanel>().First().Children.OfType<Border>().Single();
        var text = Assert.IsType<TextBlock>(label.Child);
        Assert.Equal(FontWeights.SemiBold, text.FontWeight);
        Assert.Equal(12d, text.FontSize);
        Assert.Equal("Applications", text.Text);
        var typeface = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
        Assert.True(typeface.TryGetGlyphTypeface(out var glyphs));
        Assert.Contains(glyphs.FamilyNames.Values, family => family.StartsWith("Inter Display", StringComparison.Ordinal));

        if (!SystemParameters.HighContrast)
        {
            var tint = Assert.IsType<LinearGradientBrush>(segment.Fill);
            Assert.True(tint.GradientStops[0].Color.A < tint.GradientStops[1].Color.A);
            Assert.True(tint.GradientStops[0].Color.A < 160);
            Assert.Equal(byte.MaxValue, ((SolidColorBrush)text.Foreground).Color.A);
            dial.ApplyGlass(new GlassPreferences { Opacity = 100 }, "");
            var opaque = Assert.IsType<LinearGradientBrush>(canvas.Children.OfType<System.Windows.Shapes.Path>().First().Fill);
            Assert.All(opaque.GradientStops, stop => Assert.Equal(byte.MaxValue, stop.Color.A));
        }
    });

    [Fact]
    public Task OuterRingUsesSeparateHitGeometryAndRemainsKeyboardAccessible() => OnSta(() =>
    {
        var dial = new RadialMenuControl();
        var menu = new RadialMenu { SectorCount = 4, Sectors = [new() { Label = "All Apps", ActionId = "picker" }] };
        var pinned = new RadialSector { Index = 0, Label = "Pinned", ActionId = "app" };
        dial.SetMenu(menu, outerSectors: [pinned]);
        var canvas = Assert.IsType<Canvas>(dial.FindName("SectorsCanvas"));
        var segments = canvas.Children.OfType<System.Windows.Shapes.Path>().ToArray();
        Assert.Equal(5, segments.Length);
        Assert.True(segments[4].Data.FillContains(new Point(200, 40)));
        Assert.False(segments[4].Data.FillContains(new Point(200, 114)));
        RadialSector? selection = null;
        dial.SectorSelected += (_, sector) => selection = sector;
        dial.MoveSelection(-1);
        dial.SelectHighlighted();
        Assert.Same(pinned, selection);
        dial.SetMenu(menu);
        Assert.Equal(4, canvas.Children.OfType<System.Windows.Shapes.Path>().Count());
    });

    [Theory]
    [InlineData(4, false, true)]
    [InlineData(6, true, false)]
    [InlineData(8, false, false)]
    [InlineData(12, false, false)]
    public Task WheelRotationMovesOnlyTheHoveredRingAndKeepsHitTestingAligned(int count, bool contextual, bool outer) => OnSta(() =>
    {
        var dial = new RadialMenuControl { AnimateRotation = false };
        var menu = new RadialMenu { SectorCount = count };
        for (var i = 0; i < count; i++)
            menu.Sectors.Add(new RadialSector { Index = i, Label = $"Action {i}", ActionId = $"action-{i}" });
        dial.SetMenu(menu, contextual, outer ? [new() { Label = "Pinned", ActionId = "pin" }] : null);
        var canvas = Assert.IsType<Canvas>(dial.FindName("SectorsCanvas"));
        var first = canvas.Children.OfType<System.Windows.Shapes.Path>().First();
        var label = canvas.Children.OfType<StackPanel>().First();
        var initial = AtAngle(100, 180d / count);

        Assert.Equal(0, dial.Hit(initial));
        Assert.False(dial.RotateWheel(new Point(200, 200), 120, 0));
        Assert.Equal(0, dial.Hit(initial));
        dial.RotateWheel(initial, 30, 20);
        dial.RotateWheel(initial, 30, 40);
        Assert.Equal(0, dial.Hit(initial));
        dial.RotateWheel(initial, 60, 60);

        Assert.Equal(1, dial.Hit(initial));
        Assert.Equal(0, dial.Hit(AtAngle(100, -180d / count)));
        Assert.Equal(-360d / count, Assert.IsType<RotateTransform>(first.RenderTransform).Angle);
        var labelMotion = label.RenderTransform.Value;
        Assert.NotEqual(0, labelMotion.OffsetX);
        Assert.Equal(1, labelMotion.M11, 8);
        Assert.Equal(0, labelMotion.M12, 8);
        if (outer)
        {
            var top = AtAngle(160, 0);
            var moved = AtAngle(160, -45);
            Assert.Equal(count, dial.Hit(top));
            Assert.Equal(-1, dial.Hit(moved));
            Assert.True(dial.RotateWheel(top, 120, 550));
            Assert.Equal(count, dial.Hit(moved));
            Assert.Equal(-1, dial.Hit(top));
            Assert.Equal(1, dial.Hit(initial));
            Assert.Equal(-360d / count, Assert.IsType<RotateTransform>(first.RenderTransform).Angle);
            dial.RotateWheel(moved, -120, 1050);
            Assert.Equal(count, dial.Hit(top));
        }

        dial.RotateWheel(initial, -120, 1550);
        Assert.Equal(0, dial.Hit(initial));
        dial.RotateWheel(initial, 240, 2050);
        Assert.Equal(1, dial.Hit(initial));
        dial.RotateWheel(initial, 120, 2400);
        Assert.Equal(2, dial.Hit(initial));
        dial.SetMenu(menu);
        Assert.Equal(0, dial.Hit(initial));

        static Point AtAngle(double radius, double degrees)
        {
            var radians = degrees * Math.PI / 180;
            return new Point(200 + radius * Math.Sin(radians), 200 - radius * Math.Cos(radians));
        }
    });

    [Fact]
    public Task AnimatedWheelRotationDropsTouchpadMomentumAndStopsWhenChoosing() => OnStaAsync(async () =>
    {
        var dial = new RadialMenuControl();
        var menu = new RadialMenu { SectorCount = 8 };
        for (var i = 0; i < menu.SectorCount; i++)
            menu.Sectors.Add(new RadialSector { Index = i, Label = $"Action {i}", ActionId = $"action-{i}" });
        dial.SetMenu(menu);
        var host = new Window { Content = dial, ShowActivated = false, Opacity = 0, ShowInTaskbar = false,
            Left = -20000, Top = -20000 };
        host.Show();

        try
        {
            var canvas = Assert.IsType<Canvas>(dial.FindName("SectorsCanvas"));
            var first = canvas.Children.OfType<System.Windows.Shapes.Path>().First();
            var rotation = Assert.IsType<RotateTransform>(first.RenderTransform);
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            var point = new Point(238, 108);
            for (var i = 0; i < 4; i++) dial.RotateWheel(point, 30, i * 20);
            if (!SystemParameters.ClientAreaAnimation)
            {
                Assert.Equal(-45, rotation.Angle);
                Assert.False(dial.IsRotating);
                return;
            }

            for (var i = 0; i < 8; i++) dial.RotateWheel(point, 120, 80 + i * 100);
            Assert.True(dial.IsRotating);
            while (rotation.Angle == 0 && elapsed.Elapsed < TimeSpan.FromMilliseconds(800))
                await Task.Delay(20);
            Assert.True(rotation.Angle is < 0 and > -45);

            while (dial.IsRotating && elapsed.Elapsed < TimeSpan.FromSeconds(4))
                await Task.Delay(20);

            Assert.False(dial.IsRotating);
            Assert.Equal(-45, rotation.Angle);
            Assert.True(elapsed.Elapsed >= TimeSpan.FromMilliseconds(350));

            dial.RotateWheel(point, 120, 1100);
            Assert.False(dial.IsRotating);
            Assert.Equal(-45, rotation.Angle);

            dial.RotateWheel(point, 240, 1600);
            Assert.True(dial.IsRotating);
            dial.SelectFirst();
            Assert.False(dial.IsRotating);
            var settled = rotation.Angle;
            await Task.Delay(500);
            Assert.Equal(settled, rotation.Angle);
        }
        finally { host.Close(); }
    });

    [Fact]
    public Task MouseNotchesAndKeyboardTurnsStayResponsiveAndIndependent() => OnStaAsync(async () =>
    {
        var dial = new RadialMenuControl();
        var firstSector = new RadialSector { Label = "Applications", ActionId = "apps" };
        var pin = new RadialSector { Label = "Pinned app", ActionId = "pin" };
        dial.SetMenu(new RadialMenu { SectorCount = 8, Sectors = [firstSector] }, outerSectors: [pin]);
        var host = new Window { Content = dial, ShowActivated = false, Opacity = 0, ShowInTaskbar = false,
            Left = -20000, Top = -20000 };
        host.Show();

        try
        {
            var canvas = Assert.IsType<Canvas>(dial.FindName("SectorsCanvas"));
            var paths = canvas.Children.OfType<System.Windows.Shapes.Path>().ToArray();
            var inner = Assert.IsType<RotateTransform>(paths[0].RenderTransform);
            var outer = Assert.IsType<RotateTransform>(paths[8].RenderTransform);
            var point = new Point(238, 108);
            Assert.True(dial.RotateWheel(point, 120, 100));
            Assert.True(dial.RotateWheel(point, 120, 150));
            await WaitForTurn();
            Assert.Equal(-90, inner.Angle);
            Assert.Equal(0, outer.Angle);

            dial.RotateWithKeyboard(1, outer: true);
            Assert.Equal(SystemParameters.ClientAreaAnimation, dial.IsRotating);
            await WaitForTurn();
            Assert.Equal(-90, inner.Angle);
            Assert.Equal(45, outer.Angle);
            RadialSector? selected = null;
            dial.SectorSelected += (_, sector) => selected = sector;
            dial.SelectHighlighted();
            Assert.Same(pin, selected);

            dial.RotateWithKeyboard(-1, outer: false);
            await WaitForTurn();
            Assert.Equal(-135, inner.Angle);
            Assert.Equal(45, outer.Angle);

            // Rapid consecutive notches should all accumulate, and an opposite notch mid-spin should reverse cleanly.
            Assert.True(dial.RotateWheel(point, 120, 600));
            Assert.True(dial.RotateWheel(point, 120, 630));
            Assert.True(dial.RotateWheel(point, 120, 660));
            Assert.True(dial.RotateWheel(point, -120, 690));
            await WaitForTurn();
            Assert.Equal(-225, inner.Angle);
        }
        finally { host.Close(); }

        async Task WaitForTurn()
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            while (dial.IsRotating && elapsed.Elapsed < TimeSpan.FromSeconds(6))
                await Task.Delay(15);
            Assert.False(dial.IsRotating);
        }
    });

    [Fact]
    public Task ContextHubSwitchesToTheResolvedRegularMenuAndBackWithoutDismissing() => OnSta(() =>
    {
        var window = CreateWindow();
        var dial = Assert.IsType<RadialMenuControl>(window.FindName("RadialControl"));
        var hub = Assert.IsType<Border>(dial.FindName("CenterHub"));
        var logo = Assert.IsType<Image>(dial.FindName("HubLogo"));
        var logoSource = Assert.IsAssignableFrom<System.Windows.Media.Imaging.BitmapSource>(logo.Source);
        Assert.Equal(128, logoSource.PixelWidth);
        var badge = Assert.IsType<TextBlock>(dial.FindName("ContextBadge"));
        var label = Assert.IsType<TextBlock>(dial.FindName("HubText"));
        var regular = new RadialMenu { Sectors = [new() { Label = "Custom shortcut", ActionId = "saved" }] };
        var context = new RadialMenu { Sectors = [new() { Label = "Copy File Paths" }] };
        window.LoadContextMenu(context, new ContextSnapshot { PrimaryContextType = ContextType.FileSelection },
            [new ContextActionDescriptor()], regular);
        try
        {
            Assert.Equal("MAIN MENU", badge.Text);
            ClickHub();
            Assert.Equal("CONTEXT MENU", badge.Text);
            dial.SelectFirst();
            Assert.Equal("Custom shortcut", label.Text);

            ClickHub();
            Assert.Equal("MAIN MENU", badge.Text);
            dial.SelectFirst();
            Assert.Equal("Copy File Paths", label.Text);
            Assert.Same(logoSource, logo.Source);
            Assert.False(window.IsDismissed);
        }
        finally { window.Dismiss(); }

        void ClickHub() => hub.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
            System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
    });

    [Fact]
    public Task LevelWheelAccumulatesSmallDeltasAndChangesOnePointPerNotch() => OnStaAsync(async () =>
    {
        var window = new LevelWindow("Test level", new TestLevel(), false, step: 5)
        {
            Left = -20000, Top = -20000, Opacity = 0, ShowActivated = false
        };
        var loaded = new TaskCompletionSource();
        window.Loaded += (_, _) => loaded.SetResult();
        window.Show();

        try
        {
            await loaded.Task;
            var knob = Assert.IsType<Grid>(window.FindName("Knob"));
            var slider = Assert.IsType<Slider>(window.FindName("Slider"));
            Assert.Equal(5, slider.SmallChange);
            Assert.Equal(50, slider.Value);
            Scroll(30);
            Scroll(30);
            Assert.Equal(50, slider.Value);
            Scroll(60);
            Assert.Equal(51, slider.Value);
            Scroll(120);
            Assert.Equal(52, slider.Value);
            Scroll(-240);
            Assert.Equal(50, slider.Value);

            void Scroll(int delta) => knob.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(
                System.Windows.Input.Mouse.PrimaryDevice, 0, delta)
                { RoutedEvent = UIElement.MouseWheelEvent });
        }
        finally { window.Dismiss(); }
    });

    private sealed class TestLevel : ISystemLevel
    {
        public Task<IReadOnlyList<LevelDevice>> DiscoverAsync(CancellationToken token) =>
            Task.FromResult<IReadOnlyList<LevelDevice>>([new("test", "Test device")]);

        public Task<LevelReading> ReadAsync(string device, CancellationToken token) =>
            Task.FromResult(new LevelReading(50));

        public Task SetAsync(string device, double percent, CancellationToken token) => Task.CompletedTask;

        public Task ToggleMuteAsync(string device, CancellationToken token) => Task.CompletedTask;
    }

    [Fact]
    public Task ClosingWithDeactivationAndRepeatedSelectionClosesAndExecutesOnce() => OnSta(() =>
    {
        var window = CreateWindow();
        var sector = new RadialSector();
        int actions = 0;
        window.LoadContextMenu(new RadialMenu { Sectors = [sector] }, new ContextSnapshot(),
            [new ContextActionDescriptor { CustomExecution = (_, _) =>
            {
                actions++;
                return Task.FromResult(ActionResult.Ok());
            } }]);

        int closed = 0;
        window.Closed += (_, _) => closed++;
        window.Closing += (_, _) =>
        {
            typeof(Window).GetMethod("OnDeactivated", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(window, [EventArgs.Empty]);
            Assert.False(window.Dismiss());
            Assert.True(window.SelectSectorAsync(sector).IsCompletedSuccessfully);
        };

        window.Show();
        Assert.True(window.SelectSectorAsync(sector).IsCompletedSuccessfully);
        Assert.False(window.Dismiss());
        Assert.True(window.IsDismissed);
        Assert.Equal(1, closed);
        Assert.Equal(1, actions);
    });

    [Theory]
    [InlineData(ActionType.VolumeUp)]
    [InlineData(ActionType.VolumeDown)]
    [InlineData(ActionType.VolumeMute)]
    public Task DirectMediaActionUsesTheRegistryWithoutDismissingTheDial(ActionType type) => OnStaAsync(async () =>
    {
        var executor = new MediaExecutor(type);
        var services = new ServiceCollection();
        services.AddSingleton(new ActionExecutorRegistry([executor], NullLogger<ActionExecutorRegistry>.Instance));
        using var provider = services.BuildServiceProvider();
        var window = new RadialMenuWindow(provider) { ShowActivated = false, Opacity = 0 };
        var action = new OrbitAction { Type = type };
        var sector = new RadialSector { ActionId = action.Id };
        window.SetActionDetails([action]);
        window.LoadMenu(new RadialMenu { Sectors = [sector] });
        window.Show();
        try
        {
            await window.SelectSectorAsync(sector);
            Assert.Equal(1, executor.Executions);
            Assert.False(window.IsDismissed);
            Assert.True(window.IsVisible);
        }
        finally { window.Dismiss(); }
    });

    private sealed class MediaExecutor(ActionType type) : IActionExecutor
    {
        public ActionType SupportedType => type;
        public int Executions { get; private set; }

        public Task<ActionResult> ExecuteAsync(OrbitAction action, CancellationToken ct)
        {
            Executions++;
            return Task.FromResult(ActionResult.Ok());
        }
    }

    [Fact]
    public Task CancelledCloseAllowsAnotherDismissal() => OnSta(() =>
    {
        var window = CreateWindow();
        CancelEventHandler cancel = (_, e) => e.Cancel = true;
        window.Closing += cancel;
        window.Show();
        Assert.False(window.Dismiss());
        Assert.False(window.IsDismissed);
        window.Closing -= cancel;
        Assert.True(window.Dismiss());
        Assert.True(window.IsDismissed);
    });

    private static RadialMenuWindow CreateWindow() => new(null!)
    {
        Left = -20000,
        Top = -20000,
        Opacity = 0,
        ShowActivated = false
    };

    internal static Task OnSta(Action action) => OnStaAsync(() =>
    {
        action();
        return Task.CompletedTask;
    });

    private static readonly Lazy<Task<System.Windows.Threading.Dispatcher>> StaDispatcher = new(StartSta);

    internal static async Task OnStaAsync(Func<Task> action, TimeSpan? timeout = null)
    {
        var dispatcher = await StaDispatcher.Value.WaitAsync(TimeSpan.FromSeconds(15));
        await dispatcher.InvokeAsync(action).Task.Unwrap().WaitAsync(timeout ?? TimeSpan.FromSeconds(15));
    }

    private static Task<System.Windows.Threading.Dispatcher> StartSta()
    {
        var initialized = new TaskCompletionSource<System.Windows.Threading.Dispatcher>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/Orbit.App;component/Resources/Theme.xaml")
                });
                application.Resources.Add("BoolToVisibilityConverter", new Orbit.App.Converters.BoolToVisibilityConverter());
                application.Resources.Add("StringToColorBrushConverter", new Orbit.App.Converters.StringToColorBrushConverter());
                initialized.SetResult(application.Dispatcher);
                System.Windows.Threading.Dispatcher.Run();
            }
            catch (Exception ex)
            {
                initialized.TrySetException(ex);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return initialized.Task;
    }
}
