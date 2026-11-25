using Orbit.Core.Models;

namespace Orbit.Core.Interfaces;

public interface IContextCoordinator
{
    void RegisterProvider(IContextProvider provider);
    IReadOnlyList<IContextProvider> GetRegisteredProviders();
    Task<ContextSnapshot> CaptureContextAsync(IntPtr foregroundHwnd, CancellationToken ct = default);

    Task<ContextSnapshot> CaptureContextAsync(WindowTarget target, Guid sessionId, CancellationToken ct = default);
}
