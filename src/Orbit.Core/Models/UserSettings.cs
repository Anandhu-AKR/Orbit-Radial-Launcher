namespace Orbit.Core.Models;

public class UserSettings
{
    public string Id { get; set; } = "default";
    public bool StartWithWindows { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool StartMinimized { get; set; }
    public string RadialActivationKey { get; set; } = "Ctrl+Alt+Space";
    public string QuickTextPickerKey { get; set; } = "Ctrl+Alt+Q";
    public InsertionMode DefaultInsertionMode { get; set; } = InsertionMode.PasteToApplication;
    public bool ClipboardHistoryEnabled { get; set; }
    public int ClipboardHistoryMaxItems { get; set; } = 50;
    public bool AnimationsEnabled { get; set; } = true;
    public string ThemeMode { get; set; } = "Dark";
    public string AccentColor { get; set; } = "#6366F1";
    public string DateFormat { get; set; } = "yyyy-MM-dd";
    public string TimeFormat { get; set; } = "HH:mm:ss";
    public bool ShowNotifications { get; set; } = true;
    public bool GlobalShortcutsEnabled { get; set; } = true;
    public GlassPreferences Glass { get; set; } = new();
    public string ActiveProfileId { get; set; } = string.Empty;

    // Context-Aware Action Engine settings
    public bool EnableContextAwareness { get; set; } = true;
    public bool EnableTextSelectionDetection { get; set; } = true;
    public bool EnableUrlDetection { get; set; } = true;
    public bool EnableFileContext { get; set; } = true;
    public bool EnableClipboardContext { get; set; } = false;
    public int ContextTextLengthLimit { get; set; } = 10000;
    public int ContextCaptureTimeoutMs { get; set; } = 350;
    public string ExcludedProcesses { get; set; } = "keepass;keepassxc;1password;bitwarden;lastpass";

    // Window Switcher settings
    public string WindowSwitcherActivationKey { get; set; } = "Alt+Space";
    public bool EnableWindowPreviews { get; set; } = true;
    public bool GroupByApplication { get; set; } = true;
    public bool SortWindowsByRecent { get; set; } = true;
    public string ExcludedSwitcherProcesses { get; set; } = "orbit;taskmgr;shellexperiencehost";
}

public sealed class GlassPreferences
{
    public string Appearance { get; set; } = "Frosted Glass";
    public int Opacity { get; set; } = 78;
    public int Spacing { get; set; } = 4;
    public int IconSize { get; set; } = 21;
    public int HubSize { get; set; } = 94;
    public int AnimationMs { get; set; } = 135;
    public int Shadow { get; set; } = 35;
    public bool ShowLabels { get; set; } = true;
    public bool LockMenus { get; set; }
    public int VolumeStep { get; set; } = 5;
    public int BrightnessStep { get; set; } = 5;
    public string VolumeKey { get; set; } = "";
    public string BrightnessKey { get; set; } = "";
    public string ApplicationsKey { get; set; } = "";
    public string ContextRadialKey { get; set; } = "";
    public string[] HiddenContextActions { get; set; } = [];
    public string[] ContextActionOrder { get; set; } = [];
    public Dictionary<ContextType, string?[]> ContextSectorLayouts { get; set; } = [];
    public bool ToggleRadial { get; set; }
    public string MouseActivation { get; set; } = "Off";
    public bool ReleaseToExecute { get; set; }
    public bool EnableBrowserContextRing { get; set; } = true;
    public bool AutoSwitchBrowserRing { get; set; }
    public int BrowserRotaryThrottleMs { get; set; } = 140;
    public bool BrowserGesturesEnabled { get; set; }
    public Dictionary<string, string> BrowserShortcutOverrides { get; set; } = [];
    public bool UseClassicRadial { get; set; }
    public Dictionary<string, RadialPresentationMode> PresentationOverrides { get; set; } = [];
}
