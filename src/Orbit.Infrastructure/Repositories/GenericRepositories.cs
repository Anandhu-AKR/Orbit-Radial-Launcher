using Microsoft.Data.Sqlite;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Repositories;

public class ActionRepository : IRepository<OrbitAction>
{
    private readonly IDatabaseService _db;
    public ActionRepository(IDatabaseService db) => _db = db;

    public async Task<OrbitAction?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Actions WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? MapAction(r) : null;
    }

    public async Task<IReadOnlyList<OrbitAction>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Actions ORDER BY Name", conn);
        var list = new List<OrbitAction>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(MapAction(r));
        return list;
    }

    public async Task<bool> InsertAsync(OrbitAction a)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        return await InsertAsync(conn, null, a);
    }

    internal static async Task<bool> InsertAsync(SqliteConnection conn, SqliteTransaction? tx, OrbitAction a)
    {
        await using var cmd = new SqliteCommand("""
            INSERT INTO Actions (Id,Name,Description,Type,Target,Arguments,IconGlyph,Color,IsEnabled,ProfileId,CategoryName,CreatedAt,ModifiedAt,
                WorkingDirectory,BrowserExecutable,TargetProcess,InputDelayMs)
            VALUES (@Id,@Name,@Desc,@Type,@Target,@Args,@Icon,@Color,@Enabled,@Profile,@Cat,@Created,@Modified,
                @WorkingDirectory,@BrowserExecutable,@TargetProcess,@InputDelayMs)
            """, conn, tx);
        AddParams(cmd, a);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(OrbitAction a)
    {
        a.ModifiedAt = DateTime.UtcNow;
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            UPDATE Actions SET Name=@Name,Description=@Desc,Type=@Type,Target=@Target,Arguments=@Args,
                IconGlyph=@Icon,Color=@Color,IsEnabled=@Enabled,ProfileId=@Profile,CategoryName=@Cat,ModifiedAt=@Modified,
                WorkingDirectory=@WorkingDirectory,BrowserExecutable=@BrowserExecutable,TargetProcess=@TargetProcess,InputDelayMs=@InputDelayMs
            WHERE Id=@Id
            """, conn);
        AddParams(cmd, a);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var cmd = new SqliteCommand("""
            DELETE FROM Actions WHERE Id = @Id
              AND NOT EXISTS (SELECT 1 FROM RadialSectors WHERE ActionId = @Id)
              AND NOT EXISTS (SELECT 1 FROM HotkeyBindings WHERE ActionId = @Id)
              AND NOT EXISTS (SELECT 1 FROM WorkflowSteps WHERE ActionId = @Id)
            """, conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<IReadOnlyList<string>> GetUsageAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var query = new SqliteCommand("""
            SELECT 'Radial menu · ' || m.Name || ' · sector ' || (s.Idx + 1)
                FROM RadialSectors s JOIN RadialMenus m ON m.Id = s.MenuId WHERE s.ActionId = @Id
            UNION ALL
            SELECT 'Shortcut · ' || Name FROM HotkeyBindings WHERE ActionId = @Id
            UNION ALL
            SELECT 'Workflow · ' || w.Name || ' · step ' || (s.StepOrder + 1)
                FROM WorkflowSteps s JOIN Workflows w ON w.Id = s.WorkflowId WHERE s.ActionId = @Id
            ORDER BY 1
            """, conn);
        query.Parameters.AddWithValue("@Id", id);
        var result = new List<string>();
        await using var reader = await query.ExecuteReaderAsync();
        while (await reader.ReadAsync()) result.Add(reader.GetString(0));
        return result;
    }

    private static void AddParams(SqliteCommand cmd, OrbitAction a)
    {
        cmd.Parameters.AddWithValue("@Id", a.Id);
        cmd.Parameters.AddWithValue("@Name", a.Name);
        cmd.Parameters.AddWithValue("@Desc", a.Description);
        cmd.Parameters.AddWithValue("@Type", (int)a.Type);
        cmd.Parameters.AddWithValue("@Target", a.Target);
        cmd.Parameters.AddWithValue("@Args", a.Arguments);
        cmd.Parameters.AddWithValue("@WorkingDirectory", a.WorkingDirectory);
        cmd.Parameters.AddWithValue("@BrowserExecutable", a.BrowserExecutable);
        cmd.Parameters.AddWithValue("@TargetProcess", a.TargetProcess);
        cmd.Parameters.AddWithValue("@InputDelayMs", a.InputDelayMs);
        cmd.Parameters.AddWithValue("@Icon", a.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", a.Color);
        cmd.Parameters.AddWithValue("@Enabled", a.IsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@Profile", a.ProfileId);
        cmd.Parameters.AddWithValue("@Cat", a.CategoryName);
        cmd.Parameters.AddWithValue("@Created", a.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@Modified", a.ModifiedAt.ToString("O"));
    }

    private static OrbitAction MapAction(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        Description = r.GetString(r.GetOrdinal("Description")),
        Type = (ActionType)r.GetInt32(r.GetOrdinal("Type")),
        Target = r.GetString(r.GetOrdinal("Target")),
        Arguments = r.GetString(r.GetOrdinal("Arguments")),
        WorkingDirectory = r.GetString(r.GetOrdinal("WorkingDirectory")),
        BrowserExecutable = r.GetString(r.GetOrdinal("BrowserExecutable")),
        TargetProcess = r.GetString(r.GetOrdinal("TargetProcess")),
        InputDelayMs = r.GetInt32(r.GetOrdinal("InputDelayMs")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        IsEnabled = r.GetInt32(r.GetOrdinal("IsEnabled")) == 1,
        ProfileId = r.GetString(r.GetOrdinal("ProfileId")),
        CategoryName = r.GetString(r.GetOrdinal("CategoryName")),
        CreatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("CreatedAt"))),
        ModifiedAt = DateTime.Parse(r.GetString(r.GetOrdinal("ModifiedAt")))
    };
}

public class SettingsRepository : ISettingsRepository
{
    private readonly IDatabaseService _db;
    public SettingsRepository(IDatabaseService db) => _db = db;

    public async Task<UserSettings> GetAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM UserSettings WHERE Id = 'default'", conn);
        await using var r = await cmd.ExecuteReaderAsync();
        if (await r.ReadAsync())
        {
            var s = new UserSettings
            {
                Id = r.GetString(r.GetOrdinal("Id")),
                StartWithWindows = r.GetInt32(r.GetOrdinal("StartWithWindows")) == 1,
                MinimizeToTray = r.GetInt32(r.GetOrdinal("MinimizeToTray")) == 1,
                StartMinimized = r.GetInt32(r.GetOrdinal("StartMinimized")) == 1,
                RadialActivationKey = r.GetString(r.GetOrdinal("RadialActivationKey")),
                QuickTextPickerKey = r.GetString(r.GetOrdinal("QuickTextPickerKey")),
                DefaultInsertionMode = (InsertionMode)r.GetInt32(r.GetOrdinal("DefaultInsertionMode")),
                ClipboardHistoryEnabled = r.GetInt32(r.GetOrdinal("ClipboardHistoryEnabled")) == 1,
                ClipboardHistoryMaxItems = r.GetInt32(r.GetOrdinal("ClipboardHistoryMaxItems")),
                AnimationsEnabled = r.GetInt32(r.GetOrdinal("AnimationsEnabled")) == 1,
                ThemeMode = r.GetString(r.GetOrdinal("ThemeMode")),
                AccentColor = r.GetString(r.GetOrdinal("AccentColor")),
                DateFormat = r.GetString(r.GetOrdinal("DateFormat")),
                TimeFormat = r.GetString(r.GetOrdinal("TimeFormat")),
                ShowNotifications = r.GetInt32(r.GetOrdinal("ShowNotifications")) == 1,
                GlobalShortcutsEnabled = r.GetInt32(r.GetOrdinal("GlobalShortcutsEnabled")) == 1,
                ActiveProfileId = r.GetString(r.GetOrdinal("ActiveProfileId")),
                Glass = System.Text.Json.JsonSerializer.Deserialize<GlassPreferences>(
                    r.GetString(r.GetOrdinal("GlassPreferences"))) ?? new()
            };

            // Optional Context Settings columns
            try
            {
                int ord = r.GetOrdinal("EnableContextAwareness");
                s.EnableContextAwareness = r.GetInt32(ord) == 1;
                s.EnableTextSelectionDetection = r.GetInt32(r.GetOrdinal("EnableTextSelectionDetection")) == 1;
                s.EnableUrlDetection = r.GetInt32(r.GetOrdinal("EnableUrlDetection")) == 1;
                s.EnableFileContext = r.GetInt32(r.GetOrdinal("EnableFileContext")) == 1;
                s.EnableClipboardContext = r.GetInt32(r.GetOrdinal("EnableClipboardContext")) == 1;
                s.ContextTextLengthLimit = r.GetInt32(r.GetOrdinal("ContextTextLengthLimit"));
                s.ContextCaptureTimeoutMs = r.GetInt32(r.GetOrdinal("ContextCaptureTimeoutMs"));
                s.ExcludedProcesses = r.GetString(r.GetOrdinal("ExcludedProcesses"));

                s.WindowSwitcherActivationKey = r.GetString(r.GetOrdinal("WindowSwitcherActivationKey"));
                s.EnableWindowPreviews = r.GetInt32(r.GetOrdinal("EnableWindowPreviews")) == 1;
                s.GroupByApplication = r.GetInt32(r.GetOrdinal("GroupByApplication")) == 1;
                s.SortWindowsByRecent = r.GetInt32(r.GetOrdinal("SortWindowsByRecent")) == 1;
                s.ExcludedSwitcherProcesses = r.GetString(r.GetOrdinal("ExcludedSwitcherProcesses"));
            }
            catch { }

            return s;
        }
        var settings = new UserSettings();
        await SaveAsync(settings);
        return settings;
    }

    public async Task SaveAsync(UserSettings s)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            INSERT OR REPLACE INTO UserSettings (Id,StartWithWindows,MinimizeToTray,StartMinimized,
                RadialActivationKey,QuickTextPickerKey,DefaultInsertionMode,ClipboardHistoryEnabled,
                ClipboardHistoryMaxItems,AnimationsEnabled,ThemeMode,AccentColor,DateFormat,TimeFormat,
                ShowNotifications,GlobalShortcutsEnabled,ActiveProfileId,
                EnableContextAwareness,EnableTextSelectionDetection,EnableUrlDetection,EnableFileContext,
                EnableClipboardContext,ContextTextLengthLimit,ContextCaptureTimeoutMs,ExcludedProcesses,
                WindowSwitcherActivationKey,EnableWindowPreviews,GroupByApplication,SortWindowsByRecent,ExcludedSwitcherProcesses,GlassPreferences)
            VALUES ('default',@a,@b,@c,@d,@e,@f,@g,@h,@i,@j,@k,@l,@m,@n,@o,@p,@q,@r,@s,@t,@u,@v,@w,@x,@y,@z,@aa,@ab,@ac,@glass)
            """, conn);
        cmd.Parameters.AddWithValue("@a", s.StartWithWindows ? 1 : 0);
        cmd.Parameters.AddWithValue("@b", s.MinimizeToTray ? 1 : 0);
        cmd.Parameters.AddWithValue("@c", s.StartMinimized ? 1 : 0);
        cmd.Parameters.AddWithValue("@d", s.RadialActivationKey);
        cmd.Parameters.AddWithValue("@e", s.QuickTextPickerKey);
        cmd.Parameters.AddWithValue("@f", (int)s.DefaultInsertionMode);
        cmd.Parameters.AddWithValue("@g", s.ClipboardHistoryEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@h", s.ClipboardHistoryMaxItems);
        cmd.Parameters.AddWithValue("@i", s.AnimationsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@j", s.ThemeMode);
        cmd.Parameters.AddWithValue("@k", s.AccentColor);
        cmd.Parameters.AddWithValue("@l", s.DateFormat);
        cmd.Parameters.AddWithValue("@m", s.TimeFormat);
        cmd.Parameters.AddWithValue("@n", s.ShowNotifications ? 1 : 0);
        cmd.Parameters.AddWithValue("@o", s.GlobalShortcutsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@p", s.ActiveProfileId);
        cmd.Parameters.AddWithValue("@q", s.EnableContextAwareness ? 1 : 0);
        cmd.Parameters.AddWithValue("@r", s.EnableTextSelectionDetection ? 1 : 0);
        cmd.Parameters.AddWithValue("@s", s.EnableUrlDetection ? 1 : 0);
        cmd.Parameters.AddWithValue("@t", s.EnableFileContext ? 1 : 0);
        cmd.Parameters.AddWithValue("@u", s.EnableClipboardContext ? 1 : 0);
        cmd.Parameters.AddWithValue("@v", s.ContextTextLengthLimit);
        cmd.Parameters.AddWithValue("@w", s.ContextCaptureTimeoutMs);
        cmd.Parameters.AddWithValue("@x", s.ExcludedProcesses);
        cmd.Parameters.AddWithValue("@y", s.WindowSwitcherActivationKey);
        cmd.Parameters.AddWithValue("@z", s.EnableWindowPreviews ? 1 : 0);
        cmd.Parameters.AddWithValue("@aa", s.GroupByApplication ? 1 : 0);
        cmd.Parameters.AddWithValue("@ab", s.SortWindowsByRecent ? 1 : 0);
        cmd.Parameters.AddWithValue("@ac", s.ExcludedSwitcherProcesses);
        cmd.Parameters.AddWithValue("@glass", System.Text.Json.JsonSerializer.Serialize(s.Glass));
        await cmd.ExecuteNonQueryAsync();
    }
}

public class WorkflowRepository : IRepository<Workflow>
{
    private readonly IDatabaseService _db;
    public WorkflowRepository(IDatabaseService db) => _db = db;

    public async Task<Workflow?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Workflows WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        var w = MapWorkflow(r);
        await r.CloseAsync();
        w.Steps = await GetStepsAsync(conn, id);
        return w;
    }

    public async Task<IReadOnlyList<Workflow>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Workflows ORDER BY Name", conn);
        var list = new List<Workflow>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(MapWorkflow(r));
        await r.CloseAsync();
        foreach (var w in list) w.Steps = await GetStepsAsync(conn, w.Id);
        return list;
    }

    public async Task<bool> InsertAsync(Workflow w)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();
        var cmd = new SqliteCommand("""
            INSERT INTO Workflows (Id,Name,Description,IconGlyph,Color,ProfileId,IsEnabled,HotkeyId,CreatedAt,ModifiedAt)
            VALUES (@Id,@Name,@Desc,@Icon,@Color,@Profile,@Enabled,@Hotkey,@Created,@Modified)
            """, conn, (SqliteTransaction)tx);
        cmd.Parameters.AddWithValue("@Id", w.Id);
        cmd.Parameters.AddWithValue("@Name", w.Name);
        cmd.Parameters.AddWithValue("@Desc", w.Description);
        cmd.Parameters.AddWithValue("@Icon", w.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", w.Color);
        cmd.Parameters.AddWithValue("@Profile", w.ProfileId);
        cmd.Parameters.AddWithValue("@Enabled", w.IsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@Hotkey", (object?)w.HotkeyId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Created", w.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@Modified", w.ModifiedAt.ToString("O"));
        await cmd.ExecuteNonQueryAsync();
        foreach (var step in w.Steps) await InsertStepAsync(conn, (SqliteTransaction)tx, step);
        await tx.CommitAsync();
        return true;
    }

    public async Task<bool> UpdateAsync(Workflow w)
    {
        w.ModifiedAt = DateTime.UtcNow;
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync();
        var cmd = new SqliteCommand("""
            UPDATE Workflows SET Name=@Name,Description=@Desc,IconGlyph=@Icon,Color=@Color,
                ProfileId=@Profile,IsEnabled=@Enabled,HotkeyId=@Hotkey,ModifiedAt=@Modified WHERE Id=@Id
            """, conn, (SqliteTransaction)tx);
        cmd.Parameters.AddWithValue("@Id", w.Id);
        cmd.Parameters.AddWithValue("@Name", w.Name);
        cmd.Parameters.AddWithValue("@Desc", w.Description);
        cmd.Parameters.AddWithValue("@Icon", w.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", w.Color);
        cmd.Parameters.AddWithValue("@Profile", w.ProfileId);
        cmd.Parameters.AddWithValue("@Enabled", w.IsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@Hotkey", (object?)w.HotkeyId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Modified", w.ModifiedAt.ToString("O"));
        if (await cmd.ExecuteNonQueryAsync() == 0) return false;
        await using var del = new SqliteCommand("DELETE FROM WorkflowSteps WHERE WorkflowId = @Id", conn, (SqliteTransaction)tx);
        del.Parameters.AddWithValue("@Id", w.Id);
        await del.ExecuteNonQueryAsync();
        foreach (var step in w.Steps) await InsertStepAsync(conn, (SqliteTransaction)tx, step);
        await tx.CommitAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var transaction = conn.BeginTransaction();
        await using var removeWorkflow = new SqliteCommand("""
            DELETE FROM Workflows WHERE Id = @Id
              AND NOT EXISTS (SELECT 1 FROM RadialSectors WHERE WorkflowId = @Id)
              AND NOT EXISTS (SELECT 1 FROM HotkeyBindings WHERE WorkflowId = @Id)
            """, conn, transaction);
        removeWorkflow.Parameters.AddWithValue("@Id", id);
        if (await removeWorkflow.ExecuteNonQueryAsync() == 0) return false;
        await using var removeSteps = new SqliteCommand("DELETE FROM WorkflowSteps WHERE WorkflowId = @Id", conn, transaction);
        removeSteps.Parameters.AddWithValue("@Id", id);
        await removeSteps.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        return true;
    }

    private static async Task InsertStepAsync(SqliteConnection conn, SqliteTransaction tx, WorkflowStep s)
    {
        var cmd = new SqliteCommand("""
            INSERT INTO WorkflowSteps (Id,WorkflowId,StepOrder,Name,ActionType,Target,Arguments,DelayAfterMs,IsEnabled,ContinueOnError,ActionId)
            SELECT @Id,@WId,@Order,@Name,@Type,@Target,@Args,@Delay,@Enabled,@Continue,@ActionId
            WHERE @ActionId IS NULL OR EXISTS (SELECT 1 FROM Actions WHERE Id = @ActionId)
            """, conn, tx);
        cmd.Parameters.AddWithValue("@Id", s.Id);
        cmd.Parameters.AddWithValue("@WId", s.WorkflowId);
        cmd.Parameters.AddWithValue("@Order", s.StepOrder);
        cmd.Parameters.AddWithValue("@Name", s.Name);
        cmd.Parameters.AddWithValue("@Type", (int)s.ActionType);
        cmd.Parameters.AddWithValue("@Target", s.Target);
        cmd.Parameters.AddWithValue("@Args", s.Arguments);
        cmd.Parameters.AddWithValue("@Delay", s.DelayAfterMs);
        cmd.Parameters.AddWithValue("@Enabled", s.IsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@Continue", s.ContinueOnError ? 1 : 0);
        cmd.Parameters.AddWithValue("@ActionId", (object?)s.ActionId ?? DBNull.Value);
        if (await cmd.ExecuteNonQueryAsync() != 1)
            throw new WorkflowActionException($"Step {s.StepOrder + 1} refers to a missing action.");
    }

    private static async Task<List<WorkflowStep>> GetStepsAsync(SqliteConnection conn, string workflowId)
    {
        var cmd = new SqliteCommand("SELECT * FROM WorkflowSteps WHERE WorkflowId = @Id ORDER BY StepOrder", conn);
        cmd.Parameters.AddWithValue("@Id", workflowId);
        var list = new List<WorkflowStep>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(new WorkflowStep
        {
            Id = r.GetString(r.GetOrdinal("Id")),
            WorkflowId = r.GetString(r.GetOrdinal("WorkflowId")),
            StepOrder = r.GetInt32(r.GetOrdinal("StepOrder")),
            Name = r.GetString(r.GetOrdinal("Name")),
            ActionType = (ActionType)r.GetInt32(r.GetOrdinal("ActionType")),
            ActionId = r.IsDBNull(r.GetOrdinal("ActionId")) ? null : r.GetString(r.GetOrdinal("ActionId")),
            Target = r.GetString(r.GetOrdinal("Target")),
            Arguments = r.GetString(r.GetOrdinal("Arguments")),
            DelayAfterMs = r.GetInt32(r.GetOrdinal("DelayAfterMs")),
            IsEnabled = r.GetInt32(r.GetOrdinal("IsEnabled")) == 1,
            ContinueOnError = r.GetInt32(r.GetOrdinal("ContinueOnError")) == 1
        });
        return list;
    }

    private static Workflow MapWorkflow(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        Description = r.GetString(r.GetOrdinal("Description")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        ProfileId = r.GetString(r.GetOrdinal("ProfileId")),
        IsEnabled = r.GetInt32(r.GetOrdinal("IsEnabled")) == 1,
        HotkeyId = r.IsDBNull(r.GetOrdinal("HotkeyId")) ? null : r.GetString(r.GetOrdinal("HotkeyId")),
        CreatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("CreatedAt"))),
        ModifiedAt = DateTime.Parse(r.GetString(r.GetOrdinal("ModifiedAt")))
    };
}

public sealed class WorkflowActionException(string message) : InvalidOperationException(message);

public class ExecutionLogRepository : IRepository<ExecutionLog>
{
    private readonly IDatabaseService _db;
    public ExecutionLogRepository(IDatabaseService db) => _db = db;

    public async Task<ExecutionLog?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM ExecutionLogs WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<ExecutionLog>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM ExecutionLogs ORDER BY ExecutedAt DESC LIMIT 200", conn);
        var list = new List<ExecutionLog>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<bool> InsertAsync(ExecutionLog e)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            INSERT INTO ExecutionLogs (Id,ActionName,ActionType,Success,ErrorMessage,ExecutedAt,DurationMs)
            VALUES (@Id,@Name,@Type,@Success,@Error,@At,@Dur)
            """, conn);
        cmd.Parameters.AddWithValue("@Id", e.Id);
        cmd.Parameters.AddWithValue("@Name", e.ActionName);
        cmd.Parameters.AddWithValue("@Type", e.ActionType);
        cmd.Parameters.AddWithValue("@Success", e.Success ? 1 : 0);
        cmd.Parameters.AddWithValue("@Error", (object?)e.ErrorMessage ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@At", e.ExecutedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@Dur", e.DurationMs);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public Task<bool> UpdateAsync(ExecutionLog e) => Task.FromResult(false);
    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("DELETE FROM ExecutionLogs WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static ExecutionLog Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        ActionName = r.GetString(r.GetOrdinal("ActionName")),
        ActionType = r.GetString(r.GetOrdinal("ActionType")),
        Success = r.GetInt32(r.GetOrdinal("Success")) == 1,
        ErrorMessage = r.IsDBNull(r.GetOrdinal("ErrorMessage")) ? null : r.GetString(r.GetOrdinal("ErrorMessage")),
        ExecutedAt = DateTime.Parse(r.GetString(r.GetOrdinal("ExecutedAt"))),
        DurationMs = r.GetInt64(r.GetOrdinal("DurationMs"))
    };
}

public class ProfileRepository : IRepository<Profile>
{
    private readonly IDatabaseService _db;
    public ProfileRepository(IDatabaseService db) => _db = db;

    public async Task<Profile?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Profiles WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<Profile>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Profiles ORDER BY Name", conn);
        var list = new List<Profile>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<bool> InsertAsync(Profile p)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand(
            "INSERT INTO Profiles (Id,Name,IconGlyph,Color,IsActive,IsDefault,CreatedAt) VALUES (@Id,@Name,@Icon,@Color,@Active,@Default,@Created)", conn);
        cmd.Parameters.AddWithValue("@Id", p.Id);
        cmd.Parameters.AddWithValue("@Name", p.Name);
        cmd.Parameters.AddWithValue("@Icon", p.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", p.Color);
        cmd.Parameters.AddWithValue("@Active", p.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("@Default", p.IsDefault ? 1 : 0);
        cmd.Parameters.AddWithValue("@Created", p.CreatedAt.ToString("O"));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(Profile p)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand(
            "UPDATE Profiles SET Name=@Name,IconGlyph=@Icon,Color=@Color,IsActive=@Active,IsDefault=@Default WHERE Id=@Id", conn);
        cmd.Parameters.AddWithValue("@Id", p.Id);
        cmd.Parameters.AddWithValue("@Name", p.Name);
        cmd.Parameters.AddWithValue("@Icon", p.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", p.Color);
        cmd.Parameters.AddWithValue("@Active", p.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("@Default", p.IsDefault ? 1 : 0);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("DELETE FROM Profiles WHERE Id = @Id AND IsDefault = 0", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static Profile Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        IsActive = r.GetInt32(r.GetOrdinal("IsActive")) == 1,
        IsDefault = r.GetInt32(r.GetOrdinal("IsDefault")) == 1,
        CreatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("CreatedAt")))
    };
}

public class ApplicationRuleRepository : IRepository<ApplicationRule>
{
    private readonly IDatabaseService _db;
    public ApplicationRuleRepository(IDatabaseService db) => _db = db;

    public async Task<ApplicationRule?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM ApplicationRules WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<ApplicationRule>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM ApplicationRules ORDER BY Priority DESC, ApplicationName", conn);
        var list = new List<ApplicationRule>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<bool> InsertAsync(ApplicationRule a)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            INSERT INTO ApplicationRules (Id,ApplicationName,ProcessName,ExecutablePath,ProfileId,RadialMenuId,IconGlyph,IsEnabled,WindowTitlePattern,Priority)
            VALUES (@Id,@Name,@Proc,@Path,@Prof,@Menu,@Icon,@Enabled,@Pattern,@Pri)
            """, conn);
        AddParams(cmd, a);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(ApplicationRule a)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            UPDATE ApplicationRules SET ApplicationName=@Name,ProcessName=@Proc,ExecutablePath=@Path,
                ProfileId=@Prof,RadialMenuId=@Menu,IconGlyph=@Icon,IsEnabled=@Enabled,WindowTitlePattern=@Pattern,Priority=@Pri
            WHERE Id=@Id
            """, conn);
        AddParams(cmd, a);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("DELETE FROM ApplicationRules WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static void AddParams(SqliteCommand cmd, ApplicationRule a)
    {
        cmd.Parameters.AddWithValue("@Id", a.Id);
        cmd.Parameters.AddWithValue("@Name", a.ApplicationName);
        cmd.Parameters.AddWithValue("@Proc", a.ProcessName);
        cmd.Parameters.AddWithValue("@Path", a.ExecutablePath);
        cmd.Parameters.AddWithValue("@Prof", (object?)a.ProfileId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Menu", (object?)a.RadialMenuId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Icon", a.IconGlyph);
        cmd.Parameters.AddWithValue("@Enabled", a.IsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@Pattern", a.WindowTitlePattern);
        cmd.Parameters.AddWithValue("@Pri", a.Priority);
    }

    private static ApplicationRule Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        ApplicationName = r.GetString(r.GetOrdinal("ApplicationName")),
        ProcessName = r.GetString(r.GetOrdinal("ProcessName")),
        ExecutablePath = r.GetString(r.GetOrdinal("ExecutablePath")),
        ProfileId = r.IsDBNull(r.GetOrdinal("ProfileId")) ? null : r.GetString(r.GetOrdinal("ProfileId")),
        RadialMenuId = r.IsDBNull(r.GetOrdinal("RadialMenuId")) ? null : r.GetString(r.GetOrdinal("RadialMenuId")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        IsEnabled = r.GetInt32(r.GetOrdinal("IsEnabled")) == 1,
        WindowTitlePattern = SafeGetString(r, "WindowTitlePattern", ""),
        Priority = SafeGetInt(r, "Priority", 100)
    };

    private static string SafeGetString(SqliteDataReader r, string col, string fallback)
    {
        try { int ord = r.GetOrdinal(col); return r.IsDBNull(ord) ? fallback : r.GetString(ord); } catch { return fallback; }
    }
    private static int SafeGetInt(SqliteDataReader r, string col, int fallback)
    {
        try { int ord = r.GetOrdinal(col); return r.IsDBNull(ord) ? fallback : r.GetInt32(ord); } catch { return fallback; }
    }
}

public class BookmarkRepository : IRepository<Bookmark>
{
    private readonly IDatabaseService _db;
    public BookmarkRepository(IDatabaseService db) => _db = db;

    public async Task<Bookmark?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Bookmarks WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<Bookmark>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Bookmarks ORDER BY IsFavorite DESC, Title", conn);
        var list = new List<Bookmark>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<bool> InsertAsync(Bookmark b)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            INSERT INTO Bookmarks (Id,Title,Url,CategoryId,Description,Tags,IconGlyph,Color,IsFavorite,ClickCount,CreatedAt,ModifiedAt)
            VALUES (@Id,@Title,@Url,@Cat,@Desc,@Tags,@Icon,@Color,@Fav,@Clicks,@Created,@Modified)
            """, conn);
        AddParams(cmd, b);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(Bookmark b)
    {
        b.ModifiedAt = DateTime.UtcNow;
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            UPDATE Bookmarks SET Title=@Title,Url=@Url,CategoryId=@Cat,Description=@Desc,Tags=@Tags,
                IconGlyph=@Icon,Color=@Color,IsFavorite=@Fav,ClickCount=@Clicks,ModifiedAt=@Modified
            WHERE Id=@Id
            """, conn);
        AddParams(cmd, b);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("DELETE FROM Bookmarks WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static void AddParams(SqliteCommand cmd, Bookmark b)
    {
        cmd.Parameters.AddWithValue("@Id", b.Id);
        cmd.Parameters.AddWithValue("@Title", b.Title);
        cmd.Parameters.AddWithValue("@Url", b.Url);
        cmd.Parameters.AddWithValue("@Cat", b.CategoryId);
        cmd.Parameters.AddWithValue("@Desc", b.Description);
        cmd.Parameters.AddWithValue("@Tags", b.Tags);
        cmd.Parameters.AddWithValue("@Icon", b.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", b.Color);
        cmd.Parameters.AddWithValue("@Fav", b.IsFavorite ? 1 : 0);
        cmd.Parameters.AddWithValue("@Clicks", b.ClickCount);
        cmd.Parameters.AddWithValue("@Created", b.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@Modified", b.ModifiedAt.ToString("O"));
    }

    private static Bookmark Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Title = r.GetString(r.GetOrdinal("Title")),
        Url = r.GetString(r.GetOrdinal("Url")),
        CategoryId = r.GetString(r.GetOrdinal("CategoryId")),
        Description = r.GetString(r.GetOrdinal("Description")),
        Tags = r.GetString(r.GetOrdinal("Tags")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        IsFavorite = r.GetInt32(r.GetOrdinal("IsFavorite")) == 1,
        ClickCount = r.GetInt32(r.GetOrdinal("ClickCount")),
        CreatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("CreatedAt"))),
        ModifiedAt = DateTime.Parse(r.GetString(r.GetOrdinal("ModifiedAt")))
    };
}

public class BookmarkCategoryRepository : IRepository<BookmarkCategory>
{
    private readonly IDatabaseService _db;
    public BookmarkCategoryRepository(IDatabaseService db) => _db = db;

    public async Task<BookmarkCategory?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM BookmarkCategories WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<BookmarkCategory>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM BookmarkCategories ORDER BY SortOrder, Name", conn);
        var list = new List<BookmarkCategory>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<bool> InsertAsync(BookmarkCategory c)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand(
            "INSERT INTO BookmarkCategories (Id,Name,IconGlyph,Color,SortOrder) VALUES (@Id,@Name,@Icon,@Color,@Sort)", conn);
        cmd.Parameters.AddWithValue("@Id", c.Id);
        cmd.Parameters.AddWithValue("@Name", c.Name);
        cmd.Parameters.AddWithValue("@Icon", c.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", c.Color);
        cmd.Parameters.AddWithValue("@Sort", c.SortOrder);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(BookmarkCategory c)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand(
            "UPDATE BookmarkCategories SET Name=@Name,IconGlyph=@Icon,Color=@Color,SortOrder=@Sort WHERE Id=@Id", conn);
        cmd.Parameters.AddWithValue("@Id", c.Id);
        cmd.Parameters.AddWithValue("@Name", c.Name);
        cmd.Parameters.AddWithValue("@Icon", c.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", c.Color);
        cmd.Parameters.AddWithValue("@Sort", c.SortOrder);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("DELETE FROM BookmarkCategories WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static BookmarkCategory Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        SortOrder = r.GetInt32(r.GetOrdinal("SortOrder"))
    };
}

public class FileFavoriteRepository : IRepository<FileFavorite>
{
    private readonly IDatabaseService _db;
    public FileFavoriteRepository(IDatabaseService db) => _db = db;

    public async Task<FileFavorite?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM FileFavorites WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<FileFavorite>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM FileFavorites ORDER BY IsFavorite DESC, Name", conn);
        var list = new List<FileFavorite>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<bool> InsertAsync(FileFavorite f)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            INSERT INTO FileFavorites (Id,Name,Path,IsFolder,Category,IconGlyph,Color,IsFavorite,CreatedAt)
            VALUES (@Id,@Name,@Path,@Folder,@Cat,@Icon,@Color,@Fav,@Created)
            """, conn);
        cmd.Parameters.AddWithValue("@Id", f.Id);
        cmd.Parameters.AddWithValue("@Name", f.Name);
        cmd.Parameters.AddWithValue("@Path", f.Path);
        cmd.Parameters.AddWithValue("@Folder", f.IsFolder ? 1 : 0);
        cmd.Parameters.AddWithValue("@Cat", f.Category);
        cmd.Parameters.AddWithValue("@Icon", f.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", f.Color);
        cmd.Parameters.AddWithValue("@Fav", f.IsFavorite ? 1 : 0);
        cmd.Parameters.AddWithValue("@Created", f.CreatedAt.ToString("O"));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(FileFavorite f)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            UPDATE FileFavorites SET Name=@Name,Path=@Path,IsFolder=@Folder,Category=@Cat,
                IconGlyph=@Icon,Color=@Color,IsFavorite=@Fav WHERE Id=@Id
            """, conn);
        cmd.Parameters.AddWithValue("@Id", f.Id);
        cmd.Parameters.AddWithValue("@Name", f.Name);
        cmd.Parameters.AddWithValue("@Path", f.Path);
        cmd.Parameters.AddWithValue("@Folder", f.IsFolder ? 1 : 0);
        cmd.Parameters.AddWithValue("@Cat", f.Category);
        cmd.Parameters.AddWithValue("@Icon", f.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", f.Color);
        cmd.Parameters.AddWithValue("@Fav", f.IsFavorite ? 1 : 0);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("DELETE FROM FileFavorites WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static FileFavorite Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        Path = r.GetString(r.GetOrdinal("Path")),
        IsFolder = r.GetInt32(r.GetOrdinal("IsFolder")) == 1,
        Category = r.GetString(r.GetOrdinal("Category")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        IsFavorite = r.GetInt32(r.GetOrdinal("IsFavorite")) == 1,
        CreatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("CreatedAt")))
    };
}

public class PresetRepository : IRepository<Preset>
{
    private readonly IDatabaseService _db;
    public PresetRepository(IDatabaseService db) => _db = db;

    public async Task<Preset?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Presets WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<Preset>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Presets ORDER BY IsBuiltIn DESC, Name", conn);
        var list = new List<Preset>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<bool> InsertAsync(Preset p)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            INSERT INTO Presets (Id,Name,Description,Author,Version,Category,IconGlyph,Color,ContentJson,IsBuiltIn,InstalledAt)
            VALUES (@Id,@Name,@Desc,@Author,@Ver,@Cat,@Icon,@Color,@Json,@BuiltIn,@Installed)
            """, conn);
        AddParams(cmd, p);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(Preset p)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            UPDATE Presets SET Name=@Name,Description=@Desc,Author=@Author,Version=@Ver,
                Category=@Cat,IconGlyph=@Icon,Color=@Color,ContentJson=@Json,IsBuiltIn=@BuiltIn
            WHERE Id=@Id
            """, conn);
        AddParams(cmd, p);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("DELETE FROM Presets WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static void AddParams(SqliteCommand cmd, Preset p)
    {
        cmd.Parameters.AddWithValue("@Id", p.Id);
        cmd.Parameters.AddWithValue("@Name", p.Name);
        cmd.Parameters.AddWithValue("@Desc", p.Description);
        cmd.Parameters.AddWithValue("@Author", p.Author);
        cmd.Parameters.AddWithValue("@Ver", p.Version);
        cmd.Parameters.AddWithValue("@Cat", p.Category);
        cmd.Parameters.AddWithValue("@Icon", p.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", p.Color);
        cmd.Parameters.AddWithValue("@Json", p.ContentJson);
        cmd.Parameters.AddWithValue("@BuiltIn", p.IsBuiltIn ? 1 : 0);
        cmd.Parameters.AddWithValue("@Installed", p.InstalledAt.ToString("O"));
    }

    private static Preset Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        Description = r.GetString(r.GetOrdinal("Description")),
        Author = r.GetString(r.GetOrdinal("Author")),
        Version = r.GetString(r.GetOrdinal("Version")),
        Category = r.GetString(r.GetOrdinal("Category")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        ContentJson = r.GetString(r.GetOrdinal("ContentJson")),
        IsBuiltIn = r.GetInt32(r.GetOrdinal("IsBuiltIn")) == 1,
        InstalledAt = DateTime.Parse(r.GetString(r.GetOrdinal("InstalledAt")))
    };
}
