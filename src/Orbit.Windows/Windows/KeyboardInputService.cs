using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Hotkeys;
using Orbit.Windows.Native;

namespace Orbit.Windows.Windows;

public sealed class KeyboardInputService(
    WindowActivationService windows, IWindowPlatform platform, HotkeyService hotkeys,
    ILogger<KeyboardInputService> logger)
{
    private static readonly ushort[] Modifiers = [0x10, 0x11, 0x12, 0x5B, 0x5C];

    public async Task<bool> WaitForModifiersAsync(WindowTarget target, CancellationToken ct)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        while (Modifiers.Any(platform.IsKeyDown))
        {
            if (!windows.IsForeground(target) || started.ElapsedMilliseconds >= 700) return false;
            await Task.Delay(20, ct);
        }
        return windows.IsForeground(target);
    }

    public ActionResult Send(WindowTarget target, IReadOnlyList<ushort> keys, CancellationToken ct = default)
    {
        if (ct.IsCancellationRequested)
            return ActionResult.Fail("Input was cancelled.");

        if (keys.Count == 0 || keys.Distinct().Count() != keys.Count)
            return ActionResult.Fail("The keyboard shortcut is invalid.");

        if (!windows.IsForeground(target))
            return ActionResult.Fail("The intended application is no longer in the foreground.");

        if (keys.Concat(Modifiers).Any(platform.IsKeyDown))
            return ActionResult.Fail("Release the held keys before sending the shortcut.");

        if (hotkeys.MatchesRegisteredShortcut(keys))
            return ActionResult.Fail("The shortcut conflicts with an Orbit global hotkey.");

        var inputs = keys.Select(key => CreateInput(key, false))
            .Concat(keys.Reverse().Select(key => CreateInput(key, true))).ToArray();

        if (ct.IsCancellationRequested || !windows.IsForeground(target))
            return ActionResult.Fail("The intended application is no longer available for input.");

        var (sent, errorCode) = platform.SendInput(inputs);
        if (sent == inputs.Length)
            return ActionResult.Ok();

        // Release only keys whose synthetic down event was accepted without its matching up.
        int pressed = Math.Min((int)sent, keys.Count);
        int released = Math.Max((int)sent - keys.Count, 0);
        if (pressed > released)
        {
            var releases = keys.Take(pressed - released).Reverse()
                .Select(key => CreateInput(key, true)).ToArray();
            var cleanup = platform.SendInput(releases);
            if (cleanup.Sent != releases.Length)
                logger.LogWarning("Could not release all synthetic keys. Sent={Sent} Error={Error}",
                    cleanup.Sent, cleanup.ErrorCode);
        }

        logger.LogWarning("Keyboard input incomplete. Sent={Sent} Expected={Expected} Error={Error}",
            sent, inputs.Length, errorCode);
        return ActionResult.Fail("Windows did not complete the keyboard shortcut. The target may be elevated.");
    }

    private static NativeMethods.INPUT CreateInput(ushort key, bool release) => new()
    {
        type = NativeMethods.INPUT_KEYBOARD,
        u = new NativeMethods.InputUnion
        {
            ki = new NativeMethods.KEYBDINPUT
            {
                wVk = key,
                dwFlags = (release ? NativeMethods.KEYEVENTF_KEYUP : 0) |
                    (key is >= 0x21 and <= 0x2E and not 0x2C or 0x5B or 0x5C ? 0x0001u : 0)
            }
        }
    };
}
