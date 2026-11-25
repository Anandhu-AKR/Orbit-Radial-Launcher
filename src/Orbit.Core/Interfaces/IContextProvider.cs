using Orbit.Core.Models;

namespace Orbit.Core.Interfaces;

public interface IContextProvider
{
    string ProviderId { get; }
    int Priority { get; }
    IReadOnlyList<ContextType> SupportedTypes { get; }

    Task<ContextCaptureResult> CaptureAsync(IntPtr targetHwnd, uint processId, CancellationToken ct = default);
}
