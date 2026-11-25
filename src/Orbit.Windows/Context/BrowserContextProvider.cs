using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Windows.Context;

public class BrowserContextProvider : IContextProvider
{
    private readonly ILogger<BrowserContextProvider> _logger;

    public string ProviderId => "Browser.Extension.Bridge";
    public int Priority => 85;
    public IReadOnlyList<ContextType> SupportedTypes => [ContextType.Url, ContextType.TextSelection];

    private static readonly HashSet<string> BrowserProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "brave", "vivaldi", "firefox", "opera"
    };

    public BrowserContextProvider(ILogger<BrowserContextProvider> logger)
    {
        _logger = logger;
    }

    public async Task<ContextCaptureResult> CaptureAsync(IntPtr targetHwnd, uint processId, CancellationToken ct = default)
    {
        if (targetHwnd == IntPtr.Zero) return ContextCaptureResult.NoSelection(ProviderId);

        return await Task.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                string procName = string.Empty;
                try
                {
                    using var proc = Process.GetProcessById((int)processId);
                    procName = proc.ProcessName;
                }
                catch
                {
                    return ContextCaptureResult.Unsupported("Process inaccessible", sw.ElapsedMilliseconds);
                }

                if (!BrowserProcesses.Contains(procName))
                {
                    return ContextCaptureResult.Unsupported($"Not a supported browser ({procName})", sw.ElapsedMilliseconds);
                }

                // If native messaging host or local IPC bridge has an active connection, query it
                // For desktop V1 native integration, UI Automation Text Provider extracts browser selection
                _logger.LogDebug("Target is browser {Browser}. Native messaging bridge ready for active extension requests.", procName);

                sw.Stop();
                return ContextCaptureResult.Unsupported("Browser extension native host awaiting active query", sw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                return ContextCaptureResult.Failed(ex.Message, sw.ElapsedMilliseconds);
            }
        }, ct);
    }
}
