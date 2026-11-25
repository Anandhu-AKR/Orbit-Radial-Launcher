using Microsoft.Data.Sqlite;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Repositories;

public class SnippetCategoryRepository : ISnippetCategoryRepository
{
    private readonly IDatabaseService _db;

    public SnippetCategoryRepository(IDatabaseService db) => _db = db;

    public async Task<SnippetCategory?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM SnippetCategories WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<IReadOnlyList<SnippetCategory>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM SnippetCategories ORDER BY SortOrder, Name", conn);
        return await ReadAll(cmd);
    }

    public async Task<IReadOnlyList<SnippetCategory>> GetOrderedAsync() => await GetAllAsync();

    public async Task<bool> InsertAsync(SnippetCategory c)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand(
            "INSERT INTO SnippetCategories (Id, Name, IconGlyph, Color, SortOrder, IsBuiltIn) VALUES (@Id, @Name, @Icon, @Color, @Sort, @BuiltIn)", conn);
        cmd.Parameters.AddWithValue("@Id", c.Id);
        cmd.Parameters.AddWithValue("@Name", c.Name);
        cmd.Parameters.AddWithValue("@Icon", c.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", c.Color);
        cmd.Parameters.AddWithValue("@Sort", c.SortOrder);
        cmd.Parameters.AddWithValue("@BuiltIn", c.IsBuiltIn ? 1 : 0);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(SnippetCategory c)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand(
            "UPDATE SnippetCategories SET Name=@Name, IconGlyph=@Icon, Color=@Color, SortOrder=@Sort WHERE Id=@Id", conn);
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
        var cmd = new SqliteCommand("DELETE FROM SnippetCategories WHERE Id = @Id AND IsBuiltIn = 0", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static SnippetCategory Map(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Name = r.GetString(r.GetOrdinal("Name")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        SortOrder = r.GetInt32(r.GetOrdinal("SortOrder")),
        IsBuiltIn = r.GetInt32(r.GetOrdinal("IsBuiltIn")) == 1
    };

    private static async Task<IReadOnlyList<SnippetCategory>> ReadAll(SqliteCommand cmd)
    {
        var list = new List<SnippetCategory>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }
}
