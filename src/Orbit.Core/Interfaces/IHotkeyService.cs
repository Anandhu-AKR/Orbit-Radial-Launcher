using Orbit.Core.Models;

namespace Orbit.Core.Interfaces;

public interface IHotkeyService : IDisposable
{
    event EventHandler<HotkeyBinding>? HotkeyPressed;
    bool Register(HotkeyBinding binding);
    bool Unregister(HotkeyBinding binding);
    void UnregisterAll();
    bool IsRegistered(HotkeyBinding binding);
    IReadOnlyList<HotkeyBinding> GetRegisteredHotkeys();
    void SetEnabled(bool enabled);
}
