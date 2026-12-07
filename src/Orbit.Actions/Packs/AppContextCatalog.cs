namespace Orbit.Actions.Packs;

public enum AppPackId
{
    FileExplorer,
    Developer,
    Terminal,
    Documents,
    Spreadsheets,
    Presentations,
    PdfReader,
    MediaPlayer,
    Creative,
    Blender,
    Communication,
    Desktop
}

public sealed record AppPackAction(
    string Id,
    string Name,
    string ShortLabel,
    string Category,
    string IconGlyph,
    ushort[] Keys,
    bool IsDestructive = false);

public sealed record AppPackRotary(
    string Id,
    string Title,
    string ShortLabel,
    string IconGlyph,
    ushort[] IncreaseKeys,
    ushort[] DecreaseKeys,
    ushort[]? ResetKeys,
    string IncreaseLabel,
    string DecreaseLabel,
    string ResetLabel = "Reset",
    string IdleLabel = "Dial");

public sealed record AppContextPack(
    AppPackId PackId,
    string Name,
    string Badge,
    string AccentColor,
    IReadOnlyList<AppPackAction> PrimaryActions,
    IReadOnlyList<AppPackAction> SecondaryActions,
    IReadOnlyList<AppPackRotary> RotaryControls);

/// <summary>
/// Centralized application-specific contextual control pack registry.
/// Complements BrowserCatalog using the same focus-safe shortcut & rotary architecture.
/// </summary>
public static class AppContextCatalog
{
    private const ushort VK_SHIFT = 0x10;
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_ALT = 0x12;
    private const ushort VK_WIN = 0x5B;
    private const ushort VK_TAB = 0x09;
    private const ushort VK_RETURN = 0x0D;
    private const ushort VK_ESCAPE = 0x1B;
    private const ushort VK_SPACE = 0x20;
    private const ushort VK_PRIOR = 0x21; // Page Up
    private const ushort VK_NEXT = 0x22;  // Page Down
    private const ushort VK_END = 0x23;
    private const ushort VK_HOME = 0x24;
    private const ushort VK_LEFT = 0x25;
    private const ushort VK_UP = 0x26;
    private const ushort VK_RIGHT = 0x27;
    private const ushort VK_DOWN = 0x28;
    private const ushort VK_F2 = 0x71;
    private const ushort VK_F3 = 0x72;
    private const ushort VK_F5 = 0x74;
    private const ushort VK_F11 = 0x7A;
    private const ushort VK_F12 = 0x7B;
    private const ushort VK_PLUS = 0xBB;
    private const ushort VK_MINUS = 0xBD;
    private const ushort VK_OEM_PERIOD = 0xBE;
    private const ushort VK_OEM_3 = 0xC0; // `
    private const ushort VK_OEM_4 = 0xDB; // [
    private const ushort VK_OEM_6 = 0xDD; // ]

    public static AppContextPack? Detect(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return null;
        var proc = Path.GetFileNameWithoutExtension(processName.Trim()).ToLowerInvariant();

        return proc switch
        {
            "explorer" => BuildExplorerPack(),
            "code" or "cursor" or "windsurf" => BuildVsCodePack(proc),
            "devenv" => BuildVisualStudioPack(),
            "idea64" or "pycharm64" or "clion64" or "rider64" or "studio64" => BuildJetBrainsPack(proc),
            "windowsterminal" or "wt" => BuildWindowsTerminalPack(),
            "powershell" or "pwsh" or "cmd" => BuildConsolePack(proc),
            "winword" or "soffice.bin" => BuildRichDocumentPack(proc),
            "notepad" or "notepad++" => BuildPlainDocumentPack(proc),
            "excel" or "scalc" => BuildSpreadsheetPack(proc),
            "powerpnt" or "simpress" => BuildPresentationPack(proc),
            "acrobat" or "acrord32" or "sumatrapdf" or "foxitpdfreader" or "foxitreader" => BuildPdfPack(proc),
            "vlc" or "potplayermini64" or "potplayermini" or "wmplayer" or "microsoft.media.player" => BuildMediaPack(proc),
            "photoshop" or "illustrator" => BuildAdobeCreativePack(proc),
            "gimp-2.10" or "gimp" or "krita" => BuildOpenCreativePack(proc),
            "blender" => BuildBlenderPack(),
            "ms-teams" or "teams" or "slack" or "discord" or "zoom" => BuildCommunicationPack(proc),
            _ => null
        };
    }

    public static AppContextPack GetDesktopPack() => new(
        AppPackId.Desktop,
        "Windows Desktop",
        "DESKTOP",
        "#0EA5E9",
        [
            new("desk.task_view", "Task View", "Task View", "Desktop", "\uE7C4", [VK_WIN, VK_TAB]),
            new("desk.prev", "Previous Desktop", "Prev Desk", "Desktop", "\uE72B", [VK_WIN, VK_CONTROL, VK_LEFT]),
            new("desk.next", "Next Desktop", "Next Desk", "Desktop", "\uE72A", [VK_WIN, VK_CONTROL, VK_RIGHT]),
            new("desk.new", "New Desktop", "New Desk", "Desktop", "\uE710", [VK_WIN, VK_CONTROL, 0x44]),
            new("desk.search", "Windows Search", "Search", "Desktop", "\uE721", [VK_WIN, 0x53]),
            new("desk.settings", "Windows Settings", "Settings", "Desktop", "\uE713", [VK_WIN, 0x49]),
            new("desk.quick", "Quick Settings", "Quick", "Desktop", "\uE71D", [VK_WIN, 0x41])
        ],
        [
            new("desk.explorer", "File Explorer", "Explorer", "Utilities", "\uE8B7", [VK_WIN, 0x45]),
            new("desk.run", "Run Dialog", "Run", "Utilities", "\uE756", [VK_WIN, 0x52]),
            new("desk.notifications", "Notification Center", "Alerts", "Utilities", "\uE7E7", [VK_WIN, 0x4E]),
            new("desk.snip", "Snipping Tool", "Snip", "Utilities", "\uE8D2", [VK_WIN, VK_SHIFT, 0x53]),
            new("desk.emoji", "Emoji Picker", "Emoji", "Utilities", "\uE76E", [VK_WIN, VK_OEM_PERIOD]),
            new("desk.close_desk", "Close Virtual Desktop", "Close Desk", "Desktop", "\uE711", [VK_WIN, VK_CONTROL, 0x73], IsDestructive: true)
        ],
        [
            new("desk.rotary", "Virtual Desktops", "Desktops", "\uE7C4", [VK_WIN, VK_CONTROL, VK_RIGHT], [VK_WIN, VK_CONTROL, VK_LEFT], null, "Next →", "← Prev", IdleLabel: "Desktops")
        ]);

    private static AppContextPack BuildExplorerPack() => new(
        AppPackId.FileExplorer,
        "File Explorer",
        "EXPLORER",
        "#F59E0B",
        [
            new("exp.back", "Back", "Back", "Navigation", "\uE72B", [VK_ALT, VK_LEFT]),
            new("exp.forward", "Forward", "Forward", "Navigation", "\uE72A", [VK_ALT, VK_RIGHT]),
            new("exp.up", "Parent Folder", "Up", "Navigation", "\uE74A", [VK_ALT, VK_UP]),
            new("exp.refresh", "Refresh", "Refresh", "View", "\uE72C", [VK_F5]),
            new("exp.new_folder", "New Folder", "New Folder", "Files", "\uE8F4", [VK_CONTROL, VK_SHIFT, 0x4E]),
            new("exp.rename", "Rename", "Rename", "Files", "\uE8AC", [VK_F2]),
            new("exp.copy_path", "Copy Path", "Copy Path", "Files", "\uE8C8", [VK_CONTROL, VK_SHIFT, 0x43])
        ],
        [
            new("exp.new_tab", "New Tab", "New Tab", "Tabs", "\uE710", [VK_CONTROL, 0x54]),
            new("exp.close_tab", "Close Tab", "Close Tab", "Tabs", "\uE711", [VK_CONTROL, 0x57]),
            new("exp.next_tab", "Next Tab", "Next Tab", "Tabs", "\uE72A", [VK_CONTROL, VK_TAB]),
            new("exp.prev_tab", "Previous Tab", "Prev Tab", "Tabs", "\uE72B", [VK_CONTROL, VK_SHIFT, VK_TAB]),
            new("exp.address", "Address Bar", "Address", "Navigation", "\uE70F", [VK_ALT, 0x44]),
            new("exp.search", "Search Folder", "Search", "Navigation", "\uE721", [VK_CONTROL, 0x46]),
            new("exp.properties", "Properties", "Properties", "Files", "\uE946", [VK_ALT, VK_RETURN]),
            new("exp.preview", "Preview Pane", "Preview", "View", "\uE8A0", [VK_ALT, 0x50]),
            new("exp.details", "Details View", "Details", "View", "\uE8FD", [VK_CONTROL, VK_SHIFT, 0x36]),
            new("exp.large_icons", "Large Icons", "Large Icons", "View", "\uE8A9", [VK_CONTROL, VK_SHIFT, 0x32]),
            new("exp.select_all", "Select All", "Select All", "Files", "\uE8B3", [VK_CONTROL, 0x41])
        ],
        [
            new("exp.zoom", "Icon Size", "Icon Size", "\uE8A9", [VK_CONTROL, VK_SHIFT, 0x32], [VK_CONTROL, VK_SHIFT, 0x36], null, "Larger", "Details", IdleLabel: "View")
        ]);

    private static AppContextPack BuildVsCodePack(string proc) => new(
        AppPackId.Developer,
        proc == "cursor" ? "Cursor" : proc == "windsurf" ? "Windsurf" : "VS Code",
        "IDE",
        "#007ACC",
        [
            new("ide.run", "Run Without Debug", "Run", "Run", "\uE768", [VK_CONTROL, VK_F5]),
            new("ide.debug", "Start Debugging", "Debug", "Run", "\uEBE8", [VK_F5]),
            new("ide.terminal", "Toggle Terminal", "Terminal", "Project", "\uE756", [VK_CONTROL, VK_OEM_3]),
            new("ide.save", "Save File", "Save", "Editor", "\uE74E", [VK_CONTROL, 0x53]),
            new("ide.prev_tab", "Previous Editor", "Prev Tab", "Editor", "\uE72B", [VK_CONTROL, VK_PRIOR]),
            new("ide.next_tab", "Next Editor", "Next Tab", "Editor", "\uE72A", [VK_CONTROL, VK_NEXT]),
            new("ide.format", "Format Document", "Format", "Editor", "\uE943", [VK_SHIFT, VK_ALT, 0x46])
        ],
        [
            new("ide.palette", "Command Palette", "Palette", "Project", "\uE756", [VK_CONTROL, VK_SHIFT, 0x50]),
            new("ide.quick_open", "Go to File", "Go File", "Editor", "\uE721", [VK_CONTROL, 0x50]),
            new("ide.find_files", "Find in Project", "Find All", "Editor", "\uE721", [VK_CONTROL, VK_SHIFT, 0x46]),
            new("ide.sidebar", "Toggle Sidebar", "Sidebar", "Project", "\uE8A0", [VK_CONTROL, 0x42]),
            new("ide.problems", "Problems Panel", "Problems", "Project", "\uE7BA", [VK_CONTROL, VK_SHIFT, 0x4D]),
            new("ide.git", "Source Control", "Git", "Git", "\uE8AD", [VK_CONTROL, VK_SHIFT, 0x47]),
            new("ide.comment", "Toggle Comment", "Comment", "Editor", "\uE8F2", [VK_CONTROL, 0xBF]),
            new("ide.rename", "Rename Symbol", "Rename", "Editor", "\uE8AC", [VK_F2]),
            new("ide.goto_def", "Go to Definition", "Go Def", "Editor", "\uE8A7", [VK_F12]),
            new("ide.save_all", "Save All", "Save All", "Editor", "\uE74E", [VK_CONTROL, 0x4B, 0x53]),
            new("ide.close_tab", "Close Editor", "Close", "Editor", "\uE711", [VK_CONTROL, 0x57])
        ],
        [
            new("ide.tabs", "Editor Switcher", "Editors", "\uE737", [VK_CONTROL, VK_NEXT], [VK_CONTROL, VK_PRIOR], null, "Next →", "← Prev", IdleLabel: "Editors"),
            new("ide.font", "Editor Zoom", "Zoom", "\uE8A3", [VK_CONTROL, VK_PLUS], [VK_CONTROL, VK_MINUS], [VK_CONTROL, 0x30], "Zoom +", "Zoom -", "100%", "Zoom")
        ]);

    private static AppContextPack BuildVisualStudioPack() => new(
        AppPackId.Developer,
        "Visual Studio",
        "VS IDE",
        "#68217A",
        [
            new("vs.run", "Run Without Debug", "Run", "Run", "\uE768", [VK_CONTROL, VK_F5]),
            new("vs.debug", "Start Debugging", "Debug", "Run", "\uEBE8", [VK_F5]),
            new("vs.build", "Build Solution", "Build", "Project", "\uE90F", [VK_CONTROL, VK_SHIFT, 0x42]),
            new("vs.save", "Save File", "Save", "Editor", "\uE74E", [VK_CONTROL, 0x53]),
            new("vs.prev_tab", "Previous Tab", "Prev Tab", "Editor", "\uE72B", [VK_CONTROL, VK_ALT, VK_PRIOR]),
            new("vs.next_tab", "Next Tab", "Next Tab", "Editor", "\uE72A", [VK_CONTROL, VK_ALT, VK_NEXT]),
            new("vs.find", "Quick Find", "Find", "Editor", "\uE721", [VK_CONTROL, 0x46])
        ],
        [
            new("vs.save_all", "Save All", "Save All", "Editor", "\uE74E", [VK_CONTROL, VK_SHIFT, 0x53]),
            new("vs.find_all", "Find in Files", "Find All", "Editor", "\uE721", [VK_CONTROL, VK_SHIFT, 0x46]),
            new("vs.goto_all", "Go to All", "Go To", "Editor", "\uE721", [VK_CONTROL, 0x54]),
            new("vs.goto_def", "Go to Definition", "Go Def", "Editor", "\uE8A7", [VK_F12]),
            new("vs.breakpoint", "Toggle Breakpoint", "Breakpoint", "Run", "\uEA3A", [0x78]), // F9
            new("vs.step_over", "Step Over", "Step Over", "Run", "\uE72A", [0x79]), // F10
            new("vs.step_into", "Step Into", "Step In", "Run", "\uE74B", [VK_F11]),
            new("vs.close_tab", "Close Document", "Close", "Editor", "\uE711", [VK_CONTROL, 0x73]) // Ctrl+F4
        ],
        [
            new("vs.zoom", "Editor Zoom", "Zoom", "\uE8A3", [VK_CONTROL, VK_PLUS], [VK_CONTROL, VK_MINUS], null, "Zoom +", "Zoom -", IdleLabel: "Zoom")
        ]);

    private static AppContextPack BuildJetBrainsPack(string proc) => new(
        AppPackId.Developer,
        proc switch { "pycharm64" => "PyCharm", "clion64" => "CLion", "rider64" => "Rider", "studio64" => "Android Studio", _ => "IntelliJ IDEA" },
        "JETBRAINS",
        "#FE315D",
        [
            new("jb.run", "Run", "Run", "Run", "\uE768", [VK_SHIFT, 0x79]), // Shift+F10
            new("jb.debug", "Debug", "Debug", "Run", "\uEBE8", [VK_SHIFT, 0x78]), // Shift+F9
            new("jb.terminal", "Terminal", "Terminal", "Project", "\uE756", [VK_ALT, VK_F12]),
            new("jb.save", "Save All", "Save", "Editor", "\uE74E", [VK_CONTROL, 0x53]),
            new("jb.prev_tab", "Previous Tab", "Prev Tab", "Editor", "\uE72B", [VK_ALT, VK_LEFT]),
            new("jb.next_tab", "Next Tab", "Next Tab", "Editor", "\uE72A", [VK_ALT, VK_RIGHT]),
            new("jb.format", "Reformat Code", "Format", "Editor", "\uE943", [VK_CONTROL, VK_ALT, 0x4C])
        ],
        [
            new("jb.search_everywhere", "Find Action", "Actions", "Project", "\uE756", [VK_CONTROL, VK_SHIFT, 0x41]),
            new("jb.goto_file", "Go to File", "Go File", "Editor", "\uE721", [VK_CONTROL, VK_SHIFT, 0x4E]),
            new("jb.find_files", "Find in Files", "Find All", "Editor", "\uE721", [VK_CONTROL, VK_SHIFT, 0x46]),
            new("jb.rename", "Rename Symbol", "Rename", "Editor", "\uE8AC", [VK_SHIFT, 0x75]), // Shift+F6
            new("jb.goto_def", "Go to Declaration", "Go Def", "Editor", "\uE8A7", [VK_CONTROL, 0x42]),
            new("jb.comment", "Line Comment", "Comment", "Editor", "\uE8F2", [VK_CONTROL, 0xBF]),
            new("jb.build", "Build Project", "Build", "Project", "\uE90F", [VK_CONTROL, 0x78]), // Ctrl+F9
            new("jb.close_tab", "Close Tab", "Close", "Editor", "\uE711", [VK_CONTROL, 0x73])
        ],
        [
            new("jb.tabs", "Tab Switcher", "Tabs", "\uE737", [VK_ALT, VK_RIGHT], [VK_ALT, VK_LEFT], null, "Next →", "← Prev", IdleLabel: "Tabs")
        ]);

    private static AppContextPack BuildWindowsTerminalPack() => new(
        AppPackId.Terminal,
        "Windows Terminal",
        "TERMINAL",
        "#10B981",
        [
            new("wt.new_tab", "New Tab", "New Tab", "Tabs", "\uE710", [VK_CONTROL, VK_SHIFT, 0x54]),
            new("wt.prev_tab", "Previous Tab", "Prev Tab", "Tabs", "\uE72B", [VK_CONTROL, VK_SHIFT, VK_TAB]),
            new("wt.next_tab", "Next Tab", "Next Tab", "Tabs", "\uE72A", [VK_CONTROL, VK_TAB]),
            new("wt.split", "Split Pane", "Split", "Panes", "\uE8A0", [VK_ALT, VK_SHIFT, 0x44]),
            new("wt.copy", "Copy Selection", "Copy", "Edit", "\uE8C8", [VK_CONTROL, VK_SHIFT, 0x43]),
            new("wt.paste", "Paste", "Paste", "Edit", "\uE77F", [VK_CONTROL, VK_SHIFT, 0x56]),
            new("wt.find", "Find", "Find", "Edit", "\uE721", [VK_CONTROL, VK_SHIFT, 0x46])
        ],
        [
            new("wt.split_v", "Split Vertical", "Split V", "Panes", "\uE89F", [VK_ALT, VK_SHIFT, VK_PLUS]),
            new("wt.split_h", "Split Horizontal", "Split H", "Panes", "\uE74B", [VK_ALT, VK_SHIFT, VK_MINUS]),
            new("wt.close_pane", "Close Pane", "Close Pane", "Panes", "\uE711", [VK_CONTROL, VK_SHIFT, 0x57]),
            new("wt.next_pane", "Next Pane", "Next Pane", "Panes", "\uE72A", [VK_ALT, VK_RIGHT]),
            new("wt.fullscreen", "Toggle Fullscreen", "Fullscreen", "View", "\uE740", [VK_F11]),
            new("wt.settings", "Terminal Settings", "Settings", "View", "\uE713", [VK_CONTROL, 0xBC]) // Ctrl+,
        ],
        [
            new("wt.font", "Font Size", "Font Size", "\uE8D2", [VK_CONTROL, VK_PLUS], [VK_CONTROL, VK_MINUS], [VK_CONTROL, 0x30], "Font +", "Font -", "Reset", "Font")
        ]);

    private static AppContextPack BuildConsolePack(string proc) => new(
        AppPackId.Terminal,
        proc == "cmd" ? "Command Prompt" : "PowerShell",
        "SHELL",
        "#0284C7",
        [
            new("con.copy", "Copy", "Copy", "Edit", "\uE8C8", [VK_CONTROL, 0x43]),
            new("con.paste", "Paste", "Paste", "Edit", "\uE77F", [VK_CONTROL, 0x56]),
            new("con.find", "Find", "Find", "Edit", "\uE721", [VK_CONTROL, 0x46]),
            new("con.select_all", "Select All", "Select All", "Edit", "\uE8B3", [VK_CONTROL, 0x41]),
            new("con.fullscreen", "Fullscreen", "Fullscreen", "View", "\uE740", [VK_ALT, VK_RETURN]),
            new("con.up", "Previous Command", "Prev Cmd", "History", "\uE74A", [VK_UP]),
            new("con.down", "Next Command", "Next Cmd", "History", "\uE74B", [VK_DOWN])
        ],
        [],
        []);

    private static AppContextPack BuildRichDocumentPack(string proc) => new(
        AppPackId.Documents,
        proc == "winword" ? "Microsoft Word" : "LibreOffice Writer",
        "DOCUMENT",
        "#2B579A",
        [
            new("doc.save", "Save", "Save", "File", "\uE74E", [VK_CONTROL, 0x53]),
            new("doc.undo", "Undo", "Undo", "Edit", "\uE7A7", [VK_CONTROL, 0x5A]),
            new("doc.redo", "Redo", "Redo", "Edit", "\uE7A6", [VK_CONTROL, 0x59]),
            new("doc.find", "Find", "Find", "Edit", "\uE721", [VK_CONTROL, 0x46]),
            new("doc.bold", "Bold", "Bold", "Format", "\uE8DD", [VK_CONTROL, 0x42]),
            new("doc.select_all", "Select All", "Select All", "Edit", "\uE8B3", [VK_CONTROL, 0x41]),
            new("doc.print", "Print", "Print", "File", "\uE749", [VK_CONTROL, 0x50])
        ],
        [
            new("doc.italic", "Italic", "Italic", "Format", "\uE8DB", [VK_CONTROL, 0x49]),
            new("doc.underline", "Underline", "Underline", "Format", "\uE8DC", [VK_CONTROL, 0x55]),
            new("doc.replace", "Find & Replace", "Replace", "Edit", "\uE8AC", [VK_CONTROL, 0x48]),
            new("doc.align_l", "Align Left", "Left", "Format", "\uE8E4", [VK_CONTROL, 0x4C]),
            new("doc.align_c", "Align Center", "Center", "Format", "\uE8E3", [VK_CONTROL, 0x45]),
            new("doc.align_r", "Align Right", "Right", "Format", "\uE8E2", [VK_CONTROL, 0x52]),
            new("doc.page_break", "Page Break", "Break", "Insert", "\uE74B", [VK_CONTROL, VK_RETURN]),
            new("doc.hyperlink", "Insert Link", "Link", "Insert", "\uE71B", [VK_CONTROL, 0x4B])
        ],
        [
            new("doc.font", "Font Size", "Font", "\uE8D2", [VK_CONTROL, VK_OEM_6], [VK_CONTROL, VK_OEM_4], null, "Size +", "Size -", IdleLabel: "Font")
        ]);

    private static AppContextPack BuildPlainDocumentPack(string proc) => new(
        AppPackId.Documents,
        proc == "notepad++" ? "Notepad++" : "Notepad",
        "TEXT",
        "#64748B",
        [
            new("txt.save", "Save", "Save", "File", "\uE74E", [VK_CONTROL, 0x53]),
            new("txt.undo", "Undo", "Undo", "Edit", "\uE7A7", [VK_CONTROL, 0x5A]),
            new("txt.redo", "Redo", "Redo", "Edit", "\uE7A6", [VK_CONTROL, 0x59]),
            new("txt.find", "Find", "Find", "Edit", "\uE721", [VK_CONTROL, 0x46]),
            new("txt.replace", "Replace", "Replace", "Edit", "\uE8AC", [VK_CONTROL, 0x48]),
            new("txt.select_all", "Select All", "Select All", "Edit", "\uE8B3", [VK_CONTROL, 0x41]),
            new("txt.print", "Print", "Print", "File", "\uE749", [VK_CONTROL, 0x50])
        ],
        [
            new("txt.new", "New File", "New", "File", "\uE710", [VK_CONTROL, 0x4E]),
            new("txt.save_as", "Save As", "Save As", "File", "\uE792", [VK_CONTROL, VK_SHIFT, 0x53])
        ],
        [
            new("txt.zoom", "Zoom", "Zoom", "\uE8A3", [VK_CONTROL, VK_PLUS], [VK_CONTROL, VK_MINUS], [VK_CONTROL, 0x30], "Zoom +", "Zoom -", "100%", "Zoom")
        ]);

    private static AppContextPack BuildSpreadsheetPack(string proc) => new(
        AppPackId.Spreadsheets,
        proc == "scalc" ? "LibreOffice Calc" : "Microsoft Excel",
        "SHEETS",
        "#217346",
        [
            new("xls.save", "Save", "Save", "File", "\uE74E", [VK_CONTROL, 0x53]),
            new("xls.prev_sheet", "Previous Sheet", "Prev Sheet", "Sheets", "\uE72B", [VK_CONTROL, VK_PRIOR]),
            new("xls.next_sheet", "Next Sheet", "Next Sheet", "Sheets", "\uE72A", [VK_CONTROL, VK_NEXT]),
            new("xls.filter", "Toggle Filter", "Filter", "Data", "\uE71C", [VK_CONTROL, VK_SHIFT, 0x4C]),
            new("xls.find", "Find", "Find", "Edit", "\uE721", [VK_CONTROL, 0x46]),
            new("xls.autosum", "AutoSum", "AutoSum", "Data", "\uE8EF", [VK_ALT, VK_PLUS]),
            new("xls.insert_row", "Insert Row/Cell", "Insert", "Data", "\uE710", [VK_CONTROL, VK_SHIFT, VK_PLUS])
        ],
        [
            new("xls.format_cells", "Format Cells", "Format", "Format", "\uE943", [VK_CONTROL, 0x31]),
            new("xls.fill_down", "Fill Down", "Fill Down", "Data", "\uE74B", [VK_CONTROL, 0x44]),
            new("xls.fill_right", "Fill Right", "Fill Right", "Data", "\uE72A", [VK_CONTROL, 0x52]),
            new("xls.replace", "Find & Replace", "Replace", "Edit", "\uE8AC", [VK_CONTROL, 0x48]),
            new("xls.new_sheet", "New Worksheet", "New Sheet", "Sheets", "\uE710", [VK_SHIFT, VK_F11]),
            new("xls.paste_special", "Paste Special", "Paste Spc", "Edit", "\uE77F", [VK_CONTROL, VK_ALT, 0x56])
        ],
        [
            new("xls.sheets", "Sheet Switcher", "Sheets", "\uE8FD", [VK_CONTROL, VK_NEXT], [VK_CONTROL, VK_PRIOR], null, "Next →", "← Prev", IdleLabel: "Sheets")
        ]);

    private static AppContextPack BuildPresentationPack(string proc) => new(
        AppPackId.Presentations,
        proc == "simpress" ? "LibreOffice Impress" : "Microsoft PowerPoint",
        "SLIDES",
        "#D24726",
        [
            new("ppt.prev", "Previous Slide", "Prev Slide", "Slides", "\uE72B", [VK_PRIOR]),
            new("ppt.next", "Next Slide", "Next Slide", "Slides", "\uE72A", [VK_NEXT]),
            new("ppt.new", "New Slide", "New Slide", "Slides", "\uE710", [VK_CONTROL, 0x4D]),
            new("ppt.duplicate", "Duplicate Slide", "Duplicate", "Slides", "\uE8C8", [VK_CONTROL, 0x44]),
            new("ppt.start", "Start Slideshow", "Present", "Show", "\uE768", [VK_F5]),
            new("ppt.save", "Save", "Save", "File", "\uE74E", [VK_CONTROL, 0x53]),
            new("ppt.undo", "Undo", "Undo", "Edit", "\uE7A7", [VK_CONTROL, 0x5A])
        ],
        [
            new("ppt.current", "Present From Current", "From Here", "Show", "\uE768", [VK_SHIFT, VK_F5]),
            new("ppt.group", "Group Objects", "Group", "Arrange", "\uE8A9", [VK_CONTROL, 0x47]),
            new("ppt.ungroup", "Ungroup Objects", "Ungroup", "Arrange", "\uE8A9", [VK_CONTROL, VK_SHIFT, 0x47]),
            new("ppt.black", "Black Screen (Show)", "Black", "Show", "\uE708", [0x42]),
            new("ppt.white", "White Screen (Show)", "White", "Show", "\uE706", [0x57])
        ],
        [
            new("ppt.slides", "Slide Navigator", "Slides", "\uE737", [VK_NEXT], [VK_PRIOR], null, "Next →", "← Prev", IdleLabel: "Slides")
        ]);

    private static AppContextPack BuildPdfPack(string proc) => new(
        AppPackId.PdfReader,
        proc switch { "sumatrapdf" => "SumatraPDF", "foxitpdfreader" or "foxitreader" => "Foxit PDF", _ => "Adobe Acrobat" },
        "PDF",
        "#EF4444",
        [
            new("pdf.prev", "Previous Page", "Prev Page", "Navigate", "\uE72B", [VK_PRIOR]),
            new("pdf.next", "Next Page", "Next Page", "Navigate", "\uE72A", [VK_NEXT]),
            new("pdf.zoom_in", "Zoom In", "Zoom +", "View", "\uE8A3", [VK_CONTROL, VK_PLUS]),
            new("pdf.zoom_out", "Zoom Out", "Zoom -", "View", "\uE71F", [VK_CONTROL, VK_MINUS]),
            new("pdf.find", "Find", "Find", "Navigate", "\uE721", [VK_CONTROL, 0x46]),
            new("pdf.rotate", "Rotate Clockwise", "Rotate", "View", "\uE7AD", [VK_CONTROL, VK_SHIFT, VK_PLUS]),
            new("pdf.print", "Print", "Print", "File", "\uE749", [VK_CONTROL, 0x50])
        ],
        [
            new("pdf.first", "First Page", "First", "Navigate", "\uE892", [VK_HOME]),
            new("pdf.last", "Last Page", "Last", "Navigate", "\uE893", [VK_END]),
            new("pdf.fit", "Fit Page", "Fit Page", "View", "\uE740", [VK_CONTROL, 0x30]),
            new("pdf.actual", "Actual Size", "100%", "View", "\uE740", [VK_CONTROL, 0x31]),
            new("pdf.fullscreen", "Fullscreen", "Fullscreen", "View", "\uE740", proc == "sumatrapdf" ? [VK_F11] : [VK_CONTROL, 0x4C])
        ],
        [
            new("pdf.pages", "Page Navigator", "Pages", "\uE8A5", [VK_NEXT], [VK_PRIOR], null, "Next →", "← Prev", IdleLabel: "Pages"),
            new("pdf.zoom", "PDF Zoom", "Zoom", "\uE8A3", [VK_CONTROL, VK_PLUS], [VK_CONTROL, VK_MINUS], [VK_CONTROL, 0x30], "Zoom +", "Zoom -", "Fit", "Zoom")
        ]);

    private static AppContextPack BuildMediaPack(string proc) => new(
        AppPackId.MediaPlayer,
        proc == "vlc" ? "VLC Media Player" : proc.StartsWith("potplayer") ? "PotPlayer" : "Media Player",
        "MEDIA",
        "#F97316",
        [
            new("med.play_pause", "Play / Pause", "Play/Pause", "Playback", "\uE768", [VK_SPACE]),
            new("med.prev", "Previous Track", "Prev", "Playback", "\uE892", proc == "vlc" ? [0x50] : [VK_PRIOR]),
            new("med.next", "Next Track", "Next", "Playback", "\uE893", proc == "vlc" ? [0x4E] : [VK_NEXT]),
            new("med.rw", "Seek Backward", "Rewind", "Seek", "\uE892", [VK_LEFT]),
            new("med.ff", "Seek Forward", "Forward", "Seek", "\uE893", [VK_RIGHT]),
            new("med.mute", "Mute", "Mute", "Audio", "\uE74F", [0x4D]),
            new("med.fullscreen", "Fullscreen", "Fullscreen", "View", "\uE740", proc.StartsWith("potplayer") ? [VK_RETURN] : [0x46])
        ],
        [
            new("med.speed_up", "Faster", "Speed +", "Speed", "\uE768", [VK_OEM_6]),
            new("med.speed_dn", "Slower", "Speed -", "Speed", "\uE768", [VK_OEM_4]),
            new("med.sub", "Toggle Subtitles", "Subtitles", "View", "\uE8D2", proc == "vlc" ? [0x56] : [VK_ALT, 0x48])
        ],
        [
            new("med.seek", "Seek Dial", "Seek", "\uE893", [VK_RIGHT], [VK_LEFT], null, "Fwd →", "← Back", IdleLabel: "Seek")
        ]);

    private static AppContextPack BuildAdobeCreativePack(string proc) => new(
        AppPackId.Creative,
        proc == "illustrator" ? "Adobe Illustrator" : "Adobe Photoshop",
        "CREATIVE",
        "#31A8FF",
        [
            new("art.undo", "Undo", "Undo", "Edit", "\uE7A7", [VK_CONTROL, 0x5A]),
            new("art.redo", "Redo", "Redo", "Edit", "\uE7A6", [VK_CONTROL, VK_SHIFT, 0x5A]),
            new("art.brush", "Brush Tool", "Brush", "Tools", "\uE790", [0x42]),
            new("art.eraser", "Eraser Tool", "Eraser", "Tools", "\uE75C", [0x45]),
            new("art.zoom_in", "Zoom In", "Zoom +", "View", "\uE8A3", [VK_CONTROL, VK_PLUS]),
            new("art.zoom_out", "Zoom Out", "Zoom -", "View", "\uE71F", [VK_CONTROL, VK_MINUS]),
            new("art.save", "Save", "Save", "File", "\uE74E", [VK_CONTROL, 0x53])
        ],
        [
            new("art.move", "Move / Select", "Move", "Tools", "\uE7C2", [0x56]),
            new("art.eyedropper", "Eyedropper", "Picker", "Tools", "\uEF3C", [0x49]),
            new("art.hand", "Hand Tool", "Hand", "Tools", "\uE928", [0x48]),
            new("art.deselect", "Deselect", "Deselect", "Edit", "\uE711", [VK_CONTROL, 0x44]),
            new("art.fit", "Fit Canvas", "Fit", "View", "\uE740", [VK_CONTROL, 0x30])
        ],
        [
            new("art.brush_size", "Brush Size", "Brush", "\uE790", [VK_OEM_6], [VK_OEM_4], null, "Size +", "Size -", IdleLabel: "Brush"),
            new("art.zoom", "Canvas Zoom", "Zoom", "\uE8A3", [VK_CONTROL, VK_PLUS], [VK_CONTROL, VK_MINUS], [VK_CONTROL, 0x30], "Zoom +", "Zoom -", "Fit", "Zoom")
        ]);

    private static AppContextPack BuildOpenCreativePack(string proc) => new(
        AppPackId.Creative,
        proc == "krita" ? "Krita" : "GIMP",
        "CREATIVE",
        "#A855F7",
        [
            new("openart.undo", "Undo", "Undo", "Edit", "\uE7A7", [VK_CONTROL, 0x5A]),
            new("openart.redo", "Redo", "Redo", "Edit", "\uE7A6", [VK_CONTROL, 0x59]),
            new("openart.brush", "Brush", "Brush", "Tools", "\uE790", proc == "krita" ? [0x42] : [0x50]),
            new("openart.eraser", "Eraser", "Eraser", "Tools", "\uE75C", [0x45]),
            new("openart.zoom_in", "Zoom In", "Zoom +", "View", "\uE8A3", [VK_CONTROL, VK_PLUS]),
            new("openart.zoom_out", "Zoom Out", "Zoom -", "View", "\uE71F", [VK_CONTROL, VK_MINUS]),
            new("openart.save", "Save", "Save", "File", "\uE74E", [VK_CONTROL, 0x53])
        ],
        [
            new("openart.deselect", "Deselect", "Deselect", "Edit", "\uE711", [VK_CONTROL, VK_SHIFT, 0x41]),
            new("openart.fit", "Fit Image", "Fit", "View", "\uE740", [VK_CONTROL, 0x30])
        ],
        [
            new("openart.brush_size", "Brush Size", "Brush", "\uE790", [VK_OEM_6], [VK_OEM_4], null, "Size +", "Size -", IdleLabel: "Brush")
        ]);

    private static AppContextPack BuildBlenderPack() => new(
        AppPackId.Blender,
        "Blender",
        "3D",
        "#EA7600",
        [
            new("bld.move", "Move (Grab)", "Move", "Transform", "\uE7C2", [0x47]),
            new("bld.rotate", "Rotate", "Rotate", "Transform", "\uE7AD", [0x52]),
            new("bld.scale", "Scale", "Scale", "Transform", "\uE740", [0x53]),
            new("bld.shading", "Viewport Shading", "Shading", "Viewport", "\uE790", [0x5A]),
            new("bld.undo", "Undo", "Undo", "Edit", "\uE7A7", [VK_CONTROL, 0x5A]),
            new("bld.redo", "Redo", "Redo", "Edit", "\uE7A6", [VK_CONTROL, VK_SHIFT, 0x5A]),
            new("bld.search", "Menu Search", "Search", "Viewport", "\uE721", [VK_F3])
        ],
        [
            new("bld.mode", "Object / Edit Mode", "Tab Mode", "Object", "\uE8AC", [VK_TAB]),
            new("bld.duplicate", "Duplicate", "Duplicate", "Object", "\uE8C8", [VK_SHIFT, 0x44]),
            new("bld.frame", "Frame Selected", "Frame", "Viewport", "\uE721", [VK_OEM_PERIOD]),
            new("bld.play", "Play Animation", "Play", "Timeline", "\uE768", [VK_SPACE]),
            new("bld.extrude", "Extrude (Edit)", "Extrude", "Modeling", "\uE74A", [0x45]),
            new("bld.inset", "Inset (Edit)", "Inset", "Modeling", "\uE740", [0x49]),
            new("bld.bevel", "Bevel (Edit)", "Bevel", "Modeling", "\uE8A9", [VK_CONTROL, 0x42]),
            new("bld.loop", "Loop Cut (Edit)", "Loop Cut", "Modeling", "\uE8F2", [VK_CONTROL, 0x52])
        ],
        [
            new("bld.timeline", "Timeline Scrub", "Frames", "\uE823", [VK_RIGHT], [VK_LEFT], null, "Next →", "← Prev", IdleLabel: "Frame")
        ]);

    private static AppContextPack BuildCommunicationPack(string proc) => new(
        AppPackId.Communication,
        proc switch { "slack" => "Slack", "discord" => "Discord", "zoom" => "Zoom", _ => "Microsoft Teams" },
        "MEETING",
        "#6264A7",
        [
            new("com.search", "Search", "Search", "Navigate", "\uE721", proc == "slack" || proc == "discord" ? [VK_CONTROL, 0x4B] : [VK_CONTROL, 0x45]),
            new("com.mute", "Toggle Meeting Mic", "Mic Mute", "Meeting", "\uE720", proc == "zoom" ? [VK_ALT, 0x41] : [VK_CONTROL, VK_SHIFT, 0x4D]),
            new("com.camera", "Toggle Camera", "Camera", "Meeting", "\uE714", proc == "zoom" ? [VK_ALT, 0x56] : [VK_CONTROL, VK_SHIFT, 0x4F]),
            new("com.hand", "Raise / Lower Hand", "Hand", "Meeting", "\uE928", proc == "zoom" ? [VK_ALT, 0x59] : [VK_CONTROL, VK_SHIFT, 0x4B]),
            new("com.find", "Find in Chat", "Find", "Chat", "\uE721", [VK_CONTROL, 0x46]),
            new("com.settings", "Settings", "Settings", "App", "\uE713", [VK_CONTROL, 0xBC]),
            new("com.fullscreen", "Toggle Fullscreen", "Fullscreen", "View", "\uE740", [VK_F11])
        ],
        [],
        []);
}
