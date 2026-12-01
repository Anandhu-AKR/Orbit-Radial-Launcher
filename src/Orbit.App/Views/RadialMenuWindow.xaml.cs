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
    private ActionType? _levelType;
    private ContextMenu? _editorMenu;
    private readonly Dictionary<string, OrbitAction> _pinActions = new();
    private readonly List<RadialSector> _outerSectors = new();

    public RadialMenuWindow(IServiceProvider serviceProvider)
    {
        InitializeComponent();
        _serviceProvider = serviceProvider;

        RadialControl.SectorSelected += OnSectorSelected;
        RadialControl.CenterHubClicked += OnCenterHubClicked;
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

    }

    internal void ApplyAppearance(UserSettings settings)
    {
        _glass = settings.Glass;
        RadialControl.AllowEditing = !_glass.LockMenus;
        RadialControl.ApplyGlass(_glass, settings.AccentColor);
        _animate = settings.AnimationsEnabled && SystemParameters.ClientAreaAnimation;
        RadialControl.AnimateRotation = _animate;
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

    private void OnCenterHubClicked(object? sender, EventArgs e)
    {
        if (!CanInteract || _selecting) return;
        if (_menuHistory.Count > 0)
        {
            var prev = _menuHistory.Pop();
            LoadMenu(prev);
            if (_menuHistory.Count > 0)
            {
                RadialControl.SetContextInfo(prev.Name, "BACK");
            }
            return;
        }
        if (!SwitchDial()) CloseWithFade();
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
        bool applications = IsApplicationsMenu(menu);
        bool canReturnToContext = ReferenceEquals(menu, _regularRoot) && _contextDial is { } context &&
            !context.Snapshot.IsExpired;
        RadialControl.SetContextInfo("Orbit", canReturnToContext ? "CONTEXT MENU" : "",
            canReturnToContext ? "Open the contextual menu (Tab)" : null);
        RadialControl.SetMenu(menu, outerSectors: applications ? _outerSectors : null);
    }

    private bool IsApplicationsMenu(RadialMenu menu) => menu.IsSubMenu && menu.Sectors.Any(sector =>
        sector.ActionId != null && _actions.TryGetValue(sector.ActionId, out var action) &&
        action.Type == ActionType.OpenApplications);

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
        RadialMenu? regularMenu = null)
    {
        ResetVolumeWheel();
        _menu = menu;
        _contextSnapshot = snapshot;
        _regularRoot = regularMenu;
        _contextDial = (menu, snapshot, actions);
        _contextActions.Clear();

        for (int i = 0; i < actions.Count && i < menu.Sectors.Count; i++)
        {
            if (actions[i] is { } action) _contextActions[menu.Sectors[i].Id] = action;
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
        RadialControl.SetMenu(menu, contextual: true);
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Back && !_selecting && CanInteract && _menuHistory.Count > 0)
        {
            var prev = _menuHistory.Pop();
            LoadMenu(prev);
            if (_menuHistory.Count > 0)
            {
                RadialControl.SetContextInfo(prev.Name, "BACK");
            }
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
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
        if (e.Key is Key.Left or Key.Right &&
            modifiers is WpfModifiers.Control or (WpfModifiers.Control | WpfModifiers.Shift))
        {
            RadialControl.RotateWithKeyboard(e.Key == Key.Right ? 1 : -1,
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

    private void QueueOutsideDismissal()
    {
        if (!CanInteract || Dispatcher.HasShutdownStarted) return;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
        {
            if (CanInteract && !IsActive && _levelWindow?.IsActive != true && _editorMenu?.IsOpen != true)
                Dismiss();
        });
    }

    private void ShowLevel(ActionType type)
    {
        if (_levelWindow is { } existing)
        {
            if (_levelType == type)
            {
                existing.Activate();
                return;
            }
            existing.Dismiss();
        }

        var level = _serviceProvider.GetRequiredService<OverlayLauncher>().CreateLevelWindow(type, _glass);
        level.Owner = this;
        _levelWindow = level;
        _levelType = type;
        level.Deactivated += OnLevelDeactivated;
        level.Closed += OnLevelClosed;

        if (NativeMethods.GetWindowRect(new WindowInteropHelper(this).Handle, out var bounds))
        {
            var center = new NativeMethods.POINT { X = (bounds.Left + bounds.Right) / 2, Y = (bounds.Top + bounds.Bottom) / 2 };
            var work = WindowManager.GetMonitorBounds(center);
            var halfWidth = (int)Math.Ceiling(level.Width * WindowManager.GetDpiScale(center) / 2);
            var workRight = work.Left + work.Width;
            var right = workRight - bounds.Right;
            var left = bounds.Left - work.Left;
            center.X = right >= 2 * halfWidth || right >= left ? bounds.Right + halfWidth : bounds.Left - halfWidth;
            // Keep the positioning anchor on the dial's monitor even when the companion must overlap.
            if (work.Width > 0) center.X = Math.Clamp(center.X, work.Left, workRight - 1);
            _serviceProvider.GetRequiredService<RadialMenuService>().PositionAtCursor(level, center);
        }

        level.Show();
    }

    private void OnLevelClosed(object? sender, EventArgs e)
    {
        if (sender is not LevelWindow level) return;
        level.Deactivated -= OnLevelDeactivated;
        level.Closed -= OnLevelClosed;
        if (!ReferenceEquals(level, _levelWindow)) return;
        _levelWindow = null;
        _levelType = null;
    }

    protected override void OnClosed(EventArgs e)
    {
        RadialControl.SectorSelected -= OnSectorSelected;
        RadialControl.CenterHubClicked -= OnCenterHubClicked;
        RadialControl.SectorEditRequested -= OnSectorEditRequested;
        RadialControl.EmptySectorClicked -= OnEmptySectorClicked;
        KeyDown -= OnKeyDown;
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

        if (sector.ActionId is { } id && _actions.TryGetValue(id, out var control) && control.IsEnabled)
        {
            switch (control.Type)
            {
                case ActionType.OpenVolume:
                case ActionType.OpenMicrophone:
                    ShowLevel(control.Type);
                    return;
                case ActionType.VolumeUp:
                case ActionType.VolumeDown:
                case ActionType.VolumeMute:
                    Report(await _serviceProvider.GetRequiredService<ActionExecutorRegistry>()
                        .ExecuteAsync(control, Session?.InputTarget ?? default, SessionToken));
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
