namespace Orbit.Core.Models;

public enum ActionType
{
    LaunchApplication,
    LaunchWithArguments,
    OpenWebsite,
    OpenFile,
    OpenFolder,
    LaunchTerminal,
    FocusProcess,
    MinimizeWindow,
    MaximizeWindow,
    RestoreWindow,
    LockWorkstation,
    OpenSettings,
    OpenFileExplorer,
    OpenTaskManager,
    ShowDesktop,
    VolumeUp,
    VolumeDown,
    VolumeMute,
    CopyText,
    PasteText,
    InsertSnippet,
    ShowNotification,
    Wait,
    ExecuteWorkflow,
    RunRadialMenu,
    SendKeyboardShortcut,
    RunPowerShell,
    RunTaskScheduler,
    OpenBookmark,
    OpenFavoriteFile,
    SwitchToWindow,
    OpenQuickTextPicker,
    OpenAppSwitcher,
    OpenVolume,
    OpenBrightness,
    OpenApplications,
    LaunchPackagedApplication,
    OpenMicrophone,
    OpenOrbitSettings
}

public class OrbitAction
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ActionType Type { get; set; }
    public string Target { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
    public string BrowserExecutable { get; set; } = string.Empty;
    public string TargetProcess { get; set; } = string.Empty;
    public int InputDelayMs { get; set; }
    public string IconGlyph { get; set; } = "\uE7FC";
    public string Color { get; set; } = "#6366F1";
    public bool IsEnabled { get; set; } = true;
    public string ProfileId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = "General";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;
}
