using Microsoft.Extensions.Logging.Abstractions;
using Orbit.Actions.ActionRegistry;
using Orbit.Actions.Context;
using Orbit.Actions.Implementations;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Clipboard;
using Orbit.Windows.Context;
using Orbit.Windows.Hotkeys;
using Orbit.Windows.Native;
using Orbit.Windows.Windows;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Xunit;

namespace Orbit.App.Tests;

public class TargetingTests
{
    private static readonly WindowTarget Target = new(new IntPtr(31), 42, 7);
    private static readonly WindowTarget Other = new(new IntPtr(32), 43, 8);

    [Theory]
    [InlineData("missing")]
    [InlineData("terminated")]
    [InlineData("reused")]
    [InlineData("activation denied")]
    [InlineData("foreground mismatch")]
    [InlineData("cancelled")]
    [InlineData("held modifier")]
    public async Task RejectedShortcutNeverSendsInput(string reason)
    {
        var platform = new TestPlatform();
        var (windows, keyboard) = CreateServices(platform);
        var target = Target;
        using var cancellation = new CancellationTokenSource();

        switch (reason)
        {
            case "missing": target = default; break;
            case "terminated": platform.Identity = default; break;
            case "reused": platform.Identity = Target with { ProcessId = 114 }; break;
            case "activation denied":
                platform.ForegroundWindow = Other.Handle;
                platform.ActivationSucceeds = false;
                break;
            case "foreground mismatch": platform.ForegroundWindow = Other.Handle; break;
            case "cancelled": cancellation.Cancel(); break;
            case "held modifier": platform.HeldKey = 0x12; break;
        }

        ActionResult result;
        if (reason is "foreground mismatch" or "cancelled")
            result = keyboard.Send(target, [0x11, 0x56], cancellation.Token);
        else
            result = await new SendKeyboardShortcutExecutor(windows, keyboard)
                .ExecuteAsync(new OrbitAction { Target = "Ctrl+V" }, target, cancellation.Token);

        Assert.False(result.Success);
        Assert.Empty(platform.Inputs);
    }

    [Fact]
    public async Task RegistryExecutesVerifiedShortcutWithBalancedInputs()
    {
        var platform = new TestPlatform { ForegroundWindow = Other.Handle };
        var (windows, keyboard) = CreateServices(platform);
        var registry = new ActionExecutorRegistry([new SendKeyboardShortcutExecutor(windows, keyboard)],
            NullLogger<ActionExecutorRegistry>.Instance);
        var action = new OrbitAction { Type = ActionType.SendKeyboardShortcut, Target = "Ctrl+V" };
        Assert.True((await registry.ExecuteAsync(action, Target)).Success);
        Assert.Equal(Target.Handle, platform.ForegroundWindow);
        Assert.Equal(new[] { (0x11, false), (0x56, false), (0x56, true), (0x11, true) },
            Describe(Assert.Single(platform.Inputs)));
    }

    [Fact]
    public void PartialSendReleasesOnlyAcceptedDownEvents()
    {
        var platform = new TestPlatform { FirstSendCount = 1 };
        var (_, keyboard) = CreateServices(platform);
        Assert.False(keyboard.Send(Target, [0x11, 0x56]).Success);
        Assert.Equal(2, platform.Inputs.Count);
        Assert.Equal((0x11, true), Assert.Single(Describe(platform.Inputs[1])));
    }

    [Fact]
    public Task ClipboardFailureAndForegroundChangeNeverSendPaste() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var platform = new TestPlatform();
        var (windows, keyboard) = CreateServices(platform);
        var clipboard = new TestClipboard { Busy = true };
        var service = new ClipboardService(Dispatcher.CurrentDispatcher, clipboard, windows, keyboard,
            NullLogger<ClipboardService>.Instance);

        Assert.False((await service.PasteAsync("synthetic", Target)).Success);
        Assert.Equal(4, clipboard.Attempts);
        Assert.Empty(platform.Inputs);

        clipboard.Busy = false;
        clipboard.OnWrite = () => platform.ForegroundWindow = Other.Handle;
        Assert.False((await service.PasteAsync("synthetic", Target)).Success);
        Assert.Empty(platform.Inputs);

        platform.ForegroundWindow = Target.Handle;
        clipboard.OnWrite = null;
        Assert.True((await service.PasteAsync("synthetic", Target)).Success);
        Assert.Single(platform.Inputs);
        Assert.Equal("synthetic", clipboard.Text);
        Assert.Equal(6, clipboard.Attempts);
    });

    [Fact]
    public Task ClipboardChangedAfterWriteIsPreserved() => RadialLifecycleTests.OnStaAsync(async () =>
    {
        var platform = new TestPlatform();
        var (windows, keyboard) = CreateServices(platform);
        var clipboard = new TestClipboard();
        clipboard.OnWrite = () => clipboard.Text = "new external value";
        var service = new ClipboardService(Dispatcher.CurrentDispatcher, clipboard, windows, keyboard,
            NullLogger<ClipboardService>.Instance);

        Assert.False((await service.PasteAsync("synthetic", Target)).Success);
        Assert.Equal("new external value", clipboard.Text);
        Assert.Empty(platform.Inputs);
        Assert.Equal(1, clipboard.Attempts);
    });

    [Fact]
    public async Task ForegroundChangeDuringSettingsLoadKeepsOriginalIdentityAndFallsBack()
    {
        var platform = new TestPlatform();
        var pendingSettings = new TaskCompletionSource<UserSettings>();
        var provider = new TestProvider();
        var coordinator = CreateCoordinator(platform, provider, pendingSettings.Task);
        var work = coordinator.CaptureContextAsync(Target.Handle);
        platform.ForegroundWindow = Other.Handle;
        pendingSettings.SetResult(new UserSettings());

        var snapshot = await work;
        Assert.Equal(Target.Handle, snapshot.OriginalForegroundWindowHandle);
        Assert.Equal(Target.ProcessId, snapshot.OriginalProcessId);
        Assert.Equal(ContextType.None, snapshot.PrimaryContextType);
        Assert.Empty(provider.Windows);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ContextProvidersOnlyReceiveSuppliedValidWindow(bool valid, bool fail)
    {
        var platform = new TestPlatform();
        if (!valid) platform.Identity = default;
        var provider = new TestProvider { Fail = fail };
        var coordinator = CreateCoordinator(platform, provider, Task.FromResult(new UserSettings()));

        var id = Guid.NewGuid();
        var snapshot = await coordinator.CaptureContextAsync(Target, id);
        Assert.Equal(Target.Handle, snapshot.OriginalForegroundWindowHandle);
        Assert.Equal(id, snapshot.SessionId);
        Assert.Equal(valid && !fail ? ContextType.TextSelection : ContextType.None, snapshot.PrimaryContextType);
        if (valid) Assert.Equal((Target.Handle, Target.ProcessId), Assert.Single(provider.Windows));
        else Assert.Empty(provider.Windows);
    }

    [Fact]
    public async Task DisabledTextAndUrlDetectionSkipSelectionProvider()
    {
        var provider = new TestProvider();
        var coordinator = CreateCoordinator(new TestPlatform(), provider, Task.FromResult(new UserSettings
        {
            EnableTextSelectionDetection = false,
            EnableUrlDetection = false
        }));

        var snapshot = await coordinator.CaptureContextAsync(Target, Guid.NewGuid());
        Assert.Equal(ContextType.None, snapshot.PrimaryContextType);
        Assert.Empty(provider.Windows);
    }

    [Fact]
    public async Task SelectionIsCappedAtConfiguredLength()
    {
        var provider = new TestProvider();
        var coordinator = CreateCoordinator(new TestPlatform(), provider,
            Task.FromResult(new UserSettings { ContextTextLengthLimit = 3 }));

        var snapshot = await coordinator.CaptureContextAsync(Target, Guid.NewGuid());
        Assert.Equal("syn", snapshot.SelectedText);
    }

    private static ContextCoordinator CreateCoordinator(TestPlatform platform, TestProvider provider,
        Task<UserSettings> settings) => new(new ForegroundCaptureService(NullLogger<ForegroundCaptureService>.Instance),
            new WindowActivationService(platform, NullLogger<WindowActivationService>.Instance),
            new ContextClassifier(), new TestSettings(settings), [provider], NullLogger<ContextCoordinator>.Instance);

    private static (WindowActivationService, KeyboardInputService) CreateServices(TestPlatform platform)
    {
        var windows = new WindowActivationService(platform, NullLogger<WindowActivationService>.Instance);
        return (windows, new KeyboardInputService(windows, platform, new HotkeyService(NullLogger<HotkeyService>.Instance),
            NullLogger<KeyboardInputService>.Instance));
    }

    private static (int Key, bool Released)[] Describe(NativeMethods.INPUT[] inputs) =>
        inputs.Select(input => ((int)input.u.ki.wVk, (input.u.ki.dwFlags & NativeMethods.KEYEVENTF_KEYUP) != 0)).ToArray();

    private sealed class TestSettings(Task<UserSettings> settings) : ISettingsRepository
    {
        public Task<UserSettings> GetAsync() => settings;
        public Task SaveAsync(UserSettings value) => throw new NotSupportedException();
    }

    private sealed class TestProvider : IContextProvider
    {
        public string ProviderId => "synthetic";
        public int Priority => 1;
        public IReadOnlyList<ContextType> SupportedTypes => [ContextType.TextSelection];
        internal bool Fail { get; init; }
        internal List<(IntPtr, uint)> Windows { get; } = [];

        public Task<ContextCaptureResult> CaptureAsync(IntPtr targetHwnd, uint processId, CancellationToken ct)
        {
            Windows.Add((targetHwnd, processId));
            if (Fail) throw new InvalidOperationException("Synthetic provider failure");
            return Task.FromResult(ContextCaptureResult.Success(new ContextSnapshot { SelectedText = "synthetic" }, 0));
        }
    }

    private sealed class TestClipboard : IClipboardAccess
    {
        internal bool Busy { get; set; }
        internal int Attempts { get; private set; }
        internal string? Text { get; set; }
        internal Action? OnWrite { get; set; }
        public uint SequenceNumber { get; private set; }
        public string? ReadText() => Text;
        public void WriteText(string text)
        {
            Attempts++;
            if (Busy) throw new ExternalException("Synthetic contention", unchecked((int)0x800401D0));
            Text = text;
            SequenceNumber++;
            OnWrite?.Invoke();
        }

        public void Clear() => Text = null;
    }

    private sealed class TestPlatform : IWindowPlatform
    {
        public IntPtr ForegroundWindow { get; set; } = Target.Handle;
        internal WindowTarget Identity { get; set; } = Target;
        internal bool ActivationSucceeds { get; set; } = true;
        internal ushort HeldKey { get; set; }
        internal uint? FirstSendCount { get; init; }
        internal List<NativeMethods.INPUT[]> Inputs { get; } = [];

        public WindowTarget GetIdentity(IntPtr hwnd) =>
            hwnd == Target.Handle ? Identity : hwnd == Other.Handle ? Other : default;
        public bool IsMinimized(IntPtr hwnd) => false;
        public void ShowWindow(IntPtr hwnd, int state) { }
        public void SetForeground(IntPtr hwnd)
        {
            if (ActivationSucceeds) ForegroundWindow = hwnd;
        }

        public bool IsKeyDown(ushort key) => key == HeldKey;
        public (uint Sent, int ErrorCode) SendInput(NativeMethods.INPUT[] inputs)
        {
            Inputs.Add(inputs);
            return (Inputs.Count == 1 && FirstSendCount.HasValue ? FirstSendCount.Value : (uint)inputs.Length, 0);
        }
    }
}
