using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Windows;

namespace Orbit.Windows.Context;

public class ContextCoordinator : IContextCoordinator
{
    private readonly WindowActivationService _windows;
    private readonly SemaphoreSlim _captureGate = new(1, 1);
    private readonly List<IContextProvider> _providers = new();
    private readonly ForegroundCaptureService _foregroundService;
    private readonly IContextClassifier _classifier;
    private readonly ISettingsRepository _settingsRepo;
    private readonly ILogger<ContextCoordinator> _logger;

    public ContextCoordinator(
        ForegroundCaptureService foregroundService,
        WindowActivationService windows,
        IContextClassifier classifier,
        ISettingsRepository settingsRepo,
        IEnumerable<IContextProvider> providers,
        ILogger<ContextCoordinator> logger)
    {
        _foregroundService = foregroundService;
        _windows = windows;
        _classifier = classifier;
        _settingsRepo = settingsRepo;
        _logger = logger;

        foreach (var p in providers.OrderByDescending(p => p.Priority))
        {
            _providers.Add(p);
        }
    }

    public void RegisterProvider(IContextProvider provider)
    {
        _providers.Add(provider);
        _providers.Sort((a, b) => b.Priority.CompareTo(a.Priority));
    }

    public IReadOnlyList<IContextProvider> GetRegisteredProviders() => _providers.AsReadOnly();

    public Task<ContextSnapshot> CaptureContextAsync(IntPtr foregroundHwnd, CancellationToken ct = default) =>
        CaptureContextAsync(_windows.Capture(foregroundHwnd), Guid.NewGuid(), ct);

    public async Task<ContextSnapshot> CaptureContextAsync(WindowTarget target, Guid sessionId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var acquiredAt = DateTime.UtcNow;
        var winInfo = _foregroundService.CaptureWindow(_windows.IsValid(target) ? target.Handle : IntPtr.Zero);

        var fallbackSnapshot = new ContextSnapshot
        {
            PrimaryContextType = ContextType.None,
            ContextSource = "DefaultFallback",
            SessionId = sessionId,
            CapturedAt = acquiredAt,
            ExpiresAt = acquiredAt.AddSeconds(30),
            OriginalForegroundWindowHandle = target.Handle,
            OriginalProcessId = target.ProcessId,
            OriginalProcessName = winInfo.ProcessName,
            ApplicationTitle = winInfo.WindowTitle,
            CursorX = winInfo.CursorX,
            CursorY = winInfo.CursorY
        };

        if (!_windows.IsForeground(target))
            return fallbackSnapshot;

        var settings = await _settingsRepo.GetAsync();
        ct.ThrowIfCancellationRequested();
        var excluded = settings.ExcludedProcesses.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!settings.EnableContextAwareness || excluded.Contains(winInfo.ProcessName, StringComparer.OrdinalIgnoreCase) ||
            !_windows.IsForeground(target))
        {
            return fallbackSnapshot;
        }

        // 2. Query registered providers with bounded timeout
        int timeoutMs = settings.ContextCaptureTimeoutMs > 0 ? Math.Min(settings.ContextCaptureTimeoutMs, 2000) : 350;
        int textLimit = settings.ContextTextLengthLimit > 0 ? Math.Min(settings.ContextTextLengthLimit, 10_000) : 10_000;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(timeoutMs));

        foreach (var provider in _providers)
        {
            if (timeoutCts.IsCancellationRequested || !_windows.IsForeground(target)) break;
            if (!provider.SupportedTypes.Any(type => IsEnabled(type, settings))) continue;

            try
            {
                // Bound the wait and keep at most one provider running if a native call stalls.
                if (!_captureGate.Wait(0))
                    break;
                var result = await CaptureProviderAsync(provider, target, timeoutCts.Token)
                    .WaitAsync(timeoutCts.Token);
                ct.ThrowIfCancellationRequested();
                if (timeoutCts.IsCancellationRequested || !_windows.IsForeground(target))
                    break;
                if (result.Status == ContextCaptureStatus.AccessDenied)
                    return fallbackSnapshot;

                if (result.Status == ContextCaptureStatus.Success && result.Snapshot != null)
                {
                    var snapshot = result.Snapshot;
                    snapshot.SessionId = sessionId;
                    snapshot.CapturedAt = fallbackSnapshot.CapturedAt;
                    snapshot.ExpiresAt = fallbackSnapshot.ExpiresAt;
                    snapshot.OriginalForegroundWindowHandle = target.Handle;
                    snapshot.OriginalProcessId = target.ProcessId;
                    snapshot.OriginalProcessName = winInfo.ProcessName;
                    snapshot.ApplicationTitle = winInfo.WindowTitle;
                    snapshot.CursorX = winInfo.CursorX;
                    snapshot.CursorY = winInfo.CursorY;

                    // 3. Classify context using the classifier
                    var classifiedType = _classifier.Classify(
                        snapshot.SelectedText,
                        snapshot.SelectedFilePaths,
                        snapshot.SelectedFolderPath);

                    bool fromClipboard = snapshot.PrimaryContextType == ContextType.Clipboard;
                    if (classifiedType == ContextType.Url && !settings.EnableUrlDetection)
                        classifiedType = ContextType.TextSelection;
                    if (!IsEnabled(classifiedType, settings) &&
                        !(fromClipboard && settings.EnableClipboardContext && classifiedType == ContextType.TextSelection))
                        continue;
                    if (snapshot.SelectedText is { } selected && selected.Length > textLimit)
                    {
                        if (classifiedType == ContextType.Url) continue;
                        int limit = char.IsHighSurrogate(selected[textLimit - 1]) ? textLimit - 1 : textLimit;
                        snapshot.SelectedText = selected[..limit];
                    }

                    snapshot.PrimaryContextType = classifiedType;
                    snapshot.SelectedUrl = classifiedType == ContextType.Url &&
                        _classifier.IsValidUrl(snapshot.SelectedText ?? "", out var uri) ? uri!.ToString() : null;

                    _logger.LogInformation("Context captured successfully: Type={Type}, Source={Source}, Duration={Dur}ms",
                        snapshot.PrimaryContextType, snapshot.ContextSource, result.DurationMs);

                    return snapshot;
                }
            }
            catch (OperationCanceledException)
            {
                ct.ThrowIfCancellationRequested();
                _logger.LogDebug("Context capture timed out on provider {Id}", provider.ProviderId);
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Provider {Id} failed during capture", provider.ProviderId);
            }
        }

        ct.ThrowIfCancellationRequested();
        return fallbackSnapshot;
    }

    private static bool IsEnabled(ContextType type, UserSettings settings) => type switch
    {
        ContextType.TextSelection => settings.EnableTextSelectionDetection,
        ContextType.Url => settings.EnableUrlDetection,
        ContextType.FileSelection or ContextType.Folder => settings.EnableFileContext,
        ContextType.Clipboard => settings.EnableClipboardContext,
        ContextType.Application => true,
        _ => false
    };

    private async Task<ContextCaptureResult> CaptureProviderAsync(
        IContextProvider provider, WindowTarget target, CancellationToken ct)
    {
        try
        {
            return await provider.CaptureAsync(target.Handle, target.ProcessId, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return ContextCaptureResult.Timeout(0);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Provider {Id} failed during capture", provider.ProviderId);
            return ContextCaptureResult.Failed("Context provider failed.");
        }
        finally
        {
            _captureGate.Release();
        }
    }
}
