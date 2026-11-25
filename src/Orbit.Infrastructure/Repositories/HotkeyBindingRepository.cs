using Microsoft.Data.Sqlite;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Repositories;

public class HotkeyBindingRepository : IRepository<HotkeyBinding>
{
    private readonly IDatabaseService _db;
    public HotkeyBindingRepository(IDatabaseService db) => _db = db;

    public async Task<HotkeyBinding?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM HotkeyBindings WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<HotkeyBinding>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM HotkeyBindings ORDER BY Name", conn);
        var list = new List<HotkeyBinding>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<bool> InsertAsync(HotkeyBinding h)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            INSERT INTO HotkeyBindings (Id,Name,Modifiers,VirtualKeyCode,ActionId,WorkflowId,SnippetId,Scope,IsEnabled,ProfileId,CategoryName)
            VALUES (@Id,@Name,@Mod,@Key,@AId,@WId,@SId,@Scope,@Enabled,@Profile,@Cat)
            """, conn);
        AddParams(cmd, h);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(HotkeyBinding h)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            UPDATE HotkeyBindings SET Name=@Name,Modifiers=@Mod,VirtualKeyCode=@Key,ActionId=@AId,
                WorkflowId=@WId,SnippetId=@SId,Scope=@Scope,IsEnabled=@Enabled,ProfileId=@Profile,CategoryName=@Cat
            WHERE Id=@Id
            """, conn);
        AddParams(cmd, h);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("DELETE FROM HotkeyBindings WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static void AddParams(SqliteCommand cmd, HotkeyBinding h)
    {
        cmd.Parameters.AddWithValue("@Id", h.Id);
        cmd.Parameters.AddWithValue("@Name", h.Name);
        cmd.Parameters.AddWithValue("@Mod", (int)h.Modifiers);
        cmd.Parameters.AddWithValue("@Key", h.VirtualKeyCode);
        cmd.Parameters.AddWithValue("@AId", (object?)h.ActionId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@WId", (object?)h.WorkflowId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@SId", (object?)h.SnippetId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Scope", h.Scope);
        cmd.Parameters.AddWithValue("@Enabled", h.IsEnabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@Profile", h.ProfileId);
        cmd.Parameters.AddWithValue("@Cat", h.CategoryName);
    }

    private static HotkeyBinding Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        Modifiers = (ModifierKeys)r.GetInt32(r.GetOrdinal("Modifiers")),
        VirtualKeyCode = r.GetInt32(r.GetOrdinal("VirtualKeyCode")),
        ActionId = r.IsDBNull(r.GetOrdinal("ActionId")) ? null : r.GetString(r.GetOrdinal("ActionId")),
        WorkflowId = r.IsDBNull(r.GetOrdinal("WorkflowId")) ? null : r.GetString(r.GetOrdinal("WorkflowId")),
        SnippetId = r.IsDBNull(r.GetOrdinal("SnippetId")) ? null : r.GetString(r.GetOrdinal("SnippetId")),
        Scope = r.GetString(r.GetOrdinal("Scope")),
        IsEnabled = r.GetInt32(r.GetOrdinal("IsEnabled")) == 1,
        ProfileId = r.GetString(r.GetOrdinal("ProfileId")),
        CategoryName = r.GetString(r.GetOrdinal("CategoryName"))
    };
}
