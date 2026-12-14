using System.Windows.Automation;
using Orbit.Windows.Windows;

namespace Orbit.Windows.Context;

public sealed record BrowserTabEntry(
    int Index,
    string Title,
    bool IsActive,
    IntPtr WindowHandle,
    AutomationElement? Element);

/// <summary>
/// Reads live open tabs from the target browser window via Windows UI Automation
/// with a strict bounded timeout and open-window fallback.
/// </summary>
public static class BrowserTabService
{
    public static async Task<IReadOnlyList<BrowserTabEntry>> GetTabsAsync(
        IntPtr targetHwnd,
        string processName,
        WindowEnumerationService? windowEnum = null,
        int timeoutMs = 320,
        CancellationToken ct = default)
    {
        if (targetHwnd == IntPtr.Zero) return [];

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Math.Clamp(timeoutMs, 100, 1000));

        try
        {
            var uiaTask = Task.Run(() => ReadViaUiAutomation(targetHwnd, cts.Token), cts.Token);
            var tabs = await uiaTask.WaitAsync(cts.Token);
            if (tabs.Count > 0) return tabs;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }
        catch
        {
        }

        // Fallback: enumerate visible windows belonging to the same browser process
        if (windowEnum != null && !string.IsNullOrWhiteSpace(processName))
        {
            var windows = windowEnum.GetOpenWindows()
                .Where(w => string.Equals(w.ProcessName, processName, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var fallback = new List<BrowserTabEntry>(windows.Count);
            for (int i = 0; i < windows.Count; i++)
            {
                fallback.Add(new BrowserTabEntry(
                    i + 1,
                    CleanTabTitle(windows[i].Title),
                    windows[i].Handle == targetHwnd,
                    windows[i].Handle,
                    null));
            }
            return fallback;
        }

        return [];
    }

    public static bool TrySelectTab(BrowserTabEntry tab)
    {
        if (tab.Element == null) return false;
        try
        {
            if (tab.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var pat) &&
                pat is SelectionItemPattern sel)
            {
                sel.Select();
                return true;
            }
        }
        catch
        {
        }
        return false;
    }

    private static List<BrowserTabEntry> ReadViaUiAutomation(IntPtr hwnd, CancellationToken ct)
    {
        var result = new List<BrowserTabEntry>();
        var root = AutomationElement.FromHandle(hwnd);
        if (root == null) return result;

        var cond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem);
        var items = root.FindAll(TreeScope.Descendants, cond);
        if (items == null || items.Count == 0) return result;

        int index = 1;
        for (int i = 0; i < items.Count && result.Count < 24; i++)
        {
            if (ct.IsCancellationRequested) break;
            var el = items[i];
            string rawName;
            try { rawName = el.Current.Name ?? string.Empty; }
            catch { continue; }

            var title = CleanTabTitle(rawName);
            if (string.IsNullOrWhiteSpace(title)) continue;
            if (title.Equals("New Tab", StringComparison.OrdinalIgnoreCase) && result.Count > 12) continue;

            bool isSelected = false;
            try
            {
                if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var pat) &&
                    pat is SelectionItemPattern sel)
                {
                    isSelected = sel.Current.IsSelected;
                }
            }
            catch { }

            result.Add(new BrowserTabEntry(index++, title, isSelected, hwnd, el));
        }

        return result;
    }

    private static string CleanTabTitle(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var clean = raw.Trim();
        string[] suffixes =
        [
            " - Google Chrome",
            " - Microsoft Edge",
            " - Brave",
            " - Mozilla Firefox",
            " - Vivaldi",
            " - Opera",
            " - Audio playing",
            " - Muted"
        ];
        foreach (var suffix in suffixes)
        {
            if (clean.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                clean = clean[..^suffix.Length].Trim();
        }
        return clean;
    }
}
