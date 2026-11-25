using System.Windows.Interop;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Native;

namespace Orbit.Windows.Hotkeys;

public sealed class HotkeyService : IHotkeyService
{
    private readonly ILogger<HotkeyService> _logger;
    private readonly Dictionary<int, HotkeyBinding> _registeredHotkeys = new();
    private readonly Dictionary<string, HotkeyBinding> _desiredHotkeys = new();
    private HwndSource? _hwndSource;
    private IntPtr _windowHandle;
    private int _nextId = 1;
    private bool _enabled = true;
    private bool _disposed;

    public event EventHandler<HotkeyBinding>? HotkeyPressed;

    public HotkeyService(ILogger<HotkeyService> logger) => _logger = logger;

    public event EventHandler<HotkeyBinding>? RegistrationFailed;
    public event EventHandler? Disabled;
    public bool IsEnabled => _enabled && !_disposed;

    public void Initialize()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_hwndSource != null) return;

        _hwndSource = new HwndSource(new HwndSourceParameters("Orbit Hotkeys")
        {
            ParentWindow = new IntPtr(-3) // HWND_MESSAGE
        });
        _windowHandle = _hwndSource.Handle;
        _hwndSource.AddHook(WndProc);

        if (_enabled)
        {
            foreach (var binding in _desiredHotkeys.Values)
                RegisterNative(binding);
        }
    }

    public bool Register(HotkeyBinding binding)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _hwndSource?.Dispatcher.VerifyAccess();

        if (IsRegistered(binding))
        {
            var existing = _registeredHotkeys.First(h => h.Value.Id == binding.Id);
            if (existing.Value.Modifiers == binding.Modifiers && existing.Value.VirtualKeyCode == binding.VirtualKeyCode)
            {
                _registeredHotkeys[existing.Key] = binding;
                _desiredHotkeys[binding.Id] = binding;
                return true;
            }

            UnregisterNative(binding.Id);
        }

        _desiredHotkeys[binding.Id] = binding;
        return !_enabled || _hwndSource == null || RegisterNative(binding);
    }

    private bool RegisterNative(HotkeyBinding binding)
    {
        var modifiers = ConvertModifiers(binding.Modifiers) | NativeMethods.MOD_NOREPEAT;
        var id = _nextId++;
        if (!NativeMethods.RegisterHotKey(_windowHandle, id, modifiers, (uint)binding.VirtualKeyCode))
        {
            int errorCode = System.Runtime.InteropServices.Marshal.GetLastPInvokeError();
            _logger.LogWarning("Hotkey registration failed. Binding={BindingId} Key={Key} Error={Error}",
                binding.Id, binding.DisplayString, errorCode);
            RegistrationFailed?.Invoke(this, binding);
            return false;
        }

        _registeredHotkeys.Add(id, binding);
        return true;
    }

    public bool Unregister(HotkeyBinding binding)
    {
        _hwndSource?.Dispatcher.VerifyAccess();
        var removed = _desiredHotkeys.Remove(binding.Id);
        UnregisterNative(binding.Id);
        return removed;
    }

    private void UnregisterNative(string bindingId)
    {
        var entry = _registeredHotkeys.FirstOrDefault(kv => kv.Value.Id == bindingId);
        if (entry.Value == null) return;

        if (!NativeMethods.UnregisterHotKey(_windowHandle, entry.Key))
            _logger.LogWarning("Could not unregister hotkey {BindingId}. Error={Error}", bindingId,
                System.Runtime.InteropServices.Marshal.GetLastPInvokeError());

        _registeredHotkeys.Remove(entry.Key);
    }

    public void UnregisterAll()
    {
        _hwndSource?.Dispatcher.VerifyAccess();
        foreach (var binding in _registeredHotkeys.Values.ToArray())
            UnregisterNative(binding.Id);
        _desiredHotkeys.Clear();
    }

    public bool MatchesRegisteredShortcut(IReadOnlyList<ushort> keys)
    {
        var modifiers = ModifierKeys.None;
        ushort key = 0;
        foreach (var vk in keys)
        {
            var modifier = vk switch
            {
                0x10 => ModifierKeys.Shift,
                0x11 => ModifierKeys.Control,
                0x12 => ModifierKeys.Alt,
                0x5B or 0x5C => ModifierKeys.Win,
                _ => ModifierKeys.None
            };
            if (modifier != ModifierKeys.None)
                modifiers |= modifier;
            else if (key == 0)
                key = vk;
            else
                return false;
        }

        return _registeredHotkeys.Values.Any(binding =>
            binding.VirtualKeyCode == key && binding.Modifiers == modifiers);
    }

    public bool IsRegistered(HotkeyBinding binding) =>
        _registeredHotkeys.Values.Any(h => h.Id == binding.Id);

    public IReadOnlyList<HotkeyBinding> GetRegisteredHotkeys() =>
        _registeredHotkeys.Values.ToList();

    public void SetEnabled(bool enabled)
    {
        _hwndSource?.Dispatcher.VerifyAccess();
        if (_enabled == enabled || _disposed) return;

        _enabled = enabled;
        if (_hwndSource == null) return;

        if (enabled)
        {
            foreach (var binding in _desiredHotkeys.Values)
                RegisterNative(binding);
        }
        else
        {
            foreach (var binding in _registeredHotkeys.Values.ToArray())
                UnregisterNative(binding.Id);
            Disabled?.Invoke(this, EventArgs.Empty);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && _enabled)
        {
            var id = wParam.ToInt32();
            if (_registeredHotkeys.TryGetValue(id, out var binding))
            {
                _logger.LogDebug("Hotkey pressed: {Name}", binding.Name);
                HotkeyPressed?.Invoke(this, binding);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private static uint ConvertModifiers(ModifierKeys modifiers)
    {
        uint result = 0;
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= NativeMethods.MOD_ALT;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= NativeMethods.MOD_CONTROL;
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= NativeMethods.MOD_SHIFT;
        if (modifiers.HasFlag(ModifierKeys.Win)) result |= NativeMethods.MOD_WIN;
        return result;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterAll();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource?.Dispose();
        _hwndSource = null;
        _windowHandle = IntPtr.Zero;
        HotkeyPressed = null;
        RegistrationFailed = null;
        Disabled = null;
    }
}
