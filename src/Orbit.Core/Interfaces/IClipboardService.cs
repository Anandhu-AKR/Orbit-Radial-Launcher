using Orbit.Core.Models;

namespace Orbit.Core.Interfaces;

public interface IClipboardService
{
    Task<string?> GetTextAsync();
    Task SetTextAsync(string text, CancellationToken ct = default);
    Task<ActionResult> PasteAsync(string text, WindowTarget target, CancellationToken ct = default);
    Task ClearAsync();
}
