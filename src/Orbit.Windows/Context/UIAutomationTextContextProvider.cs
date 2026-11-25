using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Windows.Context;

public class UIAutomationTextContextProvider : IContextProvider
{
    private readonly ILogger<UIAutomationTextContextProvider> _logger;

    public string ProviderId => "Native.UIAutomation.Text";
    public int Priority => 100;
    public IReadOnlyList<ContextType> SupportedTypes => [ContextType.TextSelection, ContextType.Url];

    public UIAutomationTextContextProvider(ILogger<UIAutomationTextContextProvider> logger)
    {
        _logger = logger;
    }

    public async Task<ContextCaptureResult> CaptureAsync(IntPtr targetHwnd, uint processId, CancellationToken ct = default)
    {
        if (targetHwnd == IntPtr.Zero)
        {
            return ContextCaptureResult.NoSelection(ProviderId);
        }

        return await Task.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                ct.ThrowIfCancellationRequested();

                // 1. Identify focused UI Automation element
                AutomationElement? element = null;
                try
                {
                    element = AutomationElement.FocusedElement;
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Could not acquire focused element, falling back to window root");
                }

                if (element == null)
                {
                    try
                    {
                        element = AutomationElement.FromHandle(targetHwnd);
                    }
                    catch (Exception ex)
                    {
                        return ContextCaptureResult.Unsupported($"Failed to attach to window: {ex.Message}", sw.ElapsedMilliseconds);
                    }
                }

                if (element == null || element.Current.ProcessId != processId ||
                    Orbit.Windows.Native.NativeMethods.GetForegroundWindow() != targetHwnd)
                {
                    return ContextCaptureResult.NoSelection(ProviderId, sw.ElapsedMilliseconds);
                }

                // 2. Security: Check if element is a password field
                try
                {
                    if (element.GetCurrentPropertyValue(AutomationElement.IsPasswordProperty) is bool isPass && isPass)
                    {
                        _logger.LogInformation("Focused element is a password field. Access denied for privacy.");
                        return new ContextCaptureResult
                        {
                            Status = ContextCaptureStatus.AccessDenied,
                            ErrorMessage = "Protected password field",
                            DurationMs = sw.ElapsedMilliseconds
                        };
                    }
                }
                catch (Exception ex) when (ex is ElementNotAvailableException or COMException or InvalidOperationException)
                {
                    _logger.LogDebug(ex, "Could not determine whether the focused element is protected");
                    return new ContextCaptureResult { Status = ContextCaptureStatus.AccessDenied };
                }

                // 3. Inspect TextPattern support
                object? patternObj = null;
                bool supportsText = false;
                TextPattern? textPattern = null;

                try
                {
                    supportsText = element.TryGetCurrentPattern(TextPattern.Pattern, out patternObj);
                    if (supportsText && patternObj is TextPattern tp)
                    {
                        textPattern = tp;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Error checking TextPattern on element");
                }

                // If element itself doesn't support TextPattern, check window root or parent
                if (!supportsText || textPattern == null)
                {
                    try
                    {
                        var root = AutomationElement.FromHandle(targetHwnd);
                        if (root != null && root.TryGetCurrentPattern(TextPattern.Pattern, out var rootPattern) && rootPattern is TextPattern rtp)
                        {
                            textPattern = rtp;
                            supportsText = true;
                        }
                    }
                    catch { }
                }

                if (!supportsText || textPattern == null)
                {
                    return ContextCaptureResult.Unsupported("Control does not implement TextPattern", sw.ElapsedMilliseconds);
                }

                // 4. Retrieve selection ranges
                TextPatternRange[]? ranges = null;
                try
                {
                    ranges = textPattern.GetSelection();
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "GetSelection threw exception");
                    return ContextCaptureResult.Failed(ex.Message, sw.ElapsedMilliseconds);
                }

                if (ranges == null || ranges.Length == 0)
                {
                    return ContextCaptureResult.NoSelection(ProviderId, sw.ElapsedMilliseconds);
                }

                // 5. Combine ranges and validate non-degenerate selection
                var sb = new StringBuilder();
                const int maxChars = 10000;

                foreach (var range in ranges)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        // Get text up to maxChars
                        string chunk = range.GetText(maxChars - sb.Length);
                        if (!string.IsNullOrEmpty(chunk))
                        {
                            if (sb.Length > 0) sb.Append(Environment.NewLine);
                            sb.Append(chunk);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogDebug(ex, "Error reading text from selection range");
                    }

                    if (sb.Length >= maxChars) break;
                }

                string selectedText = sb.ToString().Trim();

                if (string.IsNullOrEmpty(selectedText))
                {
                    // Empty or degenerate insertion-point range
                    return ContextCaptureResult.NoSelection(ProviderId, sw.ElapsedMilliseconds);
                }

                sw.Stop();
                var snapshot = new ContextSnapshot
                {
                    PrimaryContextType = ContextType.TextSelection,
                    ContextSource = ProviderId,
                    OriginalForegroundWindowHandle = targetHwnd,
                    OriginalProcessId = processId,
                    SelectedText = selectedText,
                    ContextConfidence = 1.0,
                    ProviderStatus = ContextCaptureStatus.Success
                };

                return ContextCaptureResult.Success(snapshot, sw.ElapsedMilliseconds);
            }
            catch (OperationCanceledException)
            {
                return ContextCaptureResult.Timeout(sw.ElapsedMilliseconds);
            }
            catch (ElementNotAvailableException ex)
            {
                return ContextCaptureResult.Unsupported($"Element not available: {ex.Message}", sw.ElapsedMilliseconds);
            }
            catch (COMException ex)
            {
                _logger.LogDebug(ex, "COMException during UI Automation capture");
                return ContextCaptureResult.Failed(ex.Message, sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Unexpected error in UI Automation capture");
                return ContextCaptureResult.Failed(ex.Message, sw.ElapsedMilliseconds);
            }
        }, ct);
    }
}
