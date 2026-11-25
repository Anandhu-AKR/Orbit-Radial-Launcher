using Microsoft.Data.Sqlite;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Repositories;

public sealed class MenuAssignmentException(string message) : InvalidOperationException(message);

public class RadialMenuRepository : IRepository<RadialMenu>
{
    private readonly IDatabaseService _db;
    public RadialMenuRepository(IDatabaseService db) => _db = db;

    public async Task<RadialMenu?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM RadialMenus WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        var menu = MapMenu(r);
        await r.CloseAsync();
        menu.Sectors = await GetSectorsAsync(conn, id);
        return menu;
    }

    public async Task<IReadOnlyList<RadialMenu>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM RadialMenus ORDER BY Name", conn);
        var list = new List<RadialMenu>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(MapMenu(r));
        await r.CloseAsync();
        foreach (var m in list) m.Sectors = await GetSectorsAsync(conn, m.Id);
        return list;
    }

    public async Task<bool> InsertAsync(RadialMenu m)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var tx = conn.BeginTransaction();
        await InsertAsync(conn, tx, m);
        await tx.CommitAsync();
        return true;
    }

    internal static async Task InsertAsync(SqliteConnection conn, SqliteTransaction tx, RadialMenu m)
    {
        await using var cmd = new SqliteCommand("""
            INSERT INTO RadialMenus (Id,Name,SectorCount,InnerRadius,OuterRadius,ProfileId,IsDefault,ParentMenuId,Description)
            VALUES (@Id,@Name,@Count,@Inner,@Outer,@Profile,@Default,@ParentId,@Desc)
            """, conn, tx);
        cmd.Parameters.AddWithValue("@Id", m.Id);
        cmd.Parameters.AddWithValue("@Name", m.Name);
        cmd.Parameters.AddWithValue("@Count", m.SectorCount);
        cmd.Parameters.AddWithValue("@Inner", m.InnerRadius);
        cmd.Parameters.AddWithValue("@Outer", m.OuterRadius);
        cmd.Parameters.AddWithValue("@Profile", m.ProfileId);
        cmd.Parameters.AddWithValue("@Default", m.IsDefault ? 1 : 0);
        cmd.Parameters.AddWithValue("@ParentId", (object?)m.ParentMenuId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Desc", m.Description);
        await cmd.ExecuteNonQueryAsync();
        await ValidateAssignmentsAsync(conn, tx, m);
        if (m.IsDefault) await ClearOtherDefaultsAsync(conn, tx, m);
        foreach (var s in m.Sectors) await InsertSectorAsync(conn, tx, s);
    }

    public async Task<bool> UpdateAsync(RadialMenu m)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var tx = conn.BeginTransaction();
        await using var cmd = new SqliteCommand("""
            UPDATE RadialMenus SET Name=@Name,SectorCount=@Count,InnerRadius=@Inner,OuterRadius=@Outer,
                ProfileId=@Profile,IsDefault=@Default,ParentMenuId=@ParentId,Description=@Desc WHERE Id=@Id
            """, conn, tx);
        cmd.Parameters.AddWithValue("@Id", m.Id);
        cmd.Parameters.AddWithValue("@Name", m.Name);
        cmd.Parameters.AddWithValue("@Count", m.SectorCount);
        cmd.Parameters.AddWithValue("@Inner", m.InnerRadius);
        cmd.Parameters.AddWithValue("@Outer", m.OuterRadius);
        cmd.Parameters.AddWithValue("@Profile", m.ProfileId);
        cmd.Parameters.AddWithValue("@Default", m.IsDefault ? 1 : 0);
        cmd.Parameters.AddWithValue("@ParentId", (object?)m.ParentMenuId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Desc", m.Description);
        if (await cmd.ExecuteNonQueryAsync() == 0) return false;
        await ValidateAssignmentsAsync(conn, tx, m);
        if (m.IsDefault) await ClearOtherDefaultsAsync(conn, tx, m);
        await using var del = new SqliteCommand("DELETE FROM RadialSectors WHERE MenuId = @Id", conn, tx);
        del.Parameters.AddWithValue("@Id", m.Id);
        await del.ExecuteNonQueryAsync();
        foreach (var s in m.Sectors) await InsertSectorAsync(conn, tx, s);
        await tx.CommitAsync();
        return true;
    }

    private static async Task ValidateAssignmentsAsync(SqliteConnection connection, SqliteTransaction transaction,
        RadialMenu menu)
    {
        foreach (var sector in menu.Sectors)
        {
            if (new[] { sector.ActionId, sector.WorkflowId, sector.SubMenuId }.Count(id => !string.IsNullOrEmpty(id)) > 1)
                throw new MenuAssignmentException($"Sector {sector.Index + 1} has more than one assignment. Replace or clear it.");
            await using var query = new SqliteCommand("""
                WITH RECURSIVE descendants(Id) AS (
                    SELECT @Submenu WHERE @Submenu IS NOT NULL
                    UNION
                    SELECT s.SubMenuId FROM RadialSectors s JOIN descendants d ON s.MenuId = d.Id
                    WHERE s.SubMenuId IS NOT NULL AND s.MenuId <> @Menu)
                SELECT CASE
                    WHEN @Action IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Actions WHERE Id = @Action) THEN 'The assigned action is missing.'
                    WHEN @Workflow IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Workflows WHERE Id = @Workflow) THEN 'The assigned workflow is missing.'
                    WHEN @Submenu IS NOT NULL AND NOT EXISTS (SELECT 1 FROM RadialMenus WHERE Id = @Submenu) THEN 'The assigned submenu is missing.'
                    WHEN EXISTS (SELECT 1 FROM descendants WHERE Id = @Menu) THEN 'This submenu would create a navigation cycle.'
                END
                """, connection, transaction);
            query.Parameters.AddWithValue("@Menu", menu.Id);
            query.Parameters.AddWithValue("@Action", ReferenceValue(sector.ActionId));
            query.Parameters.AddWithValue("@Workflow", ReferenceValue(sector.WorkflowId));
            query.Parameters.AddWithValue("@Submenu", ReferenceValue(sector.SubMenuId));
            if (await query.ExecuteScalarAsync() is string error)
                throw new MenuAssignmentException($"Sector {sector.Index + 1} · {error}");
        }
    }

    private static object ReferenceValue(string? id) => string.IsNullOrEmpty(id) ? DBNull.Value : id;

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        await using var tx = conn.BeginTransaction();
        await using var cleanup = new SqliteCommand("""
            DELETE FROM RadialSectors WHERE MenuId = @Id;
            UPDATE RadialSectors SET SubMenuId = NULL WHERE SubMenuId = @Id;
            UPDATE RadialMenus SET ParentMenuId = NULL WHERE ParentMenuId = @Id;
            UPDATE ApplicationRules SET RadialMenuId = NULL WHERE RadialMenuId = @Id;
            """, conn, tx);
        cleanup.Parameters.AddWithValue("@Id", id);
        await cleanup.ExecuteNonQueryAsync();

        await using var delete = new SqliteCommand("DELETE FROM RadialMenus WHERE Id = @Id", conn, tx);
        delete.Parameters.AddWithValue("@Id", id);
        if (await delete.ExecuteNonQueryAsync() == 0) return false;
        await tx.CommitAsync();
        return true;
    }

    private static async Task ClearOtherDefaultsAsync(SqliteConnection conn, SqliteTransaction tx, RadialMenu menu)
    {
        await using var command = new SqliteCommand("""
            UPDATE RadialMenus SET IsDefault = 0 WHERE Id <> @Id AND ProfileId = @Profile AND IsDefault <> 0
            """, conn, tx);
        command.Parameters.AddWithValue("@Id", menu.Id);
        command.Parameters.AddWithValue("@Profile", menu.ProfileId);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task InsertSectorAsync(SqliteConnection conn, SqliteTransaction tx, RadialSector s)
    {
        var cmd = new SqliteCommand("""
            INSERT INTO RadialSectors (Id,MenuId,Idx,Label,IconGlyph,Color,ActionId,WorkflowId,SubMenuId,IsEnabled)
            VALUES (@Id,@MenuId,@Idx,@Label,@Icon,@Color,@AId,@WId,@SubId,@Enabled)
            """, conn, tx);
        cmd.Parameters.AddWithValue("@Id", s.Id);
        cmd.Parameters.AddWithValue("@MenuId", s.MenuId);
        cmd.Parameters.AddWithValue("@Idx", s.Index);
        cmd.Parameters.AddWithValue("@Label", s.Label);
        cmd.Parameters.AddWithValue("@Icon", s.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", s.Color);
        cmd.Parameters.AddWithValue("@AId", (object?)s.ActionId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@WId", (object?)s.WorkflowId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SubId", (object?)s.SubMenuId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Enabled", s.IsEnabled ? 1 : 0);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<List<RadialSector>> GetSectorsAsync(SqliteConnection conn, string menuId)
    {
        var cmd = new SqliteCommand("SELECT * FROM RadialSectors WHERE MenuId = @Id ORDER BY Idx", conn);
        cmd.Parameters.AddWithValue("@Id", menuId);
        var list = new List<RadialSector>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(new RadialSector
        {
            Id = r.GetString(r.GetOrdinal("Id")),
            MenuId = r.GetString(r.GetOrdinal("MenuId")),
            Index = r.GetInt32(r.GetOrdinal("Idx")),
            Label = r.GetString(r.GetOrdinal("Label")),
            IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
            Color = r.GetString(r.GetOrdinal("Color")),
            ActionId = r.IsDBNull(r.GetOrdinal("ActionId")) ? null : r.GetString(r.GetOrdinal("ActionId")),
            WorkflowId = r.IsDBNull(r.GetOrdinal("WorkflowId")) ? null : r.GetString(r.GetOrdinal("WorkflowId")),
            SubMenuId = r.IsDBNull(r.GetOrdinal("SubMenuId")) ? null : r.GetString(r.GetOrdinal("SubMenuId")),
            IsEnabled = r.GetInt32(r.GetOrdinal("IsEnabled")) == 1
        });
        return list;
    }

    private static RadialMenu MapMenu(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        SectorCount = r.GetInt32(r.GetOrdinal("SectorCount")),
        InnerRadius = r.GetDouble(r.GetOrdinal("InnerRadius")),
        OuterRadius = r.GetDouble(r.GetOrdinal("OuterRadius")),
        ProfileId = r.GetString(r.GetOrdinal("ProfileId")),
        IsDefault = r.GetInt32(r.GetOrdinal("IsDefault")) == 1,
        ParentMenuId = SafeGetString(r, "ParentMenuId"),
        Description = SafeGetString(r, "Description") ?? string.Empty
    };

    private static string? SafeGetString(SqliteDataReader r, string col)
    {
        try { int ord = r.GetOrdinal(col); return r.IsDBNull(ord) ? null : r.GetString(ord); } catch { return null; }
    }
}
