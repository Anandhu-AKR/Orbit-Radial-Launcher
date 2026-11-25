using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Extensions.Logging;
using Orbit.Core.Models;
using Orbit.Windows.Native;

namespace Orbit.Windows.Windows;

public class WindowEnumerationService
{
    private readonly ILogger<WindowEnumerationService> _logger;

    public WindowEnumerationService(ILogger<WindowEnumerationService> logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<WindowItem> GetOpenWindows(string excludedProcesses = "orbit;taskmgr;shellexperiencehost")
    {
        var result = new List<WindowItem>();
        var exclusions = new HashSet<string>(
            excludedProcesses.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hWnd)) return true;

            int len = NativeMethods.GetWindowTextLength(hWnd);
            if (len == 0) return true;

            var sb = new StringBuilder(len + 1);
            NativeMethods.GetWindowText(hWnd, sb, sb.Capacity);
            string title = sb.ToString().Trim();
            if (string.IsNullOrEmpty(title)) return true;

            // Filter out tool windows
            long exStyle = (long)NativeMethods.GetWindowLongPtr(hWnd, NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0) return true;

            // Ensure window has dimensions
            if (!NativeMethods.GetWindowRect(hWnd, out var rect)) return true;
            if (rect.Right - rect.Left <= 10 || rect.Bottom - rect.Top <= 10) return true;

            uint threadId = NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
            if (threadId == 0 || pid == (uint)Environment.ProcessId) return true;
            string processName = "Unknown";
            string exePath = "";

            try
            {
                using var proc = Process.GetProcessById((int)pid);
                processName = proc.ProcessName;
                try { exePath = proc.MainModule?.FileName ?? ""; } catch { }
            }
            catch { }

            if (exclusions.Contains(processName)) return true;

            bool isMinimized = NativeMethods.IsIconic(hWnd);

            result.Add(new WindowItem
            {
                Handle = hWnd,
                Title = title,
                ProcessName = processName,
                ExecutablePath = exePath,
                ProcessId = pid,
                ThreadId = threadId,
                IsMinimized = isMinimized,
                IconGlyph = GetGlyphForProcess(processName)
            });

            return true;
        }, IntPtr.Zero);

        return result;
    }

    private static string GetGlyphForProcess(string processName)
    {
        string p = processName.ToLowerInvariant();
        if (p.Contains("code")) return "\uE943"; // Developer
        if (p.Contains("chrome") || p.Contains("edge") || p.Contains("brave") || p.Contains("firefox")) return "\uE774"; // Browser
        if (p.Contains("explorer")) return "\uE838"; // Folder
        if (p.Contains("terminal") || p.Contains("powershell") || p.Contains("cmd")) return "\uE756"; // Terminal
        if (p.Contains("notepad") || p.Contains("word") || p.Contains("text")) return "\uE8C8"; // Text
        return "\uE737"; // Generic window
    }
}
