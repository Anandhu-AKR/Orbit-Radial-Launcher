using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Orbit.Actions.ActionRegistry;
using Orbit.Actions.Context;
using Orbit.Actions.Implementations;
using Orbit.App.ViewModels;
using Orbit.App.Views;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;
using Orbit.Infrastructure.Database;
using Orbit.Infrastructure.Presets;
using Orbit.Infrastructure.Repositories;
using Orbit.Infrastructure.Security;
using Orbit.Infrastructure.Serialization;
using Orbit.Radial.Services;
using Orbit.Windows.Clipboard;
using Orbit.Windows.Context;
using Orbit.Windows.Hotkeys;
using Orbit.Windows.Processes;
using Orbit.Windows.Startup;
using Orbit.Windows.SystemActions;
using Orbit.Windows.Windows;

namespace Orbit.App;

public partial class App : Application
{
    private IHost? _host;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private bool _ownsTrayIcon;
    private Mutex? _mutex;
    private bool _ownsMutex;
    private bool _exiting;
    private bool _sandbox;
    private readonly CancellationTokenSource _appLifetime = new();

    protected override async void OnStartup(StartupEventArgs e)
    {
        _sandbox = e.Args.Contains("--sandbox", StringComparer.Ordinal);
        if (e.Args.Contains("--software-rendering", StringComparer.Ordinal))
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        ApplicationMode.IsSandbox = _sandbox;
        var profileArgument = e.Args.FirstOrDefault(a => a.StartsWith("--sandbox-id=", StringComparison.Ordinal));
        var profileId = Guid.NewGuid();
        if (profileArgument != null && (!_sandbox || !Guid.TryParseExact(profileArgument[13..], "N", out profileId)))
        {
            MessageBox.Show("Use --sandbox with a valid --sandbox-id GUID.", "Orbit Startup Error");
            Shutdown(2);
            return;
        }
        string? sandboxId = _sandbox ? profileId.ToString("N") : null;
        string mutexName = _sandbox ? "Orbit_Sandbox_Current_Mutex" : "Orbit_SingleInstance_Mutex";
        _mutex = new Mutex(true, mutexName, out bool createdNew);
        _ownsMutex = createdNew;
        if (!createdNew)
        {
            MessageBox.Show("Orbit is already running. Check your system tray for the Orbit icon or press Ctrl+Alt+Space.", "Orbit", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);
        DispatcherUnhandledException += (_, args) => ReportFailure(args.Exception, "Dispatcher");

        try
        {
            _host = Host.CreateDefaultBuilder()
                .UseDefaultServiceProvider((_, options) => { options.ValidateOnBuild = true; options.ValidateScopes = true; })
                .ConfigureServices((_, services) =>
                {
                    ConfigureServices(services, Dispatcher);
                    if (sandboxId != null)
                    {
                        string databasePath = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                            "Orbit-sandboxes", sandboxId, "orbit.db");
                        services.AddSingleton<IDatabaseService>(provider => new DatabaseService(
                            provider.GetRequiredService<ILogger<DatabaseService>>(), databasePath));
                    }
                })
                .ConfigureLogging(logging =>
                {
                    logging.SetMinimumLevel(LogLevel.Information);
                    logging.AddDebug();
                })
                .Build();

            await _host.StartAsync(_appLifetime.Token);

            var dbService = _host.Services.GetRequiredService<IDatabaseService>();
            await dbService.InitializeAsync();
            if (_exiting) return;
            bool fresh = await SeedDefaultDataAsync();
            await _host.Services.GetRequiredService<PresetService>().SeedBuiltInPresetsAsync();
            var settings = await _host.Services.GetRequiredService<ISettingsRepository>().GetAsync();
            if (_sandbox && fresh)
            {
                settings.RadialActivationKey = "Ctrl+Alt+Shift+F9";
                settings.QuickTextPickerKey = "Ctrl+Alt+Shift+F10";
                settings.WindowSwitcherActivationKey = "Ctrl+Alt+Shift+F11";
                await _host.Services.GetRequiredService<ISettingsRepository>().SaveAsync(settings);
            }

            if (_exiting) return;
            _appLifetime.Token.ThrowIfCancellationRequested();
            SetupTrayIcon();
            await _host.Services.GetRequiredService<AppHotkeys>().StartAsync(settings, _appLifetime.Token);

            if (settings.StartWithWindows && !_sandbox)
            {
                var startupService = _host.Services.GetService<IStartupService>();
                startupService?.SetStartupEnabled(true);
            }

            bool isSilentLaunch = e.Args.Contains("--startup", StringComparer.OrdinalIgnoreCase)
                || e.Args.Contains("--tray", StringComparer.OrdinalIgnoreCase)
                || settings.StartMinimized;

            if (!isSilentLaunch)
                ShowMainWindow();
            else
                _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                    () => WindowManager.TrimWorkingSet());
        }
        catch (OperationCanceledException) when (_exiting)
        {
        }
        catch (Exception ex)
        {
            ReportFailure(ex, "Startup");
            MessageBox.Show("Orbit could not start. See the application log for details.",
                "Orbit Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApplication();
        }
    }
    internal static void ConfigureServices(IServiceCollection services, System.Windows.Threading.Dispatcher dispatcher)
    {
        // Database
        services.AddSingleton<IDatabaseService, DatabaseService>();
        services.AddSingleton<DatabaseBackup>();
        services.AddSingleton<AppDiagnostics>();

        // Repositories
        services.AddSingleton<ISnippetRepository, SnippetRepository>();
        services.AddSingleton<ISnippetCategoryRepository, SnippetCategoryRepository>();
        services.AddSingleton<IRepository<OrbitAction>, ActionRepository>();
        services.AddSingleton<IRepository<HotkeyBinding>, HotkeyBindingRepository>();
        services.AddSingleton<IRepository<RadialMenu>, RadialMenuRepository>();
        services.AddSingleton<IRepository<Workflow>, WorkflowRepository>();
        services.AddSingleton<IRepository<ExecutionLog>, ExecutionLogRepository>();
        services.AddSingleton<IRepository<Profile>, ProfileRepository>();
        services.AddSingleton<ISettingsRepository, SettingsRepository>();
        services.AddSingleton<IRepository<ApplicationRule>, ApplicationRuleRepository>();
        services.AddSingleton<IRepository<Bookmark>, BookmarkRepository>();
        services.AddSingleton<IRepository<BookmarkCategory>, BookmarkCategoryRepository>();
        services.AddSingleton<IRepository<FileFavorite>, FileFavoriteRepository>();
        services.AddSingleton<IRepository<Preset>, PresetRepository>();

        // Services
        services.AddSingleton<IProtectionService, ProtectionService>();
        services.AddSingleton<ITemplateEngine, TemplateEngine>();
        services.AddSingleton(dispatcher);
        services.AddSingleton<IClipboardAccess, WpfClipboardAccess>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IWindowPlatform, WindowPlatform>();
        services.AddSingleton<KeyboardInputService>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<HotkeyService>();
        services.AddSingleton<IHotkeyService>(sp => sp.GetRequiredService<HotkeyService>());
        services.AddSingleton<ProcessService>();
        services.AddSingleton<Orbit.Windows.Processes.ApplicationLibrary>();
        services.AddSingleton<AudioLevel>();
        services.AddSingleton<MicrophoneLevel>();
        services.AddSingleton<DisplayLevel>();
        services.AddSingleton<ApplicationHistory>();
        services.AddSingleton<WindowManager>();
        services.AddSingleton<RadialMenuService>();
        services.AddSingleton<WindowEnumerationService>();
        services.AddSingleton<WindowActivationService>();
        services.AddSingleton<PresetService>();
        services.AddSingleton<IStartupService, WindowsStartupService>();
        services.AddSingleton<ClipboardHistoryService>();
        services.AddSingleton<FocusTimerService>();

        // Context Engine
        services.AddSingleton<ForegroundCaptureService>();
        services.AddSingleton<IContextClassifier, ContextClassifier>();
        services.AddSingleton<IContextProvider, FileExplorerContextProvider>();
        services.AddSingleton<IContextProvider, UIAutomationTextContextProvider>();
        services.AddSingleton<IContextProvider, BrowserContextProvider>();
        services.AddSingleton<IContextProvider, ClipboardContextProvider>();
        services.AddSingleton<IContextCoordinator, ContextCoordinator>();
        services.AddSingleton<ContextActionRegistry>();

        // Action executors
        services.AddSingleton<IActionExecutor, LaunchApplicationExecutor>();
        services.AddSingleton<IActionExecutor, LaunchWithArgumentsExecutor>();
        services.AddSingleton<IActionExecutor, OpenWebsiteExecutor>();
        services.AddSingleton<IActionExecutor, OpenFileExecutor>();
        services.AddSingleton<IActionExecutor, OpenFolderExecutor>();
        services.AddSingleton<IActionExecutor, FocusProcessExecutor>();
        services.AddSingleton<IActionExecutor, MinimizeWindowExecutor>();
        services.AddSingleton<IActionExecutor, MaximizeWindowExecutor>();
        services.AddSingleton<IActionExecutor, RestoreWindowExecutor>();
        services.AddSingleton<IActionExecutor, LockWorkstationExecutor>();
        services.AddSingleton<IActionExecutor, ShowDesktopExecutor>();
        services.AddSingleton<IActionExecutor, OpenSettingsExecutor>();
        services.AddSingleton<IActionExecutor, OpenFileExplorerExecutor>();
        services.AddSingleton<IActionExecutor, OpenTaskManagerExecutor>();
        services.AddSingleton<IActionExecutor, LaunchTerminalExecutor>();
        services.AddSingleton<IActionExecutor, ShowNotificationExecutor>();
        services.AddSingleton<IActionExecutor, WaitExecutor>();
        services.AddSingleton<IActionExecutor, SnippetActionExecutor>();
        services.AddSingleton<IActionExecutor, SendKeyboardShortcutExecutor>();
        services.AddSingleton<IActionExecutor, RunPowerShellExecutor>();
        services.AddSingleton<IActionExecutor, RunTaskSchedulerExecutor>();
        services.AddSingleton<IActionExecutor, OpenBookmarkExecutor>();
        services.AddSingleton<IActionExecutor, OpenFavoriteFileExecutor>();
        services.AddSingleton<IActionExecutor, PackagedApplicationExecutor>();
        foreach (var actionType in new[] { ActionType.VolumeUp, ActionType.VolumeDown, ActionType.VolumeMute })
            services.AddSingleton<IActionExecutor>(provider => new VolumeActionExecutor(actionType,
                provider.GetRequiredService<AudioLevel>(), provider.GetRequiredService<ISettingsRepository>()));
        services.AddSingleton<ActionExecutorRegistry>();

        // Workflow engine
        services.AddSingleton<Orbit.Workflows.Engine.WorkflowEngine>();

        // ViewModels
        services.AddTransient<MainViewModel>();
        services.AddTransient<OverviewViewModel>();
        services.AddTransient<ShortcutsViewModel>();
        services.AddTransient<QuickTextViewModel>();
        services.AddTransient<ClipboardViewModel>();
        services.AddTransient<WorkflowsViewModel>();
        services.AddTransient<ProfilesViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<RadialMenuViewModel>();
        services.AddTransient<ActionsViewModel>();
        services.AddSingleton<ActionCatalog>();
        services.AddSingleton<StarterMenuService>();

        // Views
        services.AddSingleton<OverlayLauncher>();
        services.AddSingleton<AppHotkeys>();
        services.AddTransient<MainWindow>();
        services.AddSingleton<SnippetInsertionService>();
        services.AddTransient<QuickTextPickerWindow>();
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Text = _sandbox ? "Orbit Sandbox" : "Orbit — Native Productivity",
            Visible = true
        };

        // Load multi-res branded icon or generate high-contrast vector icon
        try
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var candidates = new[]
            {
                System.IO.Path.Combine(baseDir, "assets", "branding", "orbit.ico"),
                System.IO.Path.GetFullPath(System.IO.Path.Combine(baseDir, "..", "..", "..", "..", "assets", "branding", "orbit.ico"))
            };
            var icoPath = candidates.FirstOrDefault(System.IO.File.Exists);
            if (icoPath != null)
            {
                _trayIcon.Icon = new System.Drawing.Icon(icoPath, 32, 32);
                _ownsTrayIcon = true;
            }
            else
            {
                using var bmp = new System.Drawing.Bitmap(32, 32);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.Clear(System.Drawing.Color.Transparent);
                    using var pen = new System.Drawing.Pen(System.Drawing.ColorTranslator.FromHtml("#F5F6F8"), 3.5f);
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    g.DrawArc(pen, 5, 5, 22, 22, 68, 270);
                    using var cobaltBrush = new System.Drawing.SolidBrush(System.Drawing.ColorTranslator.FromHtml("#536DFE"));
                    g.FillEllipse(cobaltBrush, 13, 13, 7, 7);
                    g.FillEllipse(cobaltBrush, 22, 5, 5, 5);
                }
                var handle = bmp.GetHicon();
                try
                {
                    _trayIcon.Icon = (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone();
                    _ownsTrayIcon = true;
                }
                finally
                {
                    Orbit.Windows.Native.NativeMethods.DestroyIcon(handle);
                }
            }
        }
        catch
        {
            _trayIcon.Icon = System.Drawing.SystemIcons.Application;
        }

        var contextMenu = new System.Windows.Forms.ContextMenuStrip();
        contextMenu.Items.Add("Open Orbit", null, (_, _) => ShowMainWindow());
        contextMenu.Items.Add("-");
        contextMenu.Items.Add("Exit", null, (_, _) => ExitApplication());
        _trayIcon.ContextMenuStrip = contextMenu;
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    public void ShowMainWindow()
    {
        if (_exiting || _host == null) return;

        var mainWindow = Windows.OfType<MainWindow>().FirstOrDefault();
        if (mainWindow == null)
        {
            mainWindow = _host!.Services.GetRequiredService<MainWindow>();
            if (_sandbox) mainWindow.Title = "Orbit Sandbox";
            mainWindow.Show();
        }
        else
        {
            mainWindow.Show();
            mainWindow.WindowState = WindowState.Normal;
            mainWindow.Activate();
        }
    }

    internal async Task EditSectorAsync(string menuId, string sectorId, SectorEditMode mode)
    {
        ShowMainWindow();
        if (Windows.OfType<MainWindow>().FirstOrDefault() is { } window)
            await window.EditSectorAsync(menuId, sectorId, mode);
    }

    internal async Task ShowSettingsAsync()
    {
        ShowMainWindow();
        if (Windows.OfType<MainWindow>().FirstOrDefault() is { } window) await window.ShowSettingsAsync();
    }

    public async void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        var overlaysStopped = StopInteraction();

        try
        {
            if (_host != null)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await overlaysStopped.WaitAsync(timeout.Token);
                await _host.StopAsync(timeout.Token);
            }
        }
        catch (Exception ex)
        {
            LogFailure(ex, "Shutdown");
        }
        finally
        {
            Shutdown();
        }
    }

    private Task StopInteraction()
    {
        if (!_appLifetime.IsCancellationRequested)
            _appLifetime.Cancel();

        var overlaysStopped = _host?.Services.GetService<OverlayLauncher>()?.Shutdown() ?? Task.CompletedTask;
        _host?.Services.GetService<AppHotkeys>()?.Dispose();
        _host?.Services.GetService<IHotkeyService>()?.Dispose();

        if (_trayIcon != null)
        {
            var menu = _trayIcon.ContextMenuStrip;
            var icon = _trayIcon.Icon;
            _trayIcon.Dispose();
            menu?.Dispose();
            if (_ownsTrayIcon) icon?.Dispose();
            _trayIcon = null;
        }

        foreach (var window in Windows.OfType<MainWindow>())
            window.PrepareToExit();

        return overlaysStopped;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        _ = StopInteraction();
        _host?.Dispose();
        if (_ownsMutex) _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        _appLifetime.Dispose();
        base.OnExit(e);
    }

    private void ReportFailure(Exception exception, string operation)
    {
        _host?.Services.GetService<AppDiagnostics>()?.Record("Application", operation, exception);
        LogFailure(exception, operation);
    }

    private void LogFailure(Exception ex, string operation)
    {
        var logger = _host?.Services.GetService<ILogger<App>>();
        if (logger != null)
            logger.LogError(ex, "Orbit {Operation} failed", operation);
        else
            System.Diagnostics.Trace.TraceError("Orbit {0} failed: {1}", operation, ex);
    }
    private async Task<bool> SeedDefaultDataAsync()
    {
        var profileRepo = _host!.Services.GetRequiredService<IRepository<Profile>>();
        var existing = await profileRepo.GetAllAsync();
        if (existing.Count > 0) return false;

        // Seed profiles
        var defaultProfile = new Profile { Name = "Default", IconGlyph = "\uE77B", Color = "#6366F1", IsActive = true, IsDefault = true };
        await profileRepo.InsertAsync(defaultProfile);
        await profileRepo.InsertAsync(new Profile { Name = "Development", IconGlyph = "\uE943", Color = "#10B981" });
        await profileRepo.InsertAsync(new Profile { Name = "Work", IconGlyph = "\uE821", Color = "#3B82F6" });
        await profileRepo.InsertAsync(new Profile { Name = "Gaming", IconGlyph = "\uE7FC", Color = "#EF4444" });

        // Update settings with default profile
        var settingsRepo = _host.Services.GetRequiredService<ISettingsRepository>();
        var settings = await settingsRepo.GetAsync();
        settings.ActiveProfileId = defaultProfile.Id;
        await settingsRepo.SaveAsync(settings);

        // Seed snippet categories
        var catRepo = _host.Services.GetRequiredService<ISnippetCategoryRepository>();
        var categories = new[]
        {
            new SnippetCategory { Name = "Personal Information", IconGlyph = "\uE77B", Color = "#6366F1", SortOrder = 0, IsBuiltIn = true },
            new SnippetCategory { Name = "Professional Information", IconGlyph = "\uE821", Color = "#3B82F6", SortOrder = 1, IsBuiltIn = true },
            new SnippetCategory { Name = "Frequently Used Text", IconGlyph = "\uE8C8", Color = "#10B981", SortOrder = 2, IsBuiltIn = true },
            new SnippetCategory { Name = "Templates", IconGlyph = "\uE8A5", Color = "#F59E0B", SortOrder = 3, IsBuiltIn = true },
            new SnippetCategory { Name = "Developer Snippets", IconGlyph = "\uE943", Color = "#EF4444", SortOrder = 4, IsBuiltIn = true },
            new SnippetCategory { Name = "Custom", IconGlyph = "\uE8D7", Color = "#8B5CF6", SortOrder = 5, IsBuiltIn = false }
        };
        foreach (var c in categories) await catRepo.InsertAsync(c);

        // Seed sample snippets
        var snippetRepo = _host.Services.GetRequiredService<ISnippetRepository>();
        await snippetRepo.InsertAsync(new Snippet
        {
            Title = "Full Name", Content = "Your Name Here", CategoryId = categories[0].Id,
            Tags = "name,personal", IsFavorite = true
        });
        await snippetRepo.InsertAsync(new Snippet
        {
            Title = "Email Address", Content = "your.email@example.com", CategoryId = categories[0].Id,
            Tags = "email,personal", IsFavorite = true
        });
        await snippetRepo.InsertAsync(new Snippet
        {
            Title = "Phone Number", Content = "+1 (555) 000-0000", CategoryId = categories[0].Id,
            Tags = "phone,personal"
        });
        await snippetRepo.InsertAsync(new Snippet
        {
            Title = "Home Address", Content = "123 Main Street\nCity, State 00000", CategoryId = categories[0].Id,
            Tags = "address,personal"
        });
        await snippetRepo.InsertAsync(new Snippet
        {
            Title = "Email Greeting", Content = "Hi {{clipboard}},\n\nThank you for reaching out.\n\nBest regards,\nYour Name",
            CategoryId = categories[2].Id, Tags = "greeting,email"
        });
        var dateSnippet = new Snippet
        {
            Title = "Date Stamp", Content = "Date: {{date}} Time: {{time}}", CategoryId = categories[2].Id,
            Tags = "date,time,stamp"
        };
        await snippetRepo.InsertAsync(dateSnippet);

        await _host.Services.GetRequiredService<StarterMenuService>().CreateAsync(defaultProfile.Id, initial: true, glass: true);
        return true;
    }
}
