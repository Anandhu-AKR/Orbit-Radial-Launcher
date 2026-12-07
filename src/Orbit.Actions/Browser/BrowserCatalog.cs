namespace Orbit.Actions.Browser;

public enum BrowserFamily
{
    Unknown = 0,
    Chromium,
    Firefox
}

public enum BrowserCategory
{
    Primary,
    TabManagement,
    Navigation,
    PageControls,
    Zoom,
    Utilities,
    Developer,
    WindowPrivacy
}

public sealed record BrowserProfile(
    string ProcessName,
    string DisplayName,
    BrowserFamily Family,
    string AccentColor = "#3B82F6");

public sealed record BrowserActionDefinition(
    string Id,
    string Name,
    string ShortLabel,
    string Description,
    string IconGlyph,
    BrowserCategory Category,
    ushort[] ChromiumKeys,
    ushort[]? FirefoxKeys = null,
    bool SupportedOnChromium = true,
    bool SupportedOnFirefox = true);

/// <summary>
/// Centralized browser detection, capability resolution, and shortcut mapping
/// for Orbit's native application-specific browser contextual controls.
/// </summary>
public static class BrowserCatalog
{
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_SHIFT = 0x10;
    private const ushort VK_ALT = 0x12;
    private const ushort VK_TAB = 0x09;
    private const ushort VK_LEFT = 0x25;
    private const ushort VK_RIGHT = 0x27;
    private const ushort VK_HOME = 0x24;
    private const ushort VK_END = 0x23;
    private const ushort VK_ESCAPE = 0x1B;
    private const ushort VK_PLUS = 0xBB;
    private const ushort VK_MINUS = 0xBD;
    private const ushort VK_F11 = 0x7A;
    private const ushort VK_F12 = 0x7B;

    private static readonly Dictionary<string, BrowserProfile> SupportedBrowsers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = new("chrome", "Google Chrome", BrowserFamily.Chromium, "#4285F4"),
        ["msedge"] = new("msedge", "Microsoft Edge", BrowserFamily.Chromium, "#0078D4"),
        ["brave"] = new("brave", "Brave", BrowserFamily.Chromium, "#FB542B"),
        ["vivaldi"] = new("vivaldi", "Vivaldi", BrowserFamily.Chromium, "#EF3939"),
        ["opera"] = new("opera", "Opera", BrowserFamily.Chromium, "#FF1B2D"),
        ["opera_gx"] = new("opera_gx", "Opera GX", BrowserFamily.Chromium, "#FA1E4E"),
        ["operagx"] = new("operagx", "Opera GX", BrowserFamily.Chromium, "#FA1E4E"),
        ["chromium"] = new("chromium", "Chromium", BrowserFamily.Chromium, "#3B82F6"),
        ["firefox"] = new("firefox", "Mozilla Firefox", BrowserFamily.Firefox, "#FF7139")
    };

    public static readonly IReadOnlyList<BrowserActionDefinition> AllActions =
    [
        // Primary & Tab Management
        new("browser.page.reload", "Reload Page", "Reload", "Reload the current page (Ctrl+R)", "\uE72C", BrowserCategory.Primary, [VK_CONTROL, 0x52]),
        new("browser.tab.new", "New Tab", "New Tab", "Open a new browser tab (Ctrl+T)", "\uE710", BrowserCategory.Primary, [VK_CONTROL, 0x54]),
        new("browser.tab.next", "Next Tab", "Next Tab", "Switch to the next tab (Ctrl+Tab)", "\uE72A", BrowserCategory.Primary, [VK_CONTROL, VK_TAB]),
        new("browser.tab.close", "Close Tab", "Close", "Close the active tab (Ctrl+W)", "\uE711", BrowserCategory.Primary, [VK_CONTROL, 0x57]),
        new("browser.tab.restore", "Restore Closed Tab", "Restore", "Reopen the last closed tab (Ctrl+Shift+T)", "\uE7A7", BrowserCategory.Primary, [VK_CONTROL, VK_SHIFT, 0x54]),
        new("browser.navigation.back", "Go Back", "Back", "Navigate back (Alt+Left)", "\uE72B", BrowserCategory.Primary, [VK_ALT, VK_LEFT]),
        new("browser.tab.previous", "Previous Tab", "Prev Tab", "Switch to the previous tab (Ctrl+Shift+Tab)", "\uE72B", BrowserCategory.Primary, [VK_CONTROL, VK_SHIFT, VK_TAB]),

        new("browser.tab.last", "Last Tab", "Last Tab", "Jump to the last tab (Ctrl+9)", "\uE893", BrowserCategory.TabManagement, [VK_CONTROL, 0x39]),
        new("browser.tab.search", "Tab Search", "Find Tab", "Search open tabs (Ctrl+Shift+A, Chromium)", "\uE721", BrowserCategory.TabManagement, [VK_CONTROL, VK_SHIFT, 0x41], SupportedOnFirefox: false),
        new("browser.tab.1", "Tab 1", "Tab 1", "Switch to tab 1 (Ctrl+1)", "\uE737", BrowserCategory.TabManagement, [VK_CONTROL, 0x31]),
        new("browser.tab.2", "Tab 2", "Tab 2", "Switch to tab 2 (Ctrl+2)", "\uE737", BrowserCategory.TabManagement, [VK_CONTROL, 0x32]),

        // Navigation & Page Controls
        new("browser.navigation.forward", "Go Forward", "Forward", "Navigate forward (Alt+Right)", "\uE72A", BrowserCategory.Navigation, [VK_ALT, VK_RIGHT]),
        new("browser.navigation.address", "Focus Address Bar", "Address", "Focus the URL/address bar (Ctrl+L)", "\uE70F", BrowserCategory.Navigation, [VK_CONTROL, 0x4C]),
        new("browser.navigation.home", "Home Page", "Home", "Open browser home page (Alt+Home)", "\uE80F", BrowserCategory.Navigation, [VK_ALT, VK_HOME]),
        new("browser.page.hard_reload", "Hard Reload", "Hard Reload", "Reload bypassing cache (Ctrl+Shift+R)", "\uE72C", BrowserCategory.PageControls, [VK_CONTROL, VK_SHIFT, 0x52]),
        new("browser.page.stop", "Stop Loading", "Stop", "Stop loading the current page (Esc)", "\uE71A", BrowserCategory.PageControls, [VK_ESCAPE]),
        new("browser.page.find", "Find in Page", "Find", "Open find bar (Ctrl+F)", "\uE721", BrowserCategory.PageControls, [VK_CONTROL, 0x46]),
        new("browser.page.print", "Print Page", "Print", "Open print dialog (Ctrl+P)", "\uE749", BrowserCategory.PageControls, [VK_CONTROL, 0x50]),
        new("browser.page.save", "Save Page", "Save Page", "Save page to disk (Ctrl+S)", "\uE74E", BrowserCategory.PageControls, [VK_CONTROL, 0x53]),
        new("browser.page.fullscreen", "Toggle Fullscreen", "Fullscreen", "Toggle fullscreen mode (F11)", "\uE740", BrowserCategory.PageControls, [VK_F11]),

        // Zoom
        new("browser.zoom.in", "Zoom In", "Zoom +", "Increase page zoom (Ctrl+Plus)", "\uE8A3", BrowserCategory.Zoom, [VK_CONTROL, VK_PLUS]),
        new("browser.zoom.out", "Zoom Out", "Zoom -", "Decrease page zoom (Ctrl+Minus)", "\uE71F", BrowserCategory.Zoom, [VK_CONTROL, VK_MINUS]),
        new("browser.zoom.reset", "Reset Zoom", "Reset 100%", "Reset page zoom to 100% (Ctrl+0)", "\uE72C", BrowserCategory.Zoom, [VK_CONTROL, 0x30]),

        // Utilities & Privacy
        new("browser.utility.downloads", "Downloads", "Downloads", "Open downloads manager (Ctrl+J)", "\uE896", BrowserCategory.Utilities, [VK_CONTROL, 0x4A]),
        new("browser.utility.history", "History", "History", "Open browsing history (Ctrl+H)", "\uE81C", BrowserCategory.Utilities, [VK_CONTROL, 0x48]),
        new("browser.utility.bookmarks", "Bookmarks Manager", "Bookmarks", "Open bookmarks manager (Ctrl+Shift+O)", "\uE728", BrowserCategory.Utilities, [VK_CONTROL, VK_SHIFT, 0x4F]),
        new("browser.utility.bookmark_page", "Bookmark Page", "Bookmark", "Bookmark the current page (Ctrl+D)", "\uE734", BrowserCategory.Utilities, [VK_CONTROL, 0x44]),
        new("browser.window.new", "New Window", "New Win", "Open a new browser window (Ctrl+N)", "\uE8A7", BrowserCategory.WindowPrivacy, [VK_CONTROL, 0x4E]),
        new("browser.window.private", "Private Window", "Private", "Open Incognito / Private window", "\uE72E", BrowserCategory.WindowPrivacy, [VK_CONTROL, VK_SHIFT, 0x4E], FirefoxKeys: [VK_CONTROL, VK_SHIFT, 0x50]),

        // Developer Tools
        new("browser.developer.devtools", "Developer Tools", "DevTools", "Toggle Developer Tools (F12)", "\uE943", BrowserCategory.Developer, [VK_F12]),
        new("browser.developer.inspect", "Inspect Element", "Inspect", "Inspect element mode (Ctrl+Shift+C)", "\uE721", BrowserCategory.Developer, [VK_CONTROL, VK_SHIFT, 0x43]),
        new("browser.developer.view_source", "View Source", "Source", "View page source (Ctrl+U)", "\uE943", BrowserCategory.Developer, [VK_CONTROL, 0x55])
    ];

    private static readonly Dictionary<string, BrowserActionDefinition> ById =
        AllActions.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);

    public static BrowserProfile? Detect(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return null;
        var clean = Path.GetFileNameWithoutExtension(processName.Trim());
        return SupportedBrowsers.TryGetValue(clean, out var profile) ? profile : null;
    }

    public static bool IsSupported(BrowserActionDefinition action, BrowserProfile profile) =>
        profile.Family switch
        {
            BrowserFamily.Chromium => action.SupportedOnChromium,
            BrowserFamily.Firefox => action.SupportedOnFirefox,
            _ => false
        };

    public static ushort[]? ResolveShortcut(string actionId, BrowserProfile profile)
    {
        if (!ById.TryGetValue(actionId, out var def) || !IsSupported(def, profile))
            return null;

        return profile.Family == BrowserFamily.Firefox && def.FirefoxKeys != null
            ? def.FirefoxKeys
            : def.ChromiumKeys;
    }

    public static BrowserActionDefinition? FindById(string actionId) =>
        ById.GetValueOrDefault(actionId);

    public static IReadOnlyList<BrowserActionDefinition> GetByCategory(BrowserCategory category, BrowserProfile profile) =>
        AllActions.Where(a => a.Category == category && IsSupported(a, profile)).ToArray();

    /// <summary>
    /// Default 7 primary clockwise sectors (North through West); North-West is "More" in the radial UI.
    /// </summary>
    public static readonly string[] DefaultPrimaryRingIds =
    [
        "browser.page.reload",
        "browser.tab.new",
        "browser.tab.next",
        "browser.tab.close",
        "browser.tab.restore",
        "browser.navigation.back",
        "browser.tab.previous"
    ];
}
