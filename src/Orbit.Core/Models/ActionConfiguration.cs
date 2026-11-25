using System.IO;

namespace Orbit.Core.Models;

public sealed record ActionChoice(ActionType Type, string Label, string? TargetLabel = null, string? ArgumentsLabel = null);

public static class ActionConfiguration
{
    public const int MaximumInputDelayMs = 10_000;
    public static bool OpensOverlay(ActionType type) => type is ActionType.OpenQuickTextPicker or ActionType.OpenAppSwitcher
        or ActionType.OpenVolume or ActionType.OpenBrightness or ActionType.OpenApplications or
        ActionType.OpenMicrophone or ActionType.OpenOrbitSettings;

    public static string Category(ActionType type) => type switch
    {
        ActionType.LaunchApplication or ActionType.LaunchWithArguments or ActionType.FocusProcess or
            ActionType.OpenApplications or ActionType.LaunchPackagedApplication => "Applications",
        ActionType.SendKeyboardShortcut => "Keyboard shortcuts",
        ActionType.InsertSnippet or ActionType.CopyText or ActionType.PasteText or ActionType.OpenQuickTextPicker => "Quick Text",
        ActionType.OpenWebsite or ActionType.OpenBookmark => "Bookmarks",
        ActionType.OpenFile or ActionType.OpenFolder or ActionType.OpenFavoriteFile or ActionType.LaunchTerminal => "Files and folders",
        ActionType.MinimizeWindow or ActionType.MaximizeWindow or ActionType.RestoreWindow or ActionType.SwitchToWindow or
            ActionType.OpenAppSwitcher => "Window management",
        ActionType.RunPowerShell or ActionType.RunTaskScheduler => "External automation",
        ActionType.Wait or ActionType.ExecuteWorkflow => "Workflows",
        ActionType.OpenVolume or ActionType.OpenBrightness or ActionType.OpenMicrophone or ActionType.VolumeUp or
            ActionType.VolumeDown or ActionType.VolumeMute => "System controls",
        _ => "Windows and utilities"
    };

    public const int MaximumWaitMs = 600_000;
    public static IReadOnlyList<ActionChoice> Choices { get; } = Array.AsReadOnly<ActionChoice>(
    [
        new(ActionType.LaunchApplication, "Launch application", "Executable path or name"),
        new(ActionType.LaunchWithArguments, "Launch with arguments", "Executable path or name", "Arguments"),
        new(ActionType.FocusProcess, "Focus application", "Process name"),
        new(ActionType.OpenWebsite, "Open website", "HTTP or HTTPS URL"),
        new(ActionType.OpenFile, "Open file", "Absolute file path"),
        new(ActionType.OpenFolder, "Open folder", "Absolute folder path"),
        new(ActionType.LaunchTerminal, "Open terminal", "Working directory (optional)"),
        new(ActionType.SendKeyboardShortcut, "Send keyboard shortcut", "Shortcut, for example Ctrl+Shift+P"),
        new(ActionType.InsertSnippet, "Use saved snippet", "Saved snippet"),
        new(ActionType.OpenQuickTextPicker, "Open Quick Text picker"),
        new(ActionType.OpenAppSwitcher, "Open App Switcher"),
        new(ActionType.OpenApplications, "Open All Applications"),
        new(ActionType.OpenVolume, "Volume control"),
        new(ActionType.OpenBrightness, "Brightness control"),
        new(ActionType.OpenMicrophone, "Microphone control"),
        new(ActionType.OpenOrbitSettings, "Open Orbit Settings"),
        new(ActionType.VolumeUp, "Volume up"),
        new(ActionType.VolumeDown, "Volume down"),
        new(ActionType.VolumeMute, "Toggle mute"),
        new(ActionType.ShowNotification, "Show notification", "Message"),
        new(ActionType.Wait, "Wait", "Milliseconds"),
        new(ActionType.MinimizeWindow, "Minimize window"),
        new(ActionType.MaximizeWindow, "Maximize window"),
        new(ActionType.RestoreWindow, "Restore window"),
        new(ActionType.ShowDesktop, "Show desktop"),
        new(ActionType.OpenSettings, "Open Windows Settings"),
        new(ActionType.OpenFileExplorer, "Open File Explorer"),
        new(ActionType.OpenTaskManager, "Open Task Manager")
    ]);

    public static string? Validate(ActionType type, string target, string arguments)
    {
        if (target.Length > 2048 || arguments.Length > 4096 || target.Any(char.IsControl) || arguments.Any(char.IsControl))
            return "The action contains a field that is too long or contains a control character.";

        return type switch
        {
            ActionType.LaunchApplication or ActionType.LaunchWithArguments =>
                IsExecutable(target) ? null : "Enter an executable name or a full .exe or .lnk path.",
            ActionType.FocusProcess =>
                target.Length != 0 && target.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
                    ? null : "Enter a process name, such as notepad.",
            ActionType.OpenWebsite =>
                Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" &&
                    uri.Host.Length > 0 && uri.UserInfo.Length == 0 ? null : "Enter an HTTP or HTTPS URL without credentials.",
            ActionType.OpenFile or ActionType.OpenFolder =>
                IsFullPath(target) ? null : "Enter a fully qualified Windows path.",
            ActionType.LaunchTerminal =>
                target.Length == 0 || IsFullPath(target) ? null : "Enter a working directory or leave it empty.",
            ActionType.SendKeyboardShortcut =>
                ShortcutChord.IsValid(ShortcutChord.Parse(arguments.Length == 0 ? target : arguments))
                    ? null : "Enter one key and any modifiers, such as Ctrl+Shift+P.",
            ActionType.InsertSnippet => string.IsNullOrWhiteSpace(target) ? "Choose a saved snippet." : null,
            ActionType.ShowNotification => target.Length is > 0 and <= 240 ? null : "Enter a message of up to 240 characters.",
            ActionType.Wait => int.TryParse(target, out var ms) && ms is >= 0 and <= MaximumWaitMs
                ? null : $"Enter a wait between 0 and {MaximumWaitMs} milliseconds.",
            _ => null
        };
    }

    public static string? ValidateSavedAction(OrbitAction action)
    {
        return Validate(action.Type, action.Target, action.Arguments) ?? (action.Type switch
        {
            ActionType.LaunchApplication or ActionType.LaunchWithArguments when
                action.WorkingDirectory.Length != 0 && (!IsFullPath(action.WorkingDirectory) || !Directory.Exists(action.WorkingDirectory))
                => "Choose an existing working directory or leave it empty.",
            ActionType.LaunchApplication or ActionType.LaunchWithArguments when
                Path.IsPathFullyQualified(action.Target) && !File.Exists(action.Target) => "The selected application path does not exist.",
            ActionType.OpenFile when !File.Exists(action.Target) => "Choose an existing file.",
            ActionType.OpenFolder when !Directory.Exists(action.Target) => "Choose an existing folder.",
            ActionType.OpenWebsite when action.BrowserExecutable.Length > 0 &&
                (!IsFullPath(action.BrowserExecutable) ||
                 !string.Equals(Path.GetExtension(action.BrowserExecutable), ".exe", StringComparison.OrdinalIgnoreCase) ||
                 !File.Exists(action.BrowserExecutable)) => "Choose an existing browser executable or use the Windows default.",
            ActionType.OpenWebsite when action.Arguments.Length != 0 && action.BrowserExecutable.Length == 0 =>
                "Choose a browser executable to use browser launch arguments.",
            ActionType.SendKeyboardShortcut when action.TargetProcess.Length > 0 &&
                Validate(ActionType.FocusProcess, action.TargetProcess, "") != null => "Enter a process name such as notepad.",
            ActionType.SendKeyboardShortcut when action.InputDelayMs is < 0 or > MaximumInputDelayMs =>
                $"Enter a delay between 0 and {MaximumInputDelayMs} milliseconds.",
            _ => null
        });
    }

    private static bool IsFullPath(string target) => target.Length != 0 &&
        target.IndexOfAny(['"', '*', '?', '<', '>', '|']) < 0 && Path.IsPathFullyQualified(target);

    private static bool IsExecutable(string target) =>
        IsFullPath(target) && (string.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(Path.GetExtension(target), ".lnk", StringComparison.OrdinalIgnoreCase)) ||
        target.Length > 0 && char.IsAsciiLetterOrDigit(target[0]) &&
        target.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') &&
        (Path.GetExtension(target).Length == 0 ||
         string.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase));
}
