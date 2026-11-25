using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Hotkeys;
using Orbit.Windows.SystemActions;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Orbit.App.Views;

public sealed class AppHotkeys(
    HotkeyService hotkeys, OverlayLauncher overlays, IRepository<HotkeyBinding> bindings,
    INotificationService notifications, ILogger<AppHotkeys> logger) : IDisposable
{
    private static readonly (string Id, string Name, Func<UserSettings, string> Shortcut, bool Optional)[] BuiltIns =
    [
        ("radial_activation", "Open radial menu", s => s.RadialActivationKey, false),
        ("quicktext_picker", "Open Quick Text", s => s.QuickTextPickerKey, false),
        ("context_radial", "Open contextual dial", s => s.Glass.ContextRadialKey, true),
        ("window_switcher", "Open App Switcher", s => s.WindowSwitcherActivationKey, true),
        ("glass_volume", "Open volume control", s => s.Glass.VolumeKey, true),
        ("glass_brightness", "Open brightness control", s => s.Glass.BrightnessKey, true),
        ("glass_apps", "Open All Applications", s => s.Glass.ApplicationsKey, true)
    ];
    private readonly DispatcherTimer _mouseTimer = new() { Interval = TimeSpan.FromMilliseconds(24) };
    private GlassPreferences _preferences = new();
    private OverlaySession? _mouseSession;
    private bool _wasDown;
    private bool _pressed;
    private bool _attempted;
    private (long Time, int X, int Y) _press;

    internal async Task StartAsync(UserSettings settings, CancellationToken ct)
    {
        hotkeys.HotkeyPressed += OnPressed;
        hotkeys.RegistrationFailed += (_, binding) =>
            notifications.ShowError($"The shortcut {binding.DisplayString} is unavailable.");
        hotkeys.Disabled += (_, _) => _ = overlays.CancelActive();
        _mouseTimer.Tick += PollMouse;
        hotkeys.Initialize();
        await ApplyAsync(settings, ct);
    }

    internal static string? Validate(UserSettings settings)
    {
        var keys = new HashSet<(ModifierKeys, int)>();
        foreach (var (id, name, shortcut, optional) in BuiltIns)
        {
            var chord = shortcut(settings);
            if (optional && string.IsNullOrWhiteSpace(chord)) continue;
            var binding = Parse(id, name, chord);
            if (binding == null)
                return $"{name} needs a valid modifier and key, such as Ctrl+Alt+Space.";
            if (!keys.Add((binding.Modifiers, binding.VirtualKeyCode)))
                return "Choose a different shortcut for each Orbit overlay.";
        }
        return null;
    }

    internal static string? GetReservedShortcut(UserSettings settings, HotkeyBinding binding)
    {
        foreach (var (id, name, shortcut, _) in BuiltIns)
        {
            var reserved = Parse(id, name, shortcut(settings));
            if (reserved?.VirtualKeyCode == binding.VirtualKeyCode && reserved.Modifiers == binding.Modifiers)
                return name;
        }
        return null;
    }

    internal async Task<IReadOnlyList<HotkeyBinding>> ApplyAsync(UserSettings settings, CancellationToken ct = default)
    {
        var saved = (await bindings.GetAllAsync()).ToDictionary(binding => binding.Id);
        ct.ThrowIfCancellationRequested();
        var desired = new List<HotkeyBinding>();

        foreach (var (id, name, shortcut, optional) in BuiltIns)
        {
            // Preserve legacy disabled overrides. Settings owns the chord for the three
            // built-ins so that the field shown in Settings matches the active binding.
            bool enabled = !saved.Remove(id, out var old) || old.IsEnabled;
            if (!enabled) continue;

            var chord = shortcut(settings);
            if (optional && string.IsNullOrWhiteSpace(chord)) continue;
            var binding = Parse(id, name, chord);
            if (binding != null)
                desired.Add(binding);
            else
            {
                logger.LogWarning("Invalid configured shortcut for {BindingId}", id);
                notifications.ShowError($"The shortcut for {name} is invalid.");
            }
        }

        desired.AddRange(saved.Values.Where(binding => IsInScope(binding, settings.ActiveProfileId) &&
            (binding.ActionId != null || binding.SnippetId != null || binding.WorkflowId != null)));
        hotkeys.UnregisterAll();
        hotkeys.SetEnabled(settings.GlobalShortcutsEnabled);
        var failed = new List<HotkeyBinding>();
        foreach (var binding in desired)
        {
            if (!hotkeys.Register(binding)) failed.Add(binding);
        }
        var radial = desired.FirstOrDefault(binding => binding.Id == "radial_activation");
        if (radial is { VirtualKeyCode: 0x20, Modifiers: ModifierKeys.Alt } && failed.Contains(radial))
        {
            var fallback = Parse("radial_activation", "Open radial menu fallback", "Ctrl+Alt+Space")!;
            if (hotkeys.Register(fallback)) notifications.ShowInfo("Alt+Space is unavailable. Ctrl+Alt+Space opens the radial menu.");
            else failed.Add(fallback);
        }
        _preferences = settings.Glass;
        _pressed = false;
        _mouseSession = null;
        _wasDown = IsDown(MouseKey);
        if (MouseKey == 0) _mouseTimer.Stop(); else _mouseTimer.Start();
        return failed;
    }

    private int MouseKey => _preferences.MouseActivation switch
    { "Middle button hold" => 4, "Back button hold" => 5, "Forward button hold" => 6, _ => 0 };

    private void PollMouse(object? sender, EventArgs e)
    {
        bool down = IsDown(MouseKey);
        if (!hotkeys.IsEnabled)
        {
            _pressed = false;
            _mouseSession = null;
            _wasDown = down;
            return;
        }
        if (down && !_wasDown)
        {
            var cursor = WindowManager.GetCursorPosition();
            _press = (Environment.TickCount64, cursor.X, cursor.Y);
            _pressed = true;
            _attempted = false;
        }
        if (down && _pressed && !_attempted)
        {
            var cursor = WindowManager.GetCursorPosition();
            if (Math.Abs(cursor.X - _press.X) > 9 || Math.Abs(cursor.Y - _press.Y) > 9) _pressed = false;
            else if (Environment.TickCount64 - _press.Time >= 400)
            {
                _attempted = true;
                _mouseSession = overlays.OpenMouseRadial();
            }
        }
        if (!down && _wasDown)
        {
            if (_preferences.ReleaseToExecute && _mouseSession != null) overlays.ReleaseRadial(_mouseSession);
            _mouseSession = null;
            _pressed = false;
        }
        _wasDown = down;
    }

    private static bool IsDown(int key) => key != 0 && (GetAsyncKeyState(key) & 0x8000) != 0;
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

    public void Dispose()
    {
        _mouseTimer.Stop();
        _mouseTimer.Tick -= PollMouse;
        hotkeys.HotkeyPressed -= OnPressed;
    }

    internal static bool IsInScope(HotkeyBinding binding, string profileId) =>
        binding.IsEnabled && string.Equals(binding.Scope, "Global", StringComparison.OrdinalIgnoreCase) &&
        (string.IsNullOrEmpty(binding.ProfileId) || binding.ProfileId == profileId);

    internal static HotkeyBinding? Parse(string id, string name, string? shortcut)
    {
        var keys = ShortcutChord.Parse(shortcut ?? "");
        if (!ShortcutChord.IsValid(keys)) return null;
        var modifiers = ModifierKeys.None;
        ushort mainKey = 0;
        foreach (var key in keys)
        {
            switch (key)
            {
                case 0x10: modifiers |= ModifierKeys.Shift; break;
                case 0x11: modifiers |= ModifierKeys.Control; break;
                case 0x12: modifiers |= ModifierKeys.Alt; break;
                case 0x5B: modifiers |= ModifierKeys.Win; break;
                default: mainKey = key; break;
            }
        }

        if (modifiers == ModifierKeys.None) return null;
        return new HotkeyBinding { Id = id, Name = name, Modifiers = modifiers, VirtualKeyCode = mainKey };
    }

    private async void OnPressed(object? sender, HotkeyBinding binding)
    {
        if (!binding.IsEnabled) return;

        switch (binding.Id)
        {
            case "radial_activation": await overlays.ActivateRadialAsync(_preferences.ToggleRadial); break;
            case "quicktext_picker": await overlays.ShowQuickPickerAsync(); break;
            case "context_radial": await overlays.ShowContextRadialAsync(); break;
            case "window_switcher": await overlays.ShowSwitcherAsync(); break;
            case "glass_volume": await overlays.ShowAssignedAsync(ActionType.OpenVolume); break;
            case "glass_brightness": await overlays.ShowAssignedAsync(ActionType.OpenBrightness); break;
            case "glass_apps": await overlays.ShowAssignedAsync(ActionType.OpenApplications); break;
            default: await overlays.RunBindingAsync(binding); break;
        }
    }
}
