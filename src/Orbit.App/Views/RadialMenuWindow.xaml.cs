using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Threading;
using WpfModifiers = System.Windows.Input.ModifierKeys;
using Orbit.Infrastructure.Repositories;
using Orbit.Radial.Services;
using Orbit.Windows.Native;
using System.Runtime.InteropServices;
using System.Data.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Orbit.Actions.ActionRegistry;
using Orbit.Actions.Context;
using Orbit.App.ViewModels;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Windows.Windows;
using Orbit.Workflows.Engine;
using Orbit.Windows.SystemActions;
using Orbit.Windows.Processes;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;

namespace Orbit.App.Views;

public partial class RadialMenuWindow : OverlayWindow
{
    private readonly IServiceProvider _serviceProvider;
    private RadialMenu? _menu;
    private bool _selecting;
    private readonly Stack<RadialMenu> _menuHistory = new();
    private ContextSnapshot? _contextSnapshot;
    private RadialMenu? _regularRoot;
    private (RadialMenu Menu, ContextSnapshot Snapshot, IReadOnlyList<ContextActionDescriptor?> Actions)? _contextDial;
    private readonly Dictionary<string, ContextActionDescriptor> _contextActions = new();
    private IReadOnlyDictionary<string, OrbitAction> _actions = new Dictionary<string, OrbitAction>();
    private GlassPreferences _glass = new();
    private bool _adjusting;
    private readonly WheelNotches _volumeWheel = new();
    private RadialSector? _wheelSector;
    private bool _animate;
    private bool _fading;
    private LevelWindow? _levelWindow;
    private ContextMenu? _editorMenu;
    private readonly Dictionary<string, OrbitAction> _pinActions = new();
    private readonly List<RadialSector> _outerSectors = new();
    private readonly Stack<(string Path, int Page)> _folderHistory = new();
    private (string Path, int Page)? _currentFolderDial;
    private string _folderFilter = string.Empty;
    private bool _folderFilterActive;
    private readonly Stack<(string? CategoryId, string? CategoryName)> _quickTextHistory = new();
    private (string? CategoryId, string? CategoryName)? _currentQuickTextDial;
    private readonly Dictionary<string, Func<Task>> _inlineDialActions = new();

    public RadialMenuWindow(IServiceProvider serviceProvider)
    {
        InitializeComponent();
        _serviceProvider = serviceProvider;

        RadialControl.SectorSelected += OnSectorSelected;
        RadialControl.CenterHubClicked += OnCenterHubClicked;
        RadialControl.CenterDragStarted += OnCenterDragStarted;
        RadialControl.CenterDragCancelled += OnCenterDragCancelled;
        RadialControl.CenterDragMenuEnabled = true;
        RadialControl.SectorEditRequested += OnSectorEditRequested;
        RadialControl.EmptySectorClicked += OnEmptySectorClicked;
        RadialControl.WheelRotationEnabled = true;
        RadialControl.AdjustSector = AdjustSector;
        RadialControl.MouseLeave += (_, _) => ResetVolumeWheel();
        RadialControl.ResolveIcon = sector =>
        {
            if (sector.ActionId == null ||
                (!_pinActions.TryGetValue(sector.ActionId, out var action) &&
                 !_actions.TryGetValue(sector.ActionId, out action))) return null;
            if (action.Type == ActionType.LaunchPackagedApplication && ApplicationLibrary.IsPackagedId(action.Target))
                return ApplicationLibrary.ReadIcon($@"shell:AppsFolder\{action.Target}");
            if (action.Type is not (ActionType.LaunchApplication or ActionType.LaunchWithArguments)) return null;
            var path = System.IO.Path.IsPathFullyQualified(action.Target) ? action.Target :
                System.IO.Path.Combine(Environment.SystemDirectory, action.Target);
            return System.IO.File.Exists(path) ? ApplicationLibrary.ReadIcon(path) : null;
        };

        KeyDown += OnKeyDown;
        TextInput += OnTextInput;

    }

    internal void ApplyAppearance(UserSettings settings)
    {
        _glass = settings.Glass;
        RadialControl.AllowEditing = !_glass.LockMenus;
        RadialControl.ApplyGlass(_glass, settings.AccentColor);
        _animate = settings.AnimationsEnabled && SystemParameters.ClientAreaAnimation;
        RadialControl.AnimateRotation = SystemParameters.ClientAreaAnimation;
        if (_animate)
        {
            RadialControl.Opacity = 0;
            Loaded += (_, _) => RadialControl.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(Math.Clamp(_glass.AnimationMs, 80, 260))));
        }
    }

    internal void SetActionDetails(IReadOnlyList<OrbitAction> actions) => _actions = actions.ToDictionary(action => action.Id);

    internal void SelectAtPointer()
    {
        if (!CanInteract || _selecting) return;
        if (!RadialControl.SelectAtPointer()) Dismiss();
    }

    private bool AdjustSector(RadialSector sector, int delta)
    {
        if (!ReferenceEquals(_wheelSector, sector))
        {
            _volumeWheel.Reset();
            _wheelSector = sector;
        }

        if (!CanInteract || !sector.IsEnabled || sector.ActionId == null ||
            !_actions.TryGetValue(sector.ActionId, out var action) ||
            action is not { IsEnabled: true, Type: ActionType.OpenVolume }) return false;

        var points = _volumeWheel.Add(delta);
        if (!_adjusting && points != 0) _ = AdjustVolumeAsync(points);
        return true;
    }

    private void ResetVolumeWheel()
    {
        _wheelSector = null;
        _volumeWheel.Reset();
    }

    private async Task AdjustVolumeAsync(int points)
    {
        _adjusting = true;
        try
        {
            await _serviceProvider.GetRequiredService<AudioLevel>()
                .AdjustDefaultAsync(points, SessionToken);
        }
        catch (OperationCanceledException) when (SessionToken.IsCancellationRequested) { }
        catch (COMException)
        {
            if (CanInteract) Report(ActionResult.Fail("The default audio output is unavailable."));
        }
        finally { _adjusting = false; }
    }

    private void OnSectorEditRequested(object? sender, RadialSector sector)
    {
        if (!CanInteract || _selecting || _glass.LockMenus) return;
        if (_contextSnapshot != null)
        {
            OpenContextSectorEditor(sector);
            return;
        }

        var menu = new ContextMenu();
        if (sector.ActionId is { } actionId && _actions.TryGetValue(actionId, out var existingAction) &&
            existingAction.Type == ActionType.OpenFolder)
        {
            var dialToggle = new MenuItem
            {
                Header = "Open as folder dial",
                IsCheckable = true,
                IsChecked = string.Equals(existingAction.Arguments, "dial", StringComparison.OrdinalIgnoreCase)
            };
            dialToggle.Click += async (_, _) =>
            {
                existingAction.Arguments = dialToggle.IsChecked ? "dial" : "";
                await _serviceProvider.GetRequiredService<IRepository<OrbitAction>>().UpdateAsync(existingAction);
            };
            menu.Items.Add(dialToggle);
            menu.Items.Add(new Separator());
        }
        Add(sector.HasAssignment ? "Replace action…" : "Assign action…", SectorEditMode.ChooseAction);
        Add("Assign website link…", SectorEditMode.ChooseWebsite);
        Add("Assign folder or drive…", SectorEditMode.ChooseFolder);
        Add("Edit sector in menu editor", SectorEditMode.Editor);
        ShowSectorEditor(menu);

        void Add(string label, SectorEditMode mode)
        {
            var item = new MenuItem { Header = label };
            menu.Items.Add(item);
            item.Click += async (_, _) => await OpenEditorAsync(sector, mode);
        }
    }

    private void ShowSectorEditor(ContextMenu menu)
    {
        menu.PlacementTarget = RadialControl;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        _editorMenu = menu;
        menu.Closed += (_, _) =>
        {
            _editorMenu = null;
            QueueOutsideDismissal();
        };
        menu.IsOpen = true;
    }

    private void OpenContextSectorEditor(RadialSector sector)
    {
        if (!CanInteract || _selecting || _glass.LockMenus || _contextDial is not { } context ||
            context.Snapshot.IsExpired || !ReferenceEquals(context.Menu, _menu)) return;

        var registry = _serviceProvider.GetRequiredService<ContextActionRegistry>();
        var menu = new ContextMenu();
        var assigned = context.Actions[sector.Index]?.Id;
        foreach (var action in registry.GetCompatibleActions(context.Snapshot))
        {
            var item = new MenuItem { Header = action.Name, ToolTip = action.Description,
                IsCheckable = true, IsChecked = action.Id == assigned };
            item.Click += async (_, _) =>
            {
                if (action.Id != assigned) await SaveContextSectorAsync(context.Menu, sector.Index, action.Id);
            };
            menu.Items.Add(item);
        }
        if (assigned != null)
        {
            menu.Items.Add(new Separator());
            var remove = new MenuItem { Header = "Remove action" };
            remove.Click += async (_, _) => await SaveContextSectorAsync(context.Menu, sector.Index, null);
            menu.Items.Add(remove);
        }

        if (menu.Items.Count > 0) ShowSectorEditor(menu);
    }

    private async Task SaveContextSectorAsync(RadialMenu menu, int index, string? actionId)
    {
        if (!CanInteract || _selecting || _contextDial is not { } context ||
            !ReferenceEquals(context.Menu, menu) || !ReferenceEquals(_menu, menu) || context.Snapshot.IsExpired) return;
        _selecting = true;
        try
        {
            var repository = _serviceProvider.GetRequiredService<ISettingsRepository>();
            var registry = _serviceProvider.GetRequiredService<ContextActionRegistry>();
            var settings = await repository.GetAsync();
            if (!CanInteract || !ReferenceEquals(_menu, menu) || context.Snapshot.IsExpired || settings.Glass.LockMenus ||
                !ContextDialLayout.Assign(context.Snapshot, registry, settings.Glass, context.Actions, index, actionId))
                return;

            await repository.SaveAsync(settings);
            if (CanInteract && ReferenceEquals(_menu, menu) &&
                ContextDialLayout.Create(context.Snapshot, registry, settings.Glass) is { } updated)
                LoadContextMenu(updated.Menu, context.Snapshot, updated.Actions, _regularRoot);
        }
        catch (DbException ex)
        {
            _serviceProvider.GetRequiredService<ILogger<RadialMenuWindow>>()
                .LogError(ex, "Could not save contextual dial layout. Session={SessionId}", Session?.Id);
            if (CanInteract) Report(ActionResult.Fail("Orbit could not save the contextual dial."));
        }
        finally { _selecting = false; }
    }

    private async void OnEmptySectorClicked(object? sender, RadialSector sector)
    {
        if (_contextSnapshot != null) OpenContextSectorEditor(sector);
        else await OpenEditorAsync(sector, SectorEditMode.ChooseAction);
    }

    private void CloseWithFade()
    {
        if (!_animate) { Dismiss(); return; }
        if (_fading || !CanInteract || _selecting) return;
        _fading = true;
        RadialControl.IsHitTestVisible = false;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(Math.Clamp(_glass.AnimationMs / 2, 40, 130)));
        fade.Completed += (_, _) =>
        {
            if (CanInteract && !Dismiss() && CanInteract)
            {
                _fading = false;
                RadialControl.BeginAnimation(OpacityProperty, null);
                RadialControl.Opacity = 1;
                RadialControl.IsHitTestVisible = true;
            }
        };
        RadialControl.BeginAnimation(OpacityProperty, fade);
    }

    private async Task OpenEditorAsync(RadialSector sector, SectorEditMode mode)
    {
        if (_menu is not { } menu || _glass.LockMenus || _contextSnapshot != null ||
            Application.Current is not App app || !Dismiss()) return;
        await app.EditSectorAsync(menu.Id, sector.Id, mode);
    }

    private async void OnCenterHubClicked(object? sender, EventArgs e)
    {
        if (!CanInteract || _selecting) return;
        if (await NavigateBackAsync()) return;
        if (!SwitchDial()) CloseWithFade();
    }

    private async Task<bool> NavigateBackAsync()
    {
        if (_folderHistory.Count > 0)
        {
            var prevFolder = _folderHistory.Pop();
            LoadFolderDial(prevFolder.Path, prevFolder.Page, pushHistory: false);
            return true;
        }
        if (_quickTextHistory.Count > 0)
        {
            var prevQuick = _quickTextHistory.Pop();
            await LoadQuickTextDialAsync(prevQuick.CategoryId, prevQuick.CategoryName, pushHistory: false);
            return true;
        }
        if (_menuHistory.Count > 0)
        {
            _currentFolderDial = null;
            _currentQuickTextDial = null;
            var prev = _menuHistory.Pop();
            LoadMenu(prev);
            if (_menuHistory.Count > 0)
                RadialControl.SetContextInfo(prev.Name, "BACK");
            return true;
        }
        return false;
    }

    private bool SwitchDial()
    {
        if (_regularRoot == null || _menuHistory.Count > 0) return false;
        if (_contextSnapshot != null)
        {
            LoadMenu(_regularRoot);
            return true;
        }
        if (_contextDial is { } context && !context.Snapshot.IsExpired)
        {
            LoadContextMenu(context.Menu, context.Snapshot, context.Actions, _regularRoot);
            return true;
        }
        return false;
    }

    public void LoadMenu(RadialMenu menu)
    {
        ResetVolumeWheel();
        _menu = menu;
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = null;
        _folderFilter = string.Empty;
        _folderFilterActive = false;
        bool applications = IsApplicationsMenu(menu);
        bool media = !applications && IsMediaMenu(menu);
        bool windows = !applications && !media && IsWindowsMenu(menu);
        bool tools = !applications && !media && !windows && IsToolsMenu(menu);
        bool mainDial = !menu.IsSubMenu && !applications && !media && !windows && !tools;
        if (media) LoadMediaOuterSectors();
        else if (windows) LoadWindowsOuterSectors();
        else if (tools) LoadToolsOuterSectors();
        else if (mainDial) LoadAppContextOuterSectors();
        else if (!applications) _outerSectors.Clear();
        bool canReturnToContext = ReferenceEquals(menu, _regularRoot) && _contextDial is { } context &&
            !context.Snapshot.IsExpired;
        var timer = _serviceProvider?.GetService<FocusTimerService>();
        var badge = canReturnToContext ? "CONTEXT MENU" :
            timer is { HasActiveTimer: true } ? $"FOCUS {timer.FormattedRemaining}" : "";
        RadialControl.SetContextInfo("Orbit", badge,
            canReturnToContext ? "Open the contextual menu (Tab)" : null);
        RadialControl.SetMenu(menu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private bool IsApplicationsMenu(RadialMenu menu) => menu.IsSubMenu && menu.Sectors.Any(sector =>
        sector.ActionId != null && _actions.TryGetValue(sector.ActionId, out var action) &&
        action.Type == ActionType.OpenApplications);

    private bool IsMediaMenu(RadialMenu menu) => menu.IsSubMenu && menu.Sectors.Any(sector =>
        sector.ActionId != null && _actions.TryGetValue(sector.ActionId, out var action) &&
        action.Type is ActionType.OpenVolume or ActionType.OpenMicrophone or ActionType.VolumeMute);

    private void LoadMediaOuterSectors()
    {
        _outerSectors.Clear();
        AddMedia("Play / Pause", "\uE768", () => SendMediaKey(0xB3, "Play / Pause"));
        AddMedia("Previous", "\uE892", () => SendMediaKey(0xB1, "Previous Track"));
        AddMedia("Next", "\uE893", () => SendMediaKey(0xB0, "Next Track"));
        AddMedia("Stop", "\uE71A", () => SendMediaKey(0xB2, "Stopped"));
        AddMedia("Mic Mute", "\uE720", ToggleMicMuteAsync);
        AddMedia("Vol Mixer", "\uE9E9", () => ExecuteAfterDismissalAsync(_ =>
        {
            using var proc = _serviceProvider.GetRequiredService<ProcessService>().LaunchApplication(
                System.IO.Path.Combine(Environment.SystemDirectory, "sndvol.exe"));
            if (proc == null) _serviceProvider.GetRequiredService<ProcessService>().OpenUrl("ms-settings:sound");
            return Task.CompletedTask;
        }));
        AddMedia("Bluetooth", "\uE702", () => OpenSettingsUriAsync("ms-settings:bluetooth"));
        AddMedia("Brightness", "\uE706", () => { ShowLevel(ActionType.OpenBrightness); return Task.CompletedTask; });

        void AddMedia(string label, string glyph, Func<Task> handler)
        {
            var id = $"media-outer-{_outerSectors.Count}";
            _inlineDialActions[id] = handler;
            _outerSectors.Add(new RadialSector
            {
                Index = _outerSectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = true
            });
        }
    }

    private async Task ToggleMicMuteAsync()
    {
        if (_serviceProvider.GetService<MicrophoneLevel>() is not { } mic) return;
        try
        {
            await mic.ToggleMuteAsync("", SessionToken);
            var reading = await mic.ReadAsync("", SessionToken);
            var label = reading.Muted == true ? $"Mic Muted ({reading.Percent:0}%)" : $"Mic {reading.Percent:0}%";
            RadialControl.SetContextInfo(label, "AUDIO", "Press Mic Mute to toggle");
            _serviceProvider.GetService<INotificationService>()?.ShowInfo(label, "Microphone");
        }
        catch (COMException)
        {
            if (CanInteract) Report(ActionResult.Fail("The default microphone is unavailable."));
        }
    }

    private Task OpenSettingsUriAsync(string uri) => ExecuteAfterDismissalAsync(_ =>
    {
        _serviceProvider.GetRequiredService<ProcessService>().OpenUrl(uri);
        return Task.CompletedTask;
    });

    private Task SendMediaKey(ushort vk, string label = "Media")
    {
        var platform = _serviceProvider.GetRequiredService<IWindowPlatform>();
        var down = new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            u = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT { wVk = vk } }
        };
        var up = new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            u = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT { wVk = vk, dwFlags = NativeMethods.KEYEVENTF_KEYUP } }
        };
        platform.SendInput([down, up]);
        _serviceProvider?.GetService<INotificationService>()?.ShowInfo(label, "Media");
        return Task.CompletedTask;
    }

    private async Task ExecuteVolumeAndReadoutAsync(OrbitAction action)
    {
        var result = await _serviceProvider.GetRequiredService<ActionExecutorRegistry>()
            .ExecuteAsync(action, Session?.InputTarget ?? default, SessionToken);
        Report(result);
        if (!result.Success || !CanInteract) return;
        if (_serviceProvider.GetService<AudioLevel>() is not { } audio) return;
        try
        {
            var reading = await audio.ReadAsync("", SessionToken);
            var label = reading.Muted == true ? $"Muted ({reading.Percent:0}%)" : $"Volume {reading.Percent:0}%";
            RadialControl.SetContextInfo(label, "AUDIO", "Press + / - to adjust volume");
            _serviceProvider.GetService<INotificationService>()?.ShowInfo(label, "Volume");
        }
        catch (COMException)
        {
        }
    }

    private async Task LoadQuickTextDialAsync(string? categoryId = null, string? categoryName = null, bool pushHistory = false)
    {
        var snippetRepo = _serviceProvider.GetRequiredService<ISnippetRepository>();
        var categoryRepo = _serviceProvider.GetRequiredService<ISnippetCategoryRepository>();
        var allSnippets = (await snippetRepo.GetAllAsync()).ToList();
        var categories = (await categoryRepo.GetOrderedAsync()).ToList();
        if (!CanInteract || SessionToken.IsCancellationRequested) return;

        if (pushHistory)
        {
            if (_currentQuickTextDial is { } currentQuick)
                _quickTextHistory.Push(currentQuick);
            else if (_menu != null)
                _menuHistory.Push(_menu);
        }

        ResetVolumeWheel();
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _outerSectors.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = (categoryId, categoryName);

        var title = categoryId == null ? "Quick Text" : (categoryName ?? "Snippets");
        var dialMenu = new RadialMenu { Name = title, SectorCount = 6 };
        _menu = dialMenu;

        if (categoryId == null)
        {
            var featured = allSnippets
                .OrderByDescending(s => s.IsPinned)
                .ThenByDescending(s => s.IsFavorite)
                .ThenByDescending(s => s.UsageCount)
                .Take(4)
                .ToList();
            foreach (var snippet in featured)
                AddSnippetSector(dialMenu.Sectors, snippet, inner: true);
            while (dialMenu.Sectors.Count < 4)
                AddInner("Search Picker", "\uE721", OpenPickerAsync);
            AddInner("Search Picker", "\uE721", OpenPickerAsync);
            AddInner("Back", "\uE72B", async () =>
            {
                if (!await NavigateBackAsync()) CloseWithFade();
            });

            foreach (var cat in categories.Take(8))
            {
                var capturedCat = cat;
                var id = $"qt-cat-{_outerSectors.Count}";
                _inlineDialActions[id] = () => LoadQuickTextDialAsync(capturedCat.Id, capturedCat.Name, pushHistory: true);
                _outerSectors.Add(new RadialSector
                {
                    Index = _outerSectors.Count,
                    Label = cat.Name,
                    ActionId = id,
                    IconGlyph = cat.IconGlyph,
                    IsEnabled = true
                });
            }
        }
        else
        {
            var inCategory = allSnippets
                .Where(s => string.Equals(s.CategoryId, categoryId, StringComparison.Ordinal))
                .OrderByDescending(s => s.IsPinned)
                .ThenByDescending(s => s.UsageCount)
                .ToList();

            foreach (var snippet in inCategory.Take(4))
                AddSnippetSector(dialMenu.Sectors, snippet, inner: true);
            while (dialMenu.Sectors.Count < 4)
                AddInner("No more", "\uE8C8", () => Task.CompletedTask, enabled: false);
            AddInner("Search Picker", "\uE721", OpenPickerAsync);
            AddInner("Back", "\uE72B", async () =>
            {
                if (!await NavigateBackAsync()) CloseWithFade();
            });

            foreach (var snippet in inCategory.Skip(4).Take(8))
                AddSnippetSector(_outerSectors, snippet, inner: false);
        }

        RadialControl.SetContextInfo(title, categoryId == null ? "QUICK TEXT" : "CATEGORY",
            categoryId == null
                ? "Click a snippet to insert · Click outer category for sub-dial"
                : "Click a snippet to insert · Click center or Backspace to go back");
        RadialControl.SetMenu(dialMenu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);

        Task OpenPickerAsync()
        {
            if (Session == null || !_serviceProvider.GetRequiredService<OverlayLauncher>()
                .TryQueueOverlay(ActionType.OpenQuickTextPicker, Session))
                Report(ActionResult.Fail("Orbit could not open Quick Text picker."));
            else
                Dismiss();
            return Task.CompletedTask;
        }

        void AddInner(string label, string glyph, Func<Task> handler, bool enabled = true)
        {
            var id = $"qt-inner-{dialMenu.Sectors.Count}";
            _inlineDialActions[id] = handler;
            dialMenu.Sectors.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = dialMenu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = enabled
            });
        }

        void AddSnippetSector(ICollection<RadialSector> target, Snippet snippet, bool inner)
        {
            var captured = snippet;
            var id = $"qt-snip-{(inner ? "i" : "o")}-{target.Count}";
            _inlineDialActions[id] = async () =>
            {
                await ExecuteAfterDismissalAsync(async ct =>
                {
                    var svc = _serviceProvider.GetRequiredService<SnippetInsertionService>();
                    var paste = captured.InsertionMode == InsertionMode.PasteToApplication;
                    Report(await svc.UseAsync(captured, paste, Session?.InputTarget ?? default, ct));
                });
            };
            target.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = target.Count,
                Label = snippet.Title,
                ActionId = id,
                IconGlyph = snippet.IconGlyph,
                IsEnabled = true
            });
        }
    }

    private void LoadFolderDial(string folderPath, int page = 0, bool pushHistory = false, string? filter = null)
    {
        if (!System.IO.Directory.Exists(folderPath))
        {
            Report(ActionResult.Fail("The selected folder or drive is no longer available."));
            return;
        }
        if (pushHistory)
        {
            if (_currentFolderDial is { } currentFolder)
                _folderHistory.Push(currentFolder);
            else if (_menu != null)
                _menuHistory.Push(_menu);
            _folderFilter = string.Empty;
            _folderFilterActive = false;
        }

        var activeFilter = filter ?? _folderFilter;
        ResetVolumeWheel();
        _contextSnapshot = null;
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _outerSectors.Clear();
        _currentFolderDial = (folderPath, page);

        var full = System.IO.Path.GetFullPath(folderPath);
        var root = System.IO.Path.GetPathRoot(full);
        bool isRoot = string.Equals(full, root, StringComparison.OrdinalIgnoreCase);
        var displayName = isRoot
            ? $"Drive {full[..1].ToUpperInvariant()}"
            : System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(full));

        var dialMenu = new RadialMenu { Name = displayName, SectorCount = 8 };
        _menu = dialMenu;

        AddInner(isRoot ? "Open Drive" : "Open Folder", "\uE838", async () =>
        {
            await ExecuteAfterDismissalAsync(_ =>
            {
                var ok = _serviceProvider.GetRequiredService<ProcessService>().OpenFolder(full);
                if (!ok) Report(ActionResult.Fail("Windows could not open this folder."));
                return Task.CompletedTask;
            });
        });
        AddInner("Terminal", "\uE756", async () =>
        {
            await ExecuteAfterDismissalAsync(async ct =>
            {
                var result = await _serviceProvider.GetRequiredService<ActionExecutorRegistry>()
                    .ExecuteAsync(new OrbitAction { Type = ActionType.LaunchTerminal, Target = full, Name = "Terminal" },
                        Session?.InputTarget ?? default, ct);
                Report(result);
            });
        });
        AddInner("Copy Path", "\uE8C8", async () =>
        {
            await _serviceProvider.GetRequiredService<IClipboardService>().SetTextAsync(full, SessionToken);
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess($"Copied {full}");
        });
        var parent = System.IO.Directory.GetParent(full);
        AddInner("Up Level", "\uE74A", () =>
        {
            if (parent != null) LoadFolderDial(parent.FullName, 0, pushHistory: true);
            else _serviceProvider.GetRequiredService<INotificationService>().ShowInfo("Already at drive root.", displayName);
            return Task.CompletedTask;
        }, enabled: parent != null);
        AddInner("New Folder", "\uE8F4", () =>
        {
            try
            {
                var baseName = "New Folder";
                var candidate = System.IO.Path.Combine(full, baseName);
                int n = 2;
                while (System.IO.Directory.Exists(candidate))
                    candidate = System.IO.Path.Combine(full, $"{baseName} ({n++})");
                System.IO.Directory.CreateDirectory(candidate);
                LoadFolderDial(full, page, pushHistory: false);
                _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess($"Created {System.IO.Path.GetFileName(candidate)}");
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.IO.IOException)
            {
                Report(ActionResult.Fail("Could not create a folder here."));
            }
            return Task.CompletedTask;
        });
        AddInner("Open in Code", "\uE943", async () =>
        {
            await ExecuteAfterDismissalAsync(async ct =>
            {
                var result = await _serviceProvider.GetRequiredService<ActionExecutorRegistry>()
                    .ExecuteAsync(new OrbitAction
                    {
                        Type = ActionType.LaunchWithArguments,
                        Name = "VS Code",
                        Target = "code",
                        Arguments = $"\"{full}\""
                    }, Session?.InputTarget ?? default, ct);
                Report(result);
            });
        });
        AddInner("Pin Folder", "\uE718", async () =>
        {
            var action = ActionCatalog.CreateFolderAction(full);
            await _serviceProvider.GetRequiredService<ApplicationHistory>().RecordLaunchAsync(action);
            _serviceProvider.GetRequiredService<INotificationService>().ShowSuccess($"Pinned {displayName} to Applications ring");
        });
        AddInner("Back", "\uE72B", async () =>
        {
            if (!await NavigateBackAsync()) CloseWithFade();
        });

        try
        {
            var query = System.IO.Directory.EnumerateDirectories(full)
                .Where(d => (new System.IO.DirectoryInfo(d).Attributes & (System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System)) == 0);
            List<string> dirs;
            if (!string.IsNullOrWhiteSpace(activeFilter))
            {
                dirs = query
                    .Where(d => System.IO.Path.GetFileName(d).Contains(activeFilter, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(d => System.IO.Path.GetFileName(d).StartsWith(activeFilter, StringComparison.OrdinalIgnoreCase))
                    .ThenBy(d => d, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            else
            {
                dirs = query.OrderBy(d => d, StringComparer.OrdinalIgnoreCase).ToList();
            }
            const int maxPerPage = 7;
            int start = page * maxPerPage;
            var slice = dirs.Skip(start).Take(dirs.Count > start + 8 ? maxPerPage : 8).ToList();
            foreach (var dir in slice)
            {
                var dirName = System.IO.Path.GetFileName(dir);
                var captured = dir;
                var id = $"folder-sub-{_outerSectors.Count}";
                _inlineDialActions[id] = () =>
                {
                    LoadFolderDial(captured, 0, pushHistory: true);
                    return Task.CompletedTask;
                };
                _outerSectors.Add(new RadialSector
                {
                    Index = _outerSectors.Count,
                    Label = string.IsNullOrEmpty(dirName) ? dir : dirName,
                    ActionId = id,
                    IconGlyph = "\uE8B7",
                    IsEnabled = true
                });
            }
            if (dirs.Count > start + slice.Count)
            {
                var nextId = $"folder-more-{page + 1}";
                _inlineDialActions[nextId] = () =>
                {
                    LoadFolderDial(full, page + 1, pushHistory: false);
                    return Task.CompletedTask;
                };
                _outerSectors.Add(new RadialSector
                {
                    Index = _outerSectors.Count,
                    Label = "More…",
                    ActionId = nextId,
                    IconGlyph = "\uE712",
                    IsEnabled = true
                });
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.IO.IOException)
        {
            // Keep inner folder actions usable even if directory enumeration is restricted.
        }

        var badge = _folderFilterActive || !string.IsNullOrEmpty(activeFilter)
            ? $"FILTER: {(string.IsNullOrEmpty(activeFilter) ? "_" : activeFilter.ToUpperInvariant())}"
            : "FOLDER DIAL";
        var hubHint = _folderFilterActive || !string.IsNullOrEmpty(activeFilter)
            ? "Type to filter folders · Backspace to edit · Esc to clear filter"
            : "Click a subfolder or type a letter to filter · Center or Backspace to go back";
        RadialControl.SetContextInfo(displayName, badge, hubHint);
        RadialControl.SetMenu(dialMenu, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);

        void AddInner(string label, string glyph, Func<Task> handler, bool enabled = true)
        {
            var id = $"folder-inner-{dialMenu.Sectors.Count}";
            _inlineDialActions[id] = handler;
            dialMenu.Sectors.Add(new RadialSector
            {
                MenuId = dialMenu.Id,
                Index = dialMenu.Sectors.Count,
                Label = label,
                ActionId = id,
                IconGlyph = glyph,
                IsEnabled = enabled
            });
        }
    }

    private async Task LoadPinsAsync()
    {
        var pins = await _serviceProvider.GetRequiredService<ApplicationHistory>().ReadDialPinsAsync();
        if (!CanInteract || SessionToken.IsCancellationRequested) return;

        _pinActions.Clear();
        _outerSectors.Clear();
        foreach (var pin in pins)
            AddOuterAction(new OrbitAction { Name = pin.Name, Target = pin.Target, Type = pin.Type },
                pin.Type == ActionType.OpenFolder ? "\uE838" : "\uE718");
        if (pins.Count < ApplicationHistory.MaximumDialPins)
            AddOuterAction(new OrbitAction { Name = "Add pins", Type = ActionType.OpenApplications }, "\uE718");

        void AddOuterAction(OrbitAction action, string glyph)
        {
            _pinActions.Add(action.Id, action);
            _outerSectors.Add(new RadialSector
            {
                Index = _outerSectors.Count, Label = action.Name, ActionId = action.Id, IconGlyph = glyph
            });
        }
    }

    public void LoadContextMenu(RadialMenu menu, ContextSnapshot snapshot, IReadOnlyList<ContextActionDescriptor?> actions,
        RadialMenu? regularMenu = null, IReadOnlyList<ContextActionDescriptor>? outerActions = null)
    {
        ResetVolumeWheel();
        _menu = menu;
        _contextSnapshot = snapshot;
        _regularRoot = regularMenu;
        var contextMenu = menu;
        _contextDial = (menu, snapshot, actions);
        _contextActions.Clear();
        _inlineDialActions.Clear();
        _currentFolderDial = null;
        _currentQuickTextDial = null;
        _folderFilter = string.Empty;
        _folderFilterActive = false;
        _outerSectors.Clear();

        for (int i = 0; i < actions.Count && i < menu.Sectors.Count; i++)
        {
            if (actions[i] is { } action) _contextActions[menu.Sectors[i].Id] = action;
        }
        if (outerActions != null)
        {
            for (int i = 0; i < outerActions.Count; i++)
            {
                var action = outerActions[i];
                var sector = new RadialSector
                {
                    MenuId = menu.Id,
                    Index = i,
                    ActionId = action.Id,
                    Label = action.Name,
                    IconGlyph = action.IconGlyph,
                    Color = action.Color,
                    IsEnabled = true
                };
                _contextActions[sector.Id] = action;
                _outerSectors.Add(sector);
            }
        }

        var title = snapshot.PrimaryContextType switch
        {
            ContextType.TextSelection => "Text Selection",
            ContextType.Url => "URL Link",
            ContextType.FileSelection => $"{snapshot.SelectedFilePaths.Count} Files",
            ContextType.Folder => "Folder",
            ContextType.Clipboard => "Clipboard",
            _ => "Context"
        };

        RadialControl.SetContextInfo(title, regularMenu == null ? "CONTEXT" : "MAIN MENU",
            regularMenu == null
                ? (_glass.LockMenus ? null : "Right-click a sector to customize")
                : (_glass.LockMenus ? "Open the main menu (Tab)" : "Open the main menu (Tab) · Right-click a sector to customize"));
        RadialControl.SetMenu(menu, contextual: true, outerSectors: _outerSectors.Count > 0 ? _outerSectors : null);
    }

    private void OnTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!CanInteract || _selecting || _fading || _currentFolderDial is not { } folderDial) return;
        if (string.IsNullOrEmpty(e.Text)) return;
        var ch = e.Text[0];
        if (ch == '/')
        {
            _folderFilterActive = true;
            LoadFolderDial(folderDial.Path, 0, pushHistory: false, filter: _folderFilter);
            e.Handled = true;
            return;
        }
        if (char.IsControl(ch)) return;
        if (!_folderFilterActive && _folderFilter.Length == 0 && ch is 'q' or 'Q' or 'e' or 'E') return;
        if (_folderFilter.Length >= 32) return;

        _folderFilterActive = true;
        _folderFilter += ch;
        LoadFolderDial(folderDial.Path, 0, pushHistory: false, filter: _folderFilter);
        e.Handled = true;
    }

    private async void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (_currentFolderDial is { } folderDial && !_selecting && CanInteract)
        {
            if (e.Key == Key.F && Keyboard.Modifiers == WpfModifiers.Control)
            {
                _folderFilterActive = true;
                LoadFolderDial(folderDial.Path, 0, pushHistory: false, filter: _folderFilter);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Back && (_folderFilter.Length > 0 || _folderFilterActive))
            {
                if (_folderFilter.Length > 0)
                    _folderFilter = _folderFilter[..^1];
                if (_folderFilter.Length == 0)
                    _folderFilterActive = false;
                LoadFolderDial(folderDial.Path, 0, pushHistory: false, filter: _folderFilter);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape && (_folderFilterActive || _folderFilter.Length > 0))
            {
                _folderFilter = string.Empty;
                _folderFilterActive = false;
                LoadFolderDial(folderDial.Path, 0, pushHistory: false, filter: string.Empty);
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.Back && !_selecting && CanInteract)
        {
            if (RadialControl.IsLevelDialActive)
            {
                RadialControl.HideLevelDial(invokeExit: true);
                e.Handled = true;
                return;
            }
            if (await NavigateBackAsync())
            {
                e.Handled = true;
                return;
            }
        }

        if (e.Key == Key.Escape)
        {
            if (RadialControl.IsLevelDialActive)
            {
                RadialControl.HideLevelDial(invokeExit: true);
                e.Handled = true;
                return;
            }
            e.Handled = true;
            CloseWithFade();
            return;
        }

        if (!CanInteract || _selecting || _fading) return;
        if (e.Key == Key.Tab && SwitchDial())
        {
            e.Handled = true;
            return;
        }
        var modifiers = Keyboard.Modifiers;
        if (e.Key is Key.Q or Key.E && !_folderFilterActive &&
            modifiers is WpfModifiers.None or WpfModifiers.Shift)
        {
            RadialControl.RotateWithKeyboard(e.Key == Key.E ? 1 : -1,
                outer: modifiers.HasFlag(WpfModifiers.Shift));
            e.Handled = true;
            return;
        }
        switch (e.Key)
        {
            case Key.Left:
            case Key.Up:
                RadialControl.MoveSelection(-1);
                e.Handled = true;
                break;
            case Key.Right:
            case Key.Down:
                RadialControl.MoveSelection(1);
                e.Handled = true;
                break;
            case Key.Home:
                RadialControl.SelectFirst();
                e.Handled = true;
                break;
            case Key.Enter:
                RadialControl.SelectHighlighted();
                e.Handled = true;
                break;
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        QueueOutsideDismissal();
    }

    private void OnLevelDeactivated(object? sender, EventArgs e) => QueueOutsideDismissal();

    private bool _suppressOutsideDismissal;

    private void QueueOutsideDismissal()
    {
        if (!CanInteract || _suppressOutsideDismissal || Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            if (CanInteract && !_suppressOutsideDismissal && !IsActive && _levelWindow?.IsActive != true && _editorMenu?.IsOpen != true)
                Dismiss();
        });
    }

    private void ShowLevel(ActionType type)
    {
        if (!CanInteract || SessionToken.IsCancellationRequested) return;
        ISystemLevel? service = type switch
        {
            ActionType.OpenVolume => _serviceProvider?.GetService<AudioLevel>(),
            ActionType.OpenMicrophone => _serviceProvider?.GetService<MicrophoneLevel>(),
            ActionType.OpenBrightness => _serviceProvider?.GetService<DisplayLevel>(),
            _ => null
        };
        if (service == null) return;

        bool isBrightness = type == ActionType.OpenBrightness;
        var title = type switch
        {
            ActionType.OpenVolume => "Volume",
            ActionType.OpenMicrophone => "Microphone",
            ActionType.OpenBrightness => "Brightness",
            _ => "Level"
        };
        var badge = isBrightness ? "BRIGHTNESS" : type == ActionType.OpenMicrophone ? "INPUT" : "VOLUME";
        var step = isBrightness ? _glass.BrightnessStep : _glass.VolumeStep;
        var returnMenu = _menu;
        var returnContext = _contextDial;
        var wasContextual = _contextSnapshot != null;

        _ = OpenIntegratedLevelAsync();

        async Task OpenIntegratedLevelAsync()
        {
            try
            {
                var devices = await service.DiscoverAsync(SessionToken);
                if (devices.Count == 0 || !CanInteract)
                {
                    Report(ActionResult.Fail(isBrightness ? "No display supports brightness control." : "No audio device available."));
                    return;
                }
                var reading = await service.ReadAsync(devices[0].Id, SessionToken);
                var devId = devices[0].Id;

                RadialControl.ShowLevelDial(
                    title,
                    badge,
                    reading.Percent,
                    isBrightness,
                    step,
                    onChanged: pct => _ = ApplyLevelAsync(devId, pct),
                    onExit: () =>
                    {
                        if (wasContextual && returnContext is { } ctx && !ctx.Snapshot.IsExpired)
                            LoadContextMenu(ctx.Menu, ctx.Snapshot, ctx.Actions, _regularRoot);
                        else if (returnMenu != null)
                            LoadMenu(returnMenu);
                    },
                    onMute: isBrightness ? null : () => _ = ToggleIntegratedMuteAsync(devId));
                if (reading.Muted == true) RadialControl.UpdateLevelDialReading(reading.Percent, muted: true);
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException)
            {
                Report(ActionResult.Fail(isBrightness ? "Brightness control unavailable." : "Audio device unavailable."));
            }

            async Task ApplyLevelAsync(string deviceId, double pct)
            {
                try { await service.SetAsync(deviceId, pct, SessionToken); }
                catch (COMException) { }
            }

            async Task ToggleIntegratedMuteAsync(string deviceId)
            {
                try
                {
                    await service.ToggleMuteAsync(deviceId, SessionToken);
                    var r = await service.ReadAsync(deviceId, SessionToken);
                    RadialControl.UpdateLevelDialReading(r.Percent, r.Muted == true);
                }
                catch (COMException) { }
            }
        }
    }

    private void OnLevelClosed(object? sender, EventArgs e)
    {
        if (sender is not LevelWindow level) return;
        level.Deactivated -= OnLevelDeactivated;
        level.Closed -= OnLevelClosed;
        if (!ReferenceEquals(level, _levelWindow)) return;
        _levelWindow = null;
    }

    protected override void OnClosed(EventArgs e)
    {
        RadialControl.SectorSelected -= OnSectorSelected;
        RadialControl.CenterHubClicked -= OnCenterHubClicked;
        RadialControl.CenterDragStarted -= OnCenterDragStarted;
        RadialControl.CenterDragCancelled -= OnCenterDragCancelled;
        RadialControl.SectorEditRequested -= OnSectorEditRequested;
        RadialControl.EmptySectorClicked -= OnEmptySectorClicked;
        KeyDown -= OnKeyDown;
        TextInput -= OnTextInput;
        base.OnClosed(e);

    }

    private async void OnSectorSelected(object? sender, RadialSector sector)
    {
        try
        {
            await SelectSectorAsync(sector);
        }
        catch (OperationCanceledException) when (SessionToken.IsCancellationRequested)
        {
        }
        catch (DbException ex)
        {
            _serviceProvider.GetRequiredService<ILogger<RadialMenuWindow>>()
                .LogError(ex, "Radial action lookup failed. Session={SessionId}", Session?.Id);
            Report(ActionResult.Fail("Orbit could not read the selected action."));
        }
    }

    private void Report(ActionResult result)
    {
        if (!result.Success)
            _serviceProvider.GetRequiredService<INotificationService>().ShowError(result.ErrorMessage ?? "Action failed.");
    }

    internal async Task SelectSectorAsync(RadialSector sector)
    {
        if (!CanInteract || _selecting || _fading || !sector.IsEnabled)
            return;

        _selecting = true;
        try
        {
            await SelectCoreAsync(sector);
        }
        finally
        {
            _selecting = false;
        }
    }

    private async Task SelectCoreAsync(RadialSector sector)
    {
        // 0. Check if this sector navigates into a SubMenu
        if (!string.IsNullOrEmpty(sector.SubMenuId))
        {
            if (sector.SubMenuId == _menu?.Id || _menuHistory.Any(parent => parent.Id == sector.SubMenuId))
            {
                Report(ActionResult.Fail("This submenu links back to an open parent."));
                return;
            }

            var menuRepo = _serviceProvider.GetRequiredService<IRepository<RadialMenu>>();
            var subMenu = await menuRepo.GetByIdAsync(sector.SubMenuId);
            if (!CanInteract) return;
            if (subMenu != null)
            {
                if (IsApplicationsMenu(subMenu))
                    await LoadPinsAsync();
                if (!CanInteract || SessionToken.IsCancellationRequested) return;
                if (_menu != null) _menuHistory.Push(_menu);
                LoadMenu(subMenu);
                RadialControl.SetContextInfo(subMenu.Name, "BACK");
            }
            else Report(ActionResult.Fail("The assigned submenu no longer exists."));
            return;
        }

        if (!_contextActions.ContainsKey(sector.Id) && !sector.HasAssignment)
        {
            // Empty sectors stay passive on keyboard selection. Right-click opens assignment.
            return;
        }

        if (sector.ActionId is { } inlineId && _inlineDialActions.TryGetValue(inlineId, out var inlineHandler))
        {
            await inlineHandler();
            return;
        }

        if (sector.ActionId is { } id && _actions.TryGetValue(id, out var control) && control.IsEnabled)
        {
            if (control.Type == ActionType.OpenQuickTextPicker)
            {
                await LoadQuickTextDialAsync(pushHistory: true);
                return;
            }
            if (control.Type == ActionType.OpenFolder &&
                string.Equals(control.Arguments, "dial", StringComparison.OrdinalIgnoreCase))
            {
                LoadFolderDial(control.Target, 0, pushHistory: true);
                return;
            }
            switch (control.Type)
            {
                case ActionType.OpenVolume:
                case ActionType.OpenMicrophone:
                case ActionType.OpenBrightness:
                    ShowLevel(control.Type);
                    return;
                case ActionType.VolumeUp:
                case ActionType.VolumeDown:
                case ActionType.VolumeMute:
                    await ExecuteVolumeAndReadoutAsync(control);
                    return;
            }
        }

        await ExecuteAfterDismissalAsync(ct => ExecuteSectorAsync(sector, ct));
    }

    private async Task ExecuteSectorAsync(RadialSector sector, CancellationToken ct)
    {
        // 1. Check if contextual action
        if (_contextActions.TryGetValue(sector.Id, out var ctxAction))
        {
            if (_contextSnapshot != null && !_contextSnapshot.IsExpired && !ct.IsCancellationRequested && ctxAction.CustomExecution != null)
            {
                var snapshot = _contextSnapshot;
                if (Session is { } session &&
                    (snapshot.SessionId != session.Id || snapshot.SensitiveContentFlag ||
                     !_serviceProvider.GetRequiredService<WindowActivationService>().IsValid(session.InputTarget)))
                {
                    Report(ActionResult.Fail("The original context is no longer available."));
                    return;
                }

                if (ctxAction.CanExecute?.Invoke(snapshot) != false)
                    Report(await ctxAction.CustomExecution(snapshot, _serviceProvider));
                else
                    Report(ActionResult.Fail("This action requires context that is no longer available."));
            }
            else if (!ct.IsCancellationRequested)
                Report(ActionResult.Fail("The original context is no longer available."));

            return;
        }

        // 2. Check if standard action
        if (!string.IsNullOrEmpty(sector.ActionId))
        {
            bool pinned = _pinActions.TryGetValue(sector.ActionId, out var app);
            var action = pinned ? app : await _serviceProvider.GetRequiredService<IRepository<OrbitAction>>()
                .GetByIdAsync(sector.ActionId);
            if (ct.IsCancellationRequested) return;
            if (action is { IsEnabled: true } && ActionConfiguration.OpensOverlay(action.Type))
            {
                if (Session == null || !_serviceProvider.GetRequiredService<OverlayLauncher>().TryQueueOverlay(action.Type, Session))
                    Report(ActionResult.Fail("Orbit could not open the assigned picker."));
                return;
            }
            var registry = _serviceProvider.GetRequiredService<ActionExecutorRegistry>();
            var result = action == null ? ActionResult.Fail("The assigned action no longer exists.") :
                await registry.ExecuteAsync(action, Session?.InputTarget ?? default, ct);
            Report(result);
            if (result.Success && action != null)
                _serviceProvider.GetService<INotificationService>()?.ShowSuccess("Executed", action.Name);
            if (pinned && result.Success && action != null)
                await _serviceProvider.GetRequiredService<ApplicationHistory>().RecordLaunchAsync(action);
        }
        else if (!string.IsNullOrEmpty(sector.WorkflowId))
        {
            var workflowRepo = _serviceProvider.GetRequiredService<IRepository<Workflow>>();
            var workflow = await workflowRepo.GetByIdAsync(sector.WorkflowId);
            if (ct.IsCancellationRequested) return;
            if (workflow == null)
                Report(ActionResult.Fail("The assigned workflow no longer exists."));
            else if (!workflow.IsEnabled)
                Report(ActionResult.Fail("The assigned workflow is disabled."));
            else
            {
                var engine = _serviceProvider.GetRequiredService<WorkflowEngine>();
                var result = await engine.ExecuteAsync(workflow, Session?.InputTarget ?? default, ct);
                if (result.Status == WorkflowStatus.Failed || result.Steps.Any(step => !step.Success))
                    Report(ActionResult.Fail(result.Steps.FirstOrDefault(step => !step.Success)?.ErrorMessage ??
                        "A workflow step failed."));
                else if (result.Status == WorkflowStatus.Completed)
                    _serviceProvider.GetRequiredService<INotificationService>()
                        .ShowSuccess($"Completed {result.Steps.Count} workflow step(s).", workflow.Name);
            }
        }
    }
}
