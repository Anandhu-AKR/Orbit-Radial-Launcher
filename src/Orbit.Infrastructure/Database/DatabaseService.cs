using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Orbit.Core.Interfaces;

namespace Orbit.Infrastructure.Database;

public class DatabaseService : IDatabaseService
{
    private readonly string _connectionString;
    private readonly ILogger<DatabaseService> _logger;

    public DatabaseService(ILogger<DatabaseService> logger)
        : this(logger, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Orbit", "orbit.db"))
    {
    }

    public DatabaseService(ILogger<DatabaseService> logger, string databasePath)
    {
        _logger = logger;
        var path = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
    }

    public string GetConnectionString() => _connectionString;

    public async Task InitializeAsync()
    {
        _logger.LogInformation("Initializing Orbit SQLite database...");
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();

        var sql = """
            CREATE TABLE IF NOT EXISTS Profiles (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                IconGlyph TEXT NOT NULL DEFAULT '\uE77B',
                Color TEXT NOT NULL DEFAULT '#6366F1',
                IsActive INTEGER NOT NULL DEFAULT 0,
                IsDefault INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Actions (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                Description TEXT NOT NULL DEFAULT '',
                Type INTEGER NOT NULL,
                Target TEXT NOT NULL DEFAULT '',
                Arguments TEXT NOT NULL DEFAULT '',
                IconGlyph TEXT NOT NULL DEFAULT '\uE7FC',
                Color TEXT NOT NULL DEFAULT '#6366F1',
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                ProfileId TEXT NOT NULL DEFAULT '',
                CategoryName TEXT NOT NULL DEFAULT 'General',
                CreatedAt TEXT NOT NULL,
                ModifiedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS RadialMenus (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                SectorCount INTEGER NOT NULL DEFAULT 8,
                InnerRadius REAL NOT NULL DEFAULT 50,
                OuterRadius REAL NOT NULL DEFAULT 180,
                ProfileId TEXT NOT NULL DEFAULT '',
                IsDefault INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS RadialSectors (
                Id TEXT PRIMARY KEY,
                MenuId TEXT NOT NULL,
                Idx INTEGER NOT NULL,
                Label TEXT NOT NULL DEFAULT '',
                IconGlyph TEXT NOT NULL DEFAULT '\uE7FC',
                Color TEXT NOT NULL DEFAULT '#6366F1',
                ActionId TEXT,
                WorkflowId TEXT,
                SubMenuId TEXT,
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                FOREIGN KEY (MenuId) REFERENCES RadialMenus(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS HotkeyBindings (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL DEFAULT '',
                Modifiers INTEGER NOT NULL DEFAULT 0,
                VirtualKeyCode INTEGER NOT NULL DEFAULT 0,
                ActionId TEXT,
                WorkflowId TEXT,
                SnippetId TEXT,
                Scope TEXT NOT NULL DEFAULT 'Global',
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                ProfileId TEXT NOT NULL DEFAULT '',
                CategoryName TEXT NOT NULL DEFAULT 'General'
            );

            CREATE TABLE IF NOT EXISTS SnippetCategories (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                IconGlyph TEXT NOT NULL DEFAULT '\uE8D7',
                Color TEXT NOT NULL DEFAULT '#6366F1',
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IsBuiltIn INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Snippets (
                Id TEXT PRIMARY KEY,
                Title TEXT NOT NULL,
                Content TEXT NOT NULL,
                CategoryId TEXT NOT NULL DEFAULT '',
                Tags TEXT NOT NULL DEFAULT '',
                IconGlyph TEXT NOT NULL DEFAULT '\uE8C8',
                Color TEXT NOT NULL DEFAULT '#6366F1',
                HotkeyId TEXT,
                IsFavorite INTEGER NOT NULL DEFAULT 0,
                IsPinned INTEGER NOT NULL DEFAULT 0,
                IsProtected INTEGER NOT NULL DEFAULT 0,
                InsertionMode INTEGER NOT NULL DEFAULT 1,
                UsageCount INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL,
                ModifiedAt TEXT NOT NULL,
                FOREIGN KEY (CategoryId) REFERENCES SnippetCategories(Id)
            );

            CREATE TABLE IF NOT EXISTS ClipboardEntries (
                Id TEXT PRIMARY KEY,
                Content TEXT NOT NULL,
                Preview TEXT NOT NULL DEFAULT '',
                CapturedAt TEXT NOT NULL,
                IsPinned INTEGER NOT NULL DEFAULT 0,
                SourceApplication TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS Workflows (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                Description TEXT NOT NULL DEFAULT '',
                IconGlyph TEXT NOT NULL DEFAULT '\uE9D5',
                Color TEXT NOT NULL DEFAULT '#6366F1',
                ProfileId TEXT NOT NULL DEFAULT '',
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                HotkeyId TEXT,
                CreatedAt TEXT NOT NULL,
                ModifiedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS WorkflowSteps (
                Id TEXT PRIMARY KEY,
                WorkflowId TEXT NOT NULL,
                StepOrder INTEGER NOT NULL,
                Name TEXT NOT NULL DEFAULT '',
                ActionType INTEGER NOT NULL,
                Target TEXT NOT NULL DEFAULT '',
                Arguments TEXT NOT NULL DEFAULT '',
                DelayAfterMs INTEGER NOT NULL DEFAULT 500,
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                ContinueOnError INTEGER NOT NULL DEFAULT 0,
                FOREIGN KEY (WorkflowId) REFERENCES Workflows(Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS ApplicationRules (
                Id TEXT PRIMARY KEY,
                ApplicationName TEXT NOT NULL,
                ProcessName TEXT NOT NULL DEFAULT '',
                ExecutablePath TEXT NOT NULL DEFAULT '',
                ProfileId TEXT,
                RadialMenuId TEXT,
                IconGlyph TEXT NOT NULL DEFAULT '\uE7AC',
                IsEnabled INTEGER NOT NULL DEFAULT 1
            );

            CREATE TABLE IF NOT EXISTS Bookmarks (
                Id TEXT PRIMARY KEY,
                Title TEXT NOT NULL,
                Url TEXT NOT NULL,
                CategoryId TEXT NOT NULL DEFAULT '',
                Description TEXT NOT NULL DEFAULT '',
                Tags TEXT NOT NULL DEFAULT '',
                IconGlyph TEXT NOT NULL DEFAULT '\uE71B',
                Color TEXT NOT NULL DEFAULT '#536DFE',
                IsFavorite INTEGER NOT NULL DEFAULT 0,
                ClickCount INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL,
                ModifiedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS BookmarkCategories (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                IconGlyph TEXT NOT NULL DEFAULT '\uE8D7',
                Color TEXT NOT NULL DEFAULT '#536DFE',
                SortOrder INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS FileFavorites (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                Path TEXT NOT NULL,
                IsFolder INTEGER NOT NULL DEFAULT 0,
                Category TEXT NOT NULL DEFAULT 'General',
                IconGlyph TEXT NOT NULL DEFAULT '\uE838',
                Color TEXT NOT NULL DEFAULT '#536DFE',
                IsFavorite INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Presets (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                Description TEXT NOT NULL DEFAULT '',
                Author TEXT NOT NULL DEFAULT 'Orbit',
                Version TEXT NOT NULL DEFAULT '1.0.0',
                Category TEXT NOT NULL DEFAULT 'General',
                IconGlyph TEXT NOT NULL DEFAULT '\uE71D',
                Color TEXT NOT NULL DEFAULT '#536DFE',
                ContentJson TEXT NOT NULL,
                IsBuiltIn INTEGER NOT NULL DEFAULT 0,
                InstalledAt TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS ExecutionLogs (
                Id TEXT PRIMARY KEY,
                ActionName TEXT NOT NULL,
                ActionType TEXT NOT NULL DEFAULT '',
                Success INTEGER NOT NULL DEFAULT 0,
                ErrorMessage TEXT,
                ExecutedAt TEXT NOT NULL,
                DurationMs INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS ApplicationHistory (
                Target TEXT PRIMARY KEY COLLATE NOCASE,
                Name TEXT NOT NULL,
                Type INTEGER NOT NULL,
                Favourite INTEGER NOT NULL DEFAULT 0,
                LastLaunch TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS UserSettings (
                Id TEXT PRIMARY KEY DEFAULT 'default',
                StartWithWindows INTEGER NOT NULL DEFAULT 0,
                MinimizeToTray INTEGER NOT NULL DEFAULT 1,
                StartMinimized INTEGER NOT NULL DEFAULT 0,
                RadialActivationKey TEXT NOT NULL DEFAULT 'Ctrl+Alt+Space',
                QuickTextPickerKey TEXT NOT NULL DEFAULT 'Ctrl+Alt+Q',
                DefaultInsertionMode INTEGER NOT NULL DEFAULT 1,
                ClipboardHistoryEnabled INTEGER NOT NULL DEFAULT 0,
                ClipboardHistoryMaxItems INTEGER NOT NULL DEFAULT 50,
                AnimationsEnabled INTEGER NOT NULL DEFAULT 1,
                ThemeMode TEXT NOT NULL DEFAULT 'Dark',
                AccentColor TEXT NOT NULL DEFAULT '#6366F1',
                DateFormat TEXT NOT NULL DEFAULT 'yyyy-MM-dd',
                TimeFormat TEXT NOT NULL DEFAULT 'HH:mm:ss',
                ShowNotifications INTEGER NOT NULL DEFAULT 1,
                GlobalShortcutsEnabled INTEGER NOT NULL DEFAULT 1,
                ActiveProfileId TEXT NOT NULL DEFAULT '',
                EnableContextAwareness INTEGER NOT NULL DEFAULT 1,
                EnableTextSelectionDetection INTEGER NOT NULL DEFAULT 1,
                EnableUrlDetection INTEGER NOT NULL DEFAULT 1,
                EnableFileContext INTEGER NOT NULL DEFAULT 1,
                EnableClipboardContext INTEGER NOT NULL DEFAULT 0,
                ContextTextLengthLimit INTEGER NOT NULL DEFAULT 10000,
                ContextCaptureTimeoutMs INTEGER NOT NULL DEFAULT 350,
                ExcludedProcesses TEXT NOT NULL DEFAULT 'keepass;keepassxc;1password;bitwarden;lastpass',
                WindowSwitcherActivationKey TEXT NOT NULL DEFAULT 'Alt+Space',
                EnableWindowPreviews INTEGER NOT NULL DEFAULT 1,
                GroupByApplication INTEGER NOT NULL DEFAULT 1,
                SortWindowsByRecent INTEGER NOT NULL DEFAULT 1,
                ExcludedSwitcherProcesses TEXT NOT NULL DEFAULT 'orbit;taskmgr;shellexperiencehost'
            );
            """;

        await using var cmd = new SqliteCommand(sql, connection, transaction);
        await cmd.ExecuteNonQueryAsync();

        (string Table, string Column, string Definition)[] additions =
        [
            ("UserSettings", "EnableContextAwareness", "INTEGER NOT NULL DEFAULT 1"),
            ("UserSettings", "EnableTextSelectionDetection", "INTEGER NOT NULL DEFAULT 1"),
            ("UserSettings", "EnableUrlDetection", "INTEGER NOT NULL DEFAULT 1"),
            ("UserSettings", "EnableFileContext", "INTEGER NOT NULL DEFAULT 1"),
            ("UserSettings", "EnableClipboardContext", "INTEGER NOT NULL DEFAULT 0"),
            ("UserSettings", "ContextTextLengthLimit", "INTEGER NOT NULL DEFAULT 10000"),
            ("UserSettings", "ContextCaptureTimeoutMs", "INTEGER NOT NULL DEFAULT 350"),
            ("UserSettings", "ExcludedProcesses", "TEXT NOT NULL DEFAULT 'keepass;keepassxc;1password;bitwarden;lastpass'"),
            ("UserSettings", "WindowSwitcherActivationKey", "TEXT NOT NULL DEFAULT 'Alt+Space'"),
            ("UserSettings", "EnableWindowPreviews", "INTEGER NOT NULL DEFAULT 1"),
            ("UserSettings", "GroupByApplication", "INTEGER NOT NULL DEFAULT 1"),
            ("UserSettings", "SortWindowsByRecent", "INTEGER NOT NULL DEFAULT 1"),
            ("UserSettings", "ExcludedSwitcherProcesses", "TEXT NOT NULL DEFAULT 'orbit;taskmgr;shellexperiencehost'"),
            ("RadialMenus", "ParentMenuId", "TEXT"),
            ("RadialMenus", "Description", "TEXT NOT NULL DEFAULT ''"),
            ("WorkflowSteps", "ActionId", "TEXT REFERENCES Actions(Id)"),
            ("Actions", "WorkingDirectory", "TEXT NOT NULL DEFAULT ''"),
            ("Actions", "BrowserExecutable", "TEXT NOT NULL DEFAULT ''"),
            ("UserSettings", "GlassPreferences", "TEXT NOT NULL DEFAULT '{}'"),
            ("Actions", "TargetProcess", "TEXT NOT NULL DEFAULT ''"),
            ("Actions", "InputDelayMs", "INTEGER NOT NULL DEFAULT 0"),
            ("ApplicationRules", "WindowTitlePattern", "TEXT NOT NULL DEFAULT ''"),
            ("ApplicationRules", "Priority", "INTEGER NOT NULL DEFAULT 100"),
        ];

        foreach (var group in additions.GroupBy(addition => addition.Table))
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var inspect = new SqliteCommand($"PRAGMA table_info({group.Key})", connection, transaction))
            await using (var reader = await inspect.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                    columns.Add(reader.GetString(1));
            }

            foreach (var (_, column, definition) in group)
            {
                if (columns.Contains(column)) continue;
                await using var add = new SqliteCommand(
                    $"ALTER TABLE {group.Key} ADD COLUMN {column} {definition}", connection, transaction);
                await add.ExecuteNonQueryAsync();
            }
        }

        await transaction.CommitAsync();
        _logger.LogInformation("Database tables verified successfully.");
    }
}
