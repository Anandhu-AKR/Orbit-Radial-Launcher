using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Windows.Threading;
using Orbit.Actions.ActionRegistry;
using Orbit.App.ViewModels;
using Orbit.Core.Interfaces;
using Orbit.Workflows.Engine;
using Orbit.Core.Models;
using Orbit.Radial.Services;
using Orbit.Windows.Windows;
using Orbit.Windows.SystemActions;
using Orbit.Windows.Processes;
using Orbit.Infrastructure.Repositories;

namespace Orbit.App.Views;

public sealed class OverlayLauncher
{
    private readonly IServiceProvider _serviceProvider;
    private readonly RadialMenuService _radialService;
    private readonly IRepository<RadialMenu> _menuRepo;
    private readonly ISettingsRepository _settingsRepo;
    private readonly ILogger<OverlayLauncher> _logger;
    private readonly INotificationService _notifications;
    private readonly OverlayCoordinator _coordinator;
    private readonly WindowActivationService _windows;

    public OverlayLauncher(IServiceProvider serviceProvider, RadialMenuService radialService,
        IRepository<RadialMenu> menuRepo, ISettingsRepository settingsRepo,
        ILogger<OverlayLauncher> logger, INotificationService notifications, WindowActivationService windows,
        IWindowPlatform platform)
    {
        _serviceProvider = serviceProvider;
        _radialService = radialService;
        _menuRepo = menuRepo;
        _settingsRepo = settingsRepo;
        _logger = logger;
        _notifications = notifications;
        _windows = windows;
        _coordinator = new OverlayCoordinator(Dispatcher.CurrentDispatcher, () => platform.IsKeyDown(0x1B));
    }

    internal Task ShowRadialAsync() => OpenAsync("radial menu", session => CreateRadialAsync(session));

    internal Task ShowContextRadialAsync() =>
        OpenAsync("contextual dial", session => CreateRadialAsync(session, contextOnly: true));

    internal Task ActivateRadialAsync(bool toggle) =>
        toggle && _coordinator.ActiveWindow is RadialMenuWindow ? _coordinator.CancelActive() : ShowRadialAsync();

    internal OverlaySession? OpenMouseRadial()
    {
        if (_coordinator.CurrentSession != null) return null;
        _ = ShowRadialAsync();
        return _coordinator.CurrentSession;
    }

    internal void ReleaseRadial(OverlaySession session)
    {
        if (!ReferenceEquals(session, _coordinator.CurrentSession)) return;
        if (session.Window is RadialMenuWindow radial) radial.SelectAtPointer();
        else _ = _coordinator.CancelActive();
    }

    internal Task ShowAssignedAsync(ActionType type) => OpenAsync("assigned overlay", session => CreateAssignedOverlayAsync(type, session));

    internal Task ShowQuickPickerAsync() => OpenAsync("Quick Text picker", CreateQuickPickerAsync);

    private Task<OverlayWindow?> CreateQuickPickerAsync(OverlaySession _)
    {
        var picker = _serviceProvider.GetRequiredService<QuickTextPickerWindow>();
        picker.WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen;
        return Task.FromResult<OverlayWindow?>(picker);
    }

    internal Task ShowSwitcherAsync() => OpenAsync("app switcher", CreateSwitcherAsync);

    private async Task<OverlayWindow?> CreateSwitcherAsync(OverlaySession session)
    {
        var settings = await _settingsRepo.GetAsync();
        session.Token.ThrowIfCancellationRequested();
        return new WindowSwitcherWindow(_serviceProvider.GetRequiredService<WindowEnumerationService>(),
            _windows, _notifications, settings.ExcludedSwitcherProcesses);
    }

    internal bool TryQueueOverlay(ActionType type, OverlaySession session)
    {
        if (!ActionConfiguration.OpensOverlay(type)) return false;
        var target = session.InputTarget;
        return _coordinator.QueueFollowUp(session, () => _ = OpenAsync("assigned overlay",
            next => CreateAssignedOverlayAsync(type, next), target));
    }

    private async Task<OverlayWindow?> CreateAssignedOverlayAsync(ActionType type, OverlaySession session)
    {
        switch (type)
        {
            case ActionType.OpenQuickTextPicker: return await CreateQuickPickerAsync(session);
            case ActionType.OpenAppSwitcher: return await CreateSwitcherAsync(session);
            case ActionType.OpenApplications:
                return new ApplicationsWindow(_serviceProvider.GetRequiredService<ApplicationLibrary>(),
                    _serviceProvider.GetRequiredService<WindowEnumerationService>(), _windows,
                    _serviceProvider.GetRequiredService<ActionExecutorRegistry>(), _notifications,
                    _serviceProvider.GetRequiredService<ApplicationHistory>());
            case ActionType.OpenOrbitSettings:
                if (System.Windows.Application.Current is App app) await app.ShowSettingsAsync();
                return null;
            case ActionType.OpenVolume:
            case ActionType.OpenBrightness:
            case ActionType.OpenMicrophone:
                var preferences = (await _settingsRepo.GetAsync()).Glass;
                session.Token.ThrowIfCancellationRequested();
                return CreateLevelWindow(type, preferences);
            default: return null;
        }
    }

    internal LevelWindow CreateLevelWindow(ActionType type, GlassPreferences preferences) => type switch
    {
        ActionType.OpenVolume => new("Volume", _serviceProvider.GetRequiredService<AudioLevel>(), true, preferences.VolumeStep),
        ActionType.OpenMicrophone => new("Microphone", _serviceProvider.GetRequiredService<MicrophoneLevel>(), true, preferences.VolumeStep),
        ActionType.OpenBrightness => new("Brightness", _serviceProvider.GetRequiredService<DisplayLevel>(), false, preferences.BrightnessStep),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    internal Task RunBindingAsync(HotkeyBinding binding) => OpenAsync("configured shortcut", async session =>
    {
        var settings = await _settingsRepo.GetAsync();
        if (!string.Equals(binding.Scope, "Global", StringComparison.OrdinalIgnoreCase) ||
            (!string.IsNullOrEmpty(binding.ProfileId) && binding.ProfileId != settings.ActiveProfileId))
            return null;

        var invocationTarget = CurrentBindingTarget(session);
        if (invocationTarget.IsKnown && !await _serviceProvider.GetRequiredService<KeyboardInputService>()
                .WaitForModifiersAsync(invocationTarget, session.Token))
            invocationTarget = default;
        session.Token.ThrowIfCancellationRequested();
        ActionResult? result = null;
        if (!string.IsNullOrEmpty(binding.SnippetId))
        {
            var snippet = await _serviceProvider.GetRequiredService<ISnippetRepository>().GetByIdAsync(binding.SnippetId);
            result = snippet == null ? ActionResult.Fail("The configured snippet no longer exists.") :
                await _serviceProvider.GetRequiredService<SnippetInsertionService>().UseAsync(snippet,
                    snippet.InsertionMode == InsertionMode.PasteToApplication, invocationTarget, session.Token);
        }
        else if (!string.IsNullOrEmpty(binding.ActionId))
        {
            var action = await _serviceProvider.GetRequiredService<IRepository<OrbitAction>>().GetByIdAsync(binding.ActionId);
            if (action != null && action.IsEnabled)
            {
                if (ActionConfiguration.OpensOverlay(action.Type))
                    return await CreateAssignedOverlayAsync(action.Type, session);
                result = await _serviceProvider.GetRequiredService<ActionExecutorRegistry>()
                    .ExecuteAsync(action, invocationTarget, session.Token);
            }
            else
                result = ActionResult.Fail("The configured action is unavailable.");
        }
        else if (!string.IsNullOrEmpty(binding.WorkflowId))
        {
            var workflow = await _serviceProvider.GetRequiredService<IRepository<Workflow>>().GetByIdAsync(binding.WorkflowId);
            if (workflow == null)
                result = ActionResult.Fail("The configured workflow no longer exists.");
            else if ((await _serviceProvider.GetRequiredService<WorkflowEngine>()
                .ExecuteAsync(workflow, invocationTarget, session.Token)).Status == WorkflowStatus.Failed)
                result = ActionResult.Fail("A workflow step failed.");
        }

        if (result is { Success: false } && !session.Token.IsCancellationRequested)
            _notifications.ShowError(result.ErrorMessage ?? "The shortcut action failed.");

        return null;
    });

    private WindowTarget CurrentBindingTarget(OverlaySession session) =>
        _windows.IsForeground(session.Target) ? session.Target : default;

    internal Task Shutdown() => _coordinator.Shutdown();
    internal Task CancelActive() => _coordinator.CancelActive();

    private async Task OpenAsync(string name, Func<OverlaySession, Task<OverlayWindow?>> createWindow,
        WindowTarget? retainedTarget = null)
    {
        try
        {
            await _coordinator.OpenAsync(session =>
            {
                session.Target = retainedTarget ?? _windows.CaptureForeground();
                return PrepareAsync(session);
            });

            async Task<OverlayWindow?> PrepareAsync(OverlaySession session)
            {
                var window = await createWindow(session);
                if (window != null)
                    session.CanUseOriginalTarget = retainedTarget.HasValue ?
                        _windows.IsValid(session.Target) : _windows.IsForeground(session.Target);
                return window;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to open {Overlay}", name);
            _notifications.ShowError($"Could not open the {name}.");
        }
    }

    private async Task<OverlayWindow?> CreateRadialAsync(OverlaySession session, bool contextOnly = false)
    {
        var target = session.Target;
        var cursor = Orbit.Windows.SystemActions.WindowManager.GetCursorPosition();
        var settings = await _settingsRepo.GetAsync();

        ContextSnapshot? contextSnapshot = null;
        IReadOnlyList<ContextActionDescriptor> contextActions = Array.Empty<ContextActionDescriptor>();

        try
        {
            bool captureContext = settings.EnableContextAwareness &&
                (contextOnly || string.IsNullOrWhiteSpace(settings.Glass.ContextRadialKey));
            var coordinator = captureContext ? _serviceProvider.GetService<IContextCoordinator>() : null;
            if (coordinator != null)
            {
                contextSnapshot = await coordinator.CaptureContextAsync(target, session.Id, session.Token);
                if (contextSnapshot != null && contextSnapshot.PrimaryContextType != ContextType.None)
                {
                    var actionRegistry = _serviceProvider.GetService<Orbit.Actions.Context.ContextActionRegistry>();
                    if (actionRegistry != null)
                    {
                        contextActions = actionRegistry.GetActionsForContext(contextSnapshot, settings.Glass);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Context capture failed in session {SessionId}", session.Id);
        }

        session.Token.ThrowIfCancellationRequested();
        var regularMenu = await ResolveRegularMenuAsync(target, settings.ActiveProfileId, session);
        session.Token.ThrowIfCancellationRequested();
        RadialMenu menu;
        bool contextual = contextSnapshot != null && contextActions.Count > 0 &&
            !contextSnapshot.IsExpired && !contextSnapshot.SensitiveContentFlag && _windows.IsForeground(target);

        if (contextOnly && !contextual)
        {
            _notifications.ShowInfo(settings.EnableContextAwareness
                ? "No contextual actions are available for this selection."
                : "Enable Context Awareness in Settings to use the contextual dial.");
            return null;
        }

        // 2. If contextual actions exist, load dynamic contextual radial menu
        if (contextual)
        {
            int sectorCount = contextActions.Count switch
            {
                <= 4 => 4,
                <= 6 => 6,
                <= 8 => 8,
                <= 10 => 10,
                _ => 12
            };

            var dynamicMenu = new RadialMenu
            {
                Name = $"{contextSnapshot!.PrimaryContextType} Actions",
                SectorCount = sectorCount,
                InnerRadius = 50,
                OuterRadius = 180,
                Sectors = new List<RadialSector>()
            };

            for (int i = 0; i < contextActions.Count && i < sectorCount; i++)
            {
                var act = contextActions[i];
                dynamicMenu.Sectors.Add(new RadialSector
                {
                    Id = Guid.NewGuid().ToString(),
                    MenuId = dynamicMenu.Id,
                    Index = i,
                    Label = act.Name,
                    IconGlyph = act.IconGlyph,
                    Color = act.Color,
                    IsEnabled = act.IsEnabled
                });
            }

            while (dynamicMenu.Sectors.Count < sectorCount)
            {
                int idx = dynamicMenu.Sectors.Count;
                dynamicMenu.Sectors.Add(new RadialSector
                {
                    Id = Guid.NewGuid().ToString(),
                    MenuId = dynamicMenu.Id,
                    Index = idx,
                    Label = $"-",
                    IconGlyph = "\uE7FC",
                    Color = "#475569",
                    IsEnabled = false
                });
            }

            menu = dynamicMenu;
        }
        else if (regularMenu != null) menu = regularMenu;
        else return null;

        session.Token.ThrowIfCancellationRequested();
        var radialWindow = new RadialMenuWindow(_serviceProvider);
        radialWindow.ApplyAppearance(settings);
        if (regularMenu != null)
            radialWindow.SetActionDetails(await _serviceProvider.GetRequiredService<IRepository<OrbitAction>>().GetAllAsync());
        session.Token.ThrowIfCancellationRequested();
        if (contextual)
            radialWindow.LoadContextMenu(menu, contextSnapshot!, contextActions, regularMenu);
        else
            radialWindow.LoadMenu(menu);

        _radialService.PositionAtCursor(radialWindow, cursor);
        return radialWindow;
    }

    private async Task<RadialMenu?> ResolveRegularMenuAsync(WindowTarget target, string activeProfile, OverlaySession session)
    {
        RadialMenu? targetMenu = null;

        // 2. Check for Application-Aware menu rule
        try
        {
            var ruleRepo = _serviceProvider.GetService<IRepository<ApplicationRule>>();
            if (ruleRepo != null && _windows.IsValid(target))
            {
                var original = _serviceProvider.GetRequiredService<Orbit.Windows.Context.ForegroundCaptureService>()
                    .CaptureWindow(target.Handle);

                var rules = await ruleRepo.GetAllAsync();
                var matchedRules = rules
                    .Where(r => r.IsEnabled && !string.IsNullOrEmpty(r.RadialMenuId) &&
                        (string.IsNullOrEmpty(r.ProfileId) || r.ProfileId == activeProfile) &&
                        string.Equals(r.ProcessName, original.ProcessName, StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrWhiteSpace(r.WindowTitlePattern) ||
                         original.WindowTitle.Contains(r.WindowTitlePattern, StringComparison.OrdinalIgnoreCase)))
                    .OrderByDescending(r => r.Priority)
                    .ThenByDescending(r => !string.IsNullOrWhiteSpace(r.WindowTitlePattern));

                foreach (var rule in matchedRules)
                {
                    targetMenu = await _menuRepo.GetByIdAsync(rule.RadialMenuId!);
                    if (targetMenu != null) break;
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Application rule lookup failed in session {SessionId}", session.Id);
        }

        // 3. Fallback to default Radial Menu
        if (targetMenu == null)
        {
            var menus = await _menuRepo.GetAllAsync();
            targetMenu = menus.FirstOrDefault(menu => menu.ProfileId == activeProfile && menu.IsDefault) ??
                menus.FirstOrDefault(menu => string.IsNullOrEmpty(menu.ProfileId) && menu.IsDefault) ??
                menus.FirstOrDefault(menu => menu.ProfileId == activeProfile) ??
                menus.FirstOrDefault(menu => string.IsNullOrEmpty(menu.ProfileId)) ??
                menus.FirstOrDefault(menu => menu.IsDefault) ?? menus.FirstOrDefault();
        }

        return targetMenu;
    }
}
