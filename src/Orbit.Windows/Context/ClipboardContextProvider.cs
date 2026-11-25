using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Windows.Context;

public class ClipboardContextProvider : IContextProvider
{
    private readonly IClipboardService _clipboardService;
    private readonly ISettingsRepository _settingsRepo;
    private readonly ILogger<ClipboardContextProvider> _logger;

    public string ProviderId => "Native.Windows.Clipboard";
    public int Priority => 10;
    public IReadOnlyList<ContextType> SupportedTypes => [ContextType.Clipboard];

    public ClipboardContextProvider(
        IClipboardService clipboardService,
        ISettingsRepository settingsRepo,
        ILogger<ClipboardContextProvider> logger)
    {
        _clipboardService = clipboardService;
        _settingsRepo = settingsRepo;
        _logger = logger;
    }

    public async Task<ContextCaptureResult> CaptureAsync(IntPtr targetHwnd, uint processId, CancellationToken ct = default)
    {
        var settings = await _settingsRepo.GetAsync();
        if (!settings.EnableClipboardContext)
        {
            return ContextCaptureResult.Unsupported("Clipboard context detection disabled in settings");
        }

        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            string? text = await _clipboardService.GetTextAsync();
            sw.Stop();

            if (string.IsNullOrWhiteSpace(text))
            {
                return ContextCaptureResult.NoSelection(ProviderId, sw.ElapsedMilliseconds);
            }

            var snapshot = new ContextSnapshot
            {
                PrimaryContextType = ContextType.Clipboard,
                ContextSource = ProviderId,
                OriginalForegroundWindowHandle = targetHwnd,
                OriginalProcessId = processId,
                SelectedText = text.Trim(),
                ContextConfidence = 0.8,
                ProviderStatus = ContextCaptureStatus.Success
            };

            return ContextCaptureResult.Success(snapshot, sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reading clipboard context");
            return ContextCaptureResult.Failed(ex.Message, sw.ElapsedMilliseconds);
        }
    }
}
