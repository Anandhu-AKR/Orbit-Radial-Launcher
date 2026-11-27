using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Orbit.App.ViewModels;
using Orbit.App.Views;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Radial.Services;
using Orbit.Infrastructure.Security;
using Orbit.Windows.Native;
using Orbit.Windows.SystemActions;
using System.Windows.Interop;
using Orbit.Windows.Hotkeys;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;
using ModifierKeys = Orbit.Core.Models.ModifierKeys;
using Orbit.Windows.Startup;

namespace Orbit.App.Tests;

public class WindowsIntegrationTests
{
    [Fact]
    public Task MessageOnlyHotkeysRegisterWithoutDashboardAndReenable() => RadialLifecycleTests.OnSta(() =>
    {
        using var hotkeys = new HotkeyService(NullLogger<HotkeyService>.Instance);
        using var competitor = new HotkeyService(NullLogger<HotkeyService>.Instance);
        var binding = new HotkeyBinding
        {
            Modifiers = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift,
            VirtualKeyCode = 0x87 // F24
        };

        hotkeys.SetEnabled(false);
        Assert.True(hotkeys.Register(binding));
        hotkeys.Initialize();
        Assert.Empty(hotkeys.GetRegisteredHotkeys());
        hotkeys.SetEnabled(true);
        Assert.True(hotkeys.IsRegistered(binding));
        hotkeys.Initialize();
        Assert.True(hotkeys.Register(binding));
        Assert.Single(hotkeys.GetRegisteredHotkeys());

        int failures = 0;
        competitor.RegistrationFailed += (_, _) => failures++;
        competitor.Initialize();
        Assert.False(competitor.Register(binding));
        Assert.Equal(1, failures);

        hotkeys.SetEnabled(false);
        Assert.Empty(hotkeys.GetRegisteredHotkeys());
        hotkeys.SetEnabled(true);
        Assert.Single(hotkeys.GetRegisteredHotkeys());
        hotkeys.Dispose();
        Assert.True(competitor.Register(binding));
    });

    [Fact]
    public Task CompositionResolvesFreshPickersAndTypedSectorCommands() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var registrations = new ServiceCollection().AddLogging();
        Orbit.App.App.ConfigureServices(registrations, Dispatcher.CurrentDispatcher);
        // Prevent any accidental access to the profile's database in this DI probe.
        registrations.AddSingleton<IDatabaseService, UnavailableDatabase>();
        var snippets = new SyntheticSnippets();
        var clipboard = new SyntheticClipboard();
        registrations.AddSingleton<ISnippetRepository>(snippets);
        registrations.AddSingleton<IClipboardService>(clipboard);
        using var services = registrations.BuildServiceProvider(new ServiceProviderOptions
            { ValidateOnBuild = true, ValidateScopes = true });

        var first = services.GetRequiredService<QuickTextPickerWindow>();
        first.Left = -20000;
        first.Top = -20000;
        first.Opacity = 0;
        first.ShowActivated = false;
        first.Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var search = Assert.IsType<TextBox>(first.FindName("SearchBox"));
        var list = Assert.IsType<ListView>(first.FindName("SnippetsList"));
        Assert.Equal(2, list.Items.Count);
        search.Text = "protected";
        Assert.Single(list.Items);
        var enter = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(first),
            Environment.TickCount, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent };
        first.RaiseEvent(enter);
        Assert.True(first.IsDismissed);
        Assert.Equal("synthetic DPAPI text", clipboard.Text);
        Assert.Equal(1, snippets.Uses);
        var second = services.GetRequiredService<QuickTextPickerWindow>();
        Assert.NotSame(first, second);
        Assert.False(second.IsDismissed);
        Assert.True(second.Dismiss());

        var vm = services.GetRequiredService<RadialMenuViewModel>();
        var view = new RadialMenuView();
        var buttons = Descendants(view).OfType<Button>().Where(b => b.CommandParameter != null).ToArray();
        var counts = buttons.Select(b => Assert.IsType<int>(b.CommandParameter)).ToArray();
        Assert.Equal(new[] { 4, 6, 8, 10, 12 }, counts.Order());
        ICommand command = vm.ChangeSectorCountCommand;
        Assert.All(buttons, button => Assert.True(command.CanExecute(button.CommandParameter)));

        var quickText = services.GetRequiredService<QuickTextViewModel>();
        Assert.True(quickText.PasteSnippetCommand.CanExecute(null));
        quickText.PasteSnippetCommand.Execute(null);
    });

    [Fact]
    public Task PhysicalPositionMatchesNativeWorkAreaOnAvailableMonitor() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var window = new RadialMenuWindow(null!) { ShowActivated = false, Opacity = 0 };
        var cursor = WindowManager.GetCursorPosition();
        var bounds = WindowManager.GetMonitorBounds(cursor);
        cursor.X = bounds.Left + 1;
        cursor.Y = bounds.Top + 1;
        var positioning = new RadialMenuService(NullLogger<RadialMenuService>.Instance);
        positioning.PositionAtCursor(window, cursor);
        window.Show();
        try
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.True(NativeMethods.GetWindowRect(new WindowInteropHelper(window).Handle, out var rect));
            var expected = RadialMenuService.CalculatePosition(new Point(cursor.X, cursor.Y),
                new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height),
                new Size(rect.Right - rect.Left, rect.Bottom - rect.Top));
            Assert.InRange(rect.Left, expected.X - 1, expected.X + 1);
            Assert.InRange(rect.Top, expected.Y - 1, expected.Y + 1);
        }
        finally
        {
            window.Dismiss();
        }
    });

    [Theory]
    [InlineData(-1920, 0, -1919, 10, 500, -1910, 10)]
    [InlineData(0, -1080, 1919, -1, 600, 1310, -610)]
    [InlineData(0, 0, 1000, 1000, 2600, 0, 0)]
    [InlineData(0, 0, 1000, 500, 400, 800, 300)]
    public void PositionUsesOneCoordinateSpaceAndClamps(int x, int y, int cursorX, int cursorY,
        int size, int expectedX, int expectedY)
    {
        Assert.Equal(new Point(expectedX, expectedY), RadialMenuService.CalculatePosition(
            new Point(cursorX, cursorY), new Rect(x, y, 1920, 1080), new Size(size, size)));
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }

    private sealed class SyntheticSnippets : ISnippetRepository
    {
        private readonly Snippet[] _snippets =
        [
            new Snippet
            {
                Title = "Protected synthetic snippet",
                Content = new ProtectionService().Protect("synthetic DPAPI text"),
                IsProtected = true,
                InsertionMode = InsertionMode.CopyToClipboard
            },
            new Snippet { Title = "Another example", Content = "sample" }
        ];

        internal int Uses { get; private set; }
        public Task<IReadOnlyList<Snippet>> GetAllAsync() => Task.FromResult<IReadOnlyList<Snippet>>(_snippets);
        public Task IncrementUsageAsync(string id) { Uses++; return Task.CompletedTask; }
        public Task<Snippet?> GetByIdAsync(string id) => throw new NotSupportedException();
        public Task<bool> InsertAsync(Snippet entity) => throw new NotSupportedException();
        public Task<bool> UpdateAsync(Snippet entity) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(string id) => throw new NotSupportedException();
        public Task<IReadOnlyList<Snippet>> GetByCategoryAsync(string categoryId) => throw new NotSupportedException();
        public Task<IReadOnlyList<Snippet>> SearchAsync(string query) => throw new NotSupportedException();
        public Task<IReadOnlyList<Snippet>> GetFavoritesAsync() => throw new NotSupportedException();
        public Task<IReadOnlyList<Snippet>> GetPinnedAsync() => throw new NotSupportedException();
    }

    private sealed class SyntheticClipboard : IClipboardService
    {
        internal string? Text { get; private set; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
        public Task SetTextAsync(string text, CancellationToken ct) { Text = text; return Task.CompletedTask; }
        public Task ClearAsync() => throw new NotSupportedException();
        public Task<ActionResult> PasteAsync(string text, WindowTarget target, CancellationToken ct) =>
            throw new InvalidOperationException("The synthetic copy scenario must never paste.");
    }

    private sealed class UnavailableDatabase : IDatabaseService
    {
        public Task InitializeAsync() => throw new InvalidOperationException("Database access in composition test.");
        public string GetConnectionString() => throw new InvalidOperationException("Database access in composition test.");
    }

    [Fact]
    public void WindowsStartupServiceResolvesExecutablePathSafely()
    {
        var service = new WindowsStartupService();
        var path = service.GetExecutablePath();
        Assert.False(string.IsNullOrWhiteSpace(path));

        var customPath = @"C:\Program Files\Orbit\Orbit.App.exe";
        var customService = new WindowsStartupService(customExecutablePath: customPath);
        Assert.Equal(customPath, customService.GetExecutablePath());
    }

    [Fact]
    public Task SettingsViewModelLoadsAndSavesStartupPreference() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var registrations = new ServiceCollection().AddLogging();
        Orbit.App.App.ConfigureServices(registrations, Dispatcher.CurrentDispatcher);
        registrations.AddSingleton<IDatabaseService, UnavailableDatabase>();
        var settings = new UserSettings { StartWithWindows = false };
        var repo = new SyntheticSettingsRepo(settings);
        var startup = new SyntheticStartupService { Enabled = true };
        registrations.AddSingleton<ISettingsRepository>(repo);
        registrations.AddSingleton<IRepository<HotkeyBinding>>(new SyntheticHotkeyBindingRepo());
        registrations.AddSingleton<IStartupService>(startup);
        registrations.AddSingleton<IClipboardService, SyntheticClipboard>();
        using var services = registrations.BuildServiceProvider(new ServiceProviderOptions
            { ValidateOnBuild = true, ValidateScopes = true });

        var vm = services.GetRequiredService<SettingsViewModel>();

        await vm.LoadAsync();
        Assert.True(vm.Settings.StartWithWindows);

        vm.Settings.StartWithWindows = false;
        await vm.SaveSettingsCommand.ExecuteAsync(null);
        Assert.False(startup.Enabled);

        vm.Settings.StartWithWindows = true;
        await vm.SaveSettingsCommand.ExecuteAsync(null);
        Assert.True(startup.Enabled);
    });

    private sealed class SyntheticStartupService : IStartupService
    {
        public bool Enabled { get; set; }
        public bool IsStartupEnabled() => Enabled;
        public void SetStartupEnabled(bool enabled) => Enabled = enabled;
        public string GetExecutablePath() => @"C:\Program Files\Orbit\Orbit.App.exe";
    }

    private sealed class SyntheticSettingsRepo(UserSettings initial) : ISettingsRepository
    {
        public UserSettings Current { get; set; } = initial;
        public Task<UserSettings> GetAsync() => Task.FromResult(Current);
        public Task SaveAsync(UserSettings value) { Current = value; return Task.CompletedTask; }
    }

    private sealed class SyntheticHotkeyBindingRepo : IRepository<HotkeyBinding>
    {
        public Task<HotkeyBinding?> GetByIdAsync(string id) => Task.FromResult<HotkeyBinding?>(null);
        public Task<IReadOnlyList<HotkeyBinding>> GetAllAsync() => Task.FromResult<IReadOnlyList<HotkeyBinding>>([]);
        public Task<bool> InsertAsync(HotkeyBinding entity) => Task.FromResult(true);
        public Task<bool> UpdateAsync(HotkeyBinding entity) => Task.FromResult(true);
        public Task<bool> DeleteAsync(string id) => Task.FromResult(true);
    }
}
