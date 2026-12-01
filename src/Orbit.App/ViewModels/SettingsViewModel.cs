using System.IO;
using System.Collections.ObjectModel;
using Orbit.Actions.Context;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.App.Views;
using Orbit.Infrastructure.Database;

namespace Orbit.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsRepository _settingsRepo;
    private readonly INotificationService _notificationService;
    private readonly DatabaseBackup _databaseBackup;
    private readonly AppHotkeys _hotkeys;
    private readonly AppDiagnostics _diagnostics;
    private readonly IClipboardService _clipboard;
    private readonly ContextActionRegistry _contextActions;
    private readonly IStartupService? _startupService;
    private Dictionary<ContextType, (string Id, bool Shown)[]> _loadedContextOptions = [];
    public ObservableCollection<ContextActionOption> ContextActions { get; } = [];
    [ObservableProperty] private ContextActionOption? _selectedContextAction;

    public sealed class ContextActionOption(ContextActionDescriptor descriptor, bool isShown)
    {
        public string Id => descriptor.Id;
        public string Name => descriptor.Name;
        public ContextType Context => descriptor.SupportedContext;
        public string Category => descriptor.SupportedContext switch
        {
            ContextType.TextSelection => "Selected text",
            ContextType.FileSelection => "Selected files",
            ContextType.Folder => "Folders",
            ContextType.Url => "Links",
            _ => descriptor.SupportedContext.ToString()
        };
        public bool IsShown { get; set; } = isShown;
    }
    public string AppBuild => BuildIdentity.Display;
    public IReadOnlyList<string> AppearancePresets { get; } =
        ["Frosted Glass", "Dark Glass", "Light Glass", "Graphite", "OLED", "Follow Windows"];
    public IReadOnlyList<string> MouseGestures { get; } =
        ["Off", "Middle button hold", "Back button hold", "Forward button hold"];
    public IReadOnlyList<int> AdjustmentSteps { get; } = [1, 2, 5, 10, 25];
    [ObservableProperty] private string _saveStatus = "";

    [ObservableProperty] private UserSettings _settings = new();
    [ObservableProperty] private string _testContextStatus = "Open the radial menu in another application to check context detection.";

    public SettingsViewModel(
        ISettingsRepository settingsRepo,
        INotificationService notificationService,
        DatabaseBackup databaseBackup, AppHotkeys hotkeys, AppDiagnostics diagnostics, IClipboardService clipboard, ContextActionRegistry contextActions,
        IStartupService? startupService = null)
    {
        _settingsRepo = settingsRepo;
        _notificationService = notificationService;
        _databaseBackup = databaseBackup;
        _hotkeys = hotkeys;
        _diagnostics = diagnostics;
        _clipboard = clipboard;
        _contextActions = contextActions;
        _startupService = startupService;
    }

    public async Task LoadAsync()
    {
        Settings = await _settingsRepo.GetAsync();
        if (_startupService != null && _startupService.IsStartupEnabled())
        {
            Settings.StartWithWindows = true;
        }
        ContextActions.Clear();
        var hidden = (Settings.Glass.HiddenContextActions ?? []).ToHashSet(StringComparer.Ordinal);
        foreach (var group in _contextActions.GetConfigurableActions().GroupBy(action => action.SupportedContext))
        {
            foreach (var action in ContextActionRegistry.OrderActions(group, Settings.Glass.ContextActionOrder ?? []))
                ContextActions.Add(new ContextActionOption(action, !hidden.Contains(action.Id)));
        }
        SelectedContextAction = ContextActions.FirstOrDefault();
        RememberContextOptions();
    }

    [RelayCommand]
    private void MoveContextActionUp() => MoveContextAction(-1);

    [RelayCommand]
    private void MoveContextActionDown() => MoveContextAction(1);

    private void MoveContextAction(int direction)
    {
        if (SelectedContextAction is not { } action) return;
        var index = ContextActions.IndexOf(action);
        var destination = index + direction;
        if (index >= 0 && destination >= 0 && destination < ContextActions.Count &&
            ContextActions[destination].Category == action.Category)
        {
            ContextActions.Move(index, destination);
            SelectedContextAction = action;
        }
    }

    private void RememberContextOptions() =>
        _loadedContextOptions = ContextActions.GroupBy(action => action.Context)
            .ToDictionary(group => group.Key, group => group.Select(action => (action.Id, action.IsShown)).ToArray());

    private void MergeContextOptions(GlassPreferences persisted)
    {
        var glass = Settings.Glass;
        glass.HiddenContextActions = persisted.HiddenContextActions;
        glass.ContextActionOrder = persisted.ContextActionOrder;
        glass.ContextSectorLayouts = persisted.ContextSectorLayouts;
        foreach (var group in ContextActions.GroupBy(action => action.Context))
        {
            var requested = group.Select(action => (action.Id, action.IsShown)).ToArray();
            if (_loadedContextOptions.TryGetValue(group.Key, out var previous) && requested.SequenceEqual(previous))
                continue;

            var ids = requested.Select(action => action.Id).ToArray();
            var shown = requested.Where(action => action.IsShown).Select(action => action.Id).ToHashSet(StringComparer.Ordinal);
            ContextDialLayout.SaveCategory(glass, group.Key, ids, ids, shown);
        }
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        if (AppHotkeys.Validate(Settings) is { } error)
        {
            SaveStatus = error;
            return;
        }
        if (Settings.AccentColor is not { Length: 7 } accent || accent[0] != '#' || !accent.Skip(1).All(Uri.IsHexDigit))
        {
            SaveStatus = "Enter an accent color as six hexadecimal digits after #.";
            return;
        }
        if (Settings.ContextCaptureTimeoutMs is < 1 or > 2000 || Settings.ContextTextLengthLimit is < 1 or > 10_000)
        {
            SaveStatus = "Enter a context timeout between 1 and 2000 ms and a text limit between 1 and 10000 characters.";
            return;
        }

        try
        {
            var current = await _settingsRepo.GetAsync();
            Settings.ActiveProfileId = current.ActiveProfileId;
            Settings.GlobalShortcutsEnabled = current.GlobalShortcutsEnabled;
            MergeContextOptions(current.Glass);
            await _settingsRepo.SaveAsync(Settings);
            RememberContextOptions();
            _startupService?.SetStartupEnabled(Settings.StartWithWindows);
            var failed = await _hotkeys.ApplyAsync(Settings);
            SaveStatus = failed.Count == 0 ? "Settings saved." :
                "Settings saved. Windows could not register: " + string.Join(", ", failed.Select(binding => binding.DisplayString));
        }
        catch (System.Data.Common.DbException ex)
        {
            _diagnostics.Record("Settings", "Save settings", ex);
            SaveStatus = "Orbit could not save these settings.";
        }
    }

    [RelayCommand]
    private async Task CopyErrorDetailsAsync()
    {
        try
        {
            await _clipboard.SetTextAsync(_diagnostics.GetReport());
            SaveStatus = "Error details copied.";
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            _diagnostics.Record("Settings", "Copy details", ex);
            SaveStatus = "The Windows clipboard is unavailable.";
        }
    }

    [RelayCommand]
    private void TestContextDetection() =>
        TestContextStatus = "Select text or files in the other application, then open Orbit with the radial shortcut.";

    [RelayCommand]
    private async Task BackupDatabaseAsync()
    {
        try
        {
            string backup = await Task.Run(_databaseBackup.Create);
            _notificationService.ShowSuccess($"Backup saved to {Path.GetFileName(backup)}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Data.Common.DbException)
        {
            _notificationService.ShowError("Orbit could not create a database backup.");
        }
    }
}
