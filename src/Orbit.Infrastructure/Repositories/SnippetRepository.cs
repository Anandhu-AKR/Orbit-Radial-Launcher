using Microsoft.Data.Sqlite;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Repositories;

public class SnippetRepository : ISnippetRepository
{
    private readonly IDatabaseService _db;

    public SnippetRepository(IDatabaseService db) => _db = db;

    public async Task<Snippet?> GetByIdAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Snippets WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapSnippet(reader) : null;
    }

    public async Task<IReadOnlyList<Snippet>> GetAllAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Snippets ORDER BY IsPinned DESC, Title", conn);
        return await ReadAllAsync(cmd);
    }

    public async Task<IReadOnlyList<Snippet>> GetByCategoryAsync(string categoryId)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Snippets WHERE CategoryId = @Cat ORDER BY IsPinned DESC, Title", conn);
        cmd.Parameters.AddWithValue("@Cat", categoryId);
        return await ReadAllAsync(cmd);
    }

    public async Task<IReadOnlyList<Snippet>> SearchAsync(string query)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand(
            "SELECT * FROM Snippets WHERE Title LIKE @Q OR Content LIKE @Q OR Tags LIKE @Q ORDER BY UsageCount DESC, Title",
            conn);
        cmd.Parameters.AddWithValue("@Q", $"%{query}%");
        return await ReadAllAsync(cmd);
    }

    public async Task<IReadOnlyList<Snippet>> GetFavoritesAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Snippets WHERE IsFavorite = 1 ORDER BY Title", conn);
        return await ReadAllAsync(cmd);
    }

    public async Task<IReadOnlyList<Snippet>> GetPinnedAsync()
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("SELECT * FROM Snippets WHERE IsPinned = 1 ORDER BY Title", conn);
        return await ReadAllAsync(cmd);
    }

    public async Task<bool> InsertAsync(Snippet s)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            INSERT INTO Snippets (Id, Title, Content, CategoryId, Tags, IconGlyph, Color, HotkeyId,
                IsFavorite, IsPinned, IsProtected, InsertionMode, UsageCount, CreatedAt, ModifiedAt)
            VALUES (@Id, @Title, @Content, @CategoryId, @Tags, @IconGlyph, @Color, @HotkeyId,
                @IsFavorite, @IsPinned, @IsProtected, @InsertionMode, @UsageCount, @CreatedAt, @ModifiedAt)
            """, conn);
        AddSnippetParams(cmd, s);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateAsync(Snippet s)
    {
        s.ModifiedAt = DateTime.UtcNow;
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            UPDATE Snippets SET Title=@Title, Content=@Content, CategoryId=@CategoryId, Tags=@Tags,
                IconGlyph=@IconGlyph, Color=@Color, HotkeyId=@HotkeyId, IsFavorite=@IsFavorite,
                IsPinned=@IsPinned, IsProtected=@IsProtected, InsertionMode=@InsertionMode,
                UsageCount=@UsageCount, ModifiedAt=@ModifiedAt WHERE Id=@Id
            """, conn);
        AddSnippetParams(cmd, s);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("""
            DELETE FROM Snippets WHERE Id = @Id
              AND NOT EXISTS (SELECT 1 FROM Actions WHERE Type = @InsertType AND Target = @Id)
              AND NOT EXISTS (SELECT 1 FROM WorkflowSteps WHERE ActionId IS NULL AND ActionType = @InsertType AND Target = @Id)
              AND NOT EXISTS (SELECT 1 FROM HotkeyBindings WHERE SnippetId = @Id)
            """, conn);
        cmd.Parameters.AddWithValue("@Id", id);
        cmd.Parameters.AddWithValue("@InsertType", (int)ActionType.InsertSnippet);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task IncrementUsageAsync(string id)
    {
        await using var conn = new SqliteConnection(_db.GetConnectionString());
        await conn.OpenAsync();
        var cmd = new SqliteCommand("UPDATE Snippets SET UsageCount = UsageCount + 1 WHERE Id = @Id", conn);
        cmd.Parameters.AddWithValue("@Id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    private static void AddSnippetParams(SqliteCommand cmd, Snippet s)
    {
        cmd.Parameters.AddWithValue("@Id", s.Id);
        cmd.Parameters.AddWithValue("@Title", s.Title);
        cmd.Parameters.AddWithValue("@Content", s.Content);
        cmd.Parameters.AddWithValue("@CategoryId", s.CategoryId);
        cmd.Parameters.AddWithValue("@Tags", s.Tags);
        cmd.Parameters.AddWithValue("@IconGlyph", s.IconGlyph);
        cmd.Parameters.AddWithValue("@Color", s.Color);
        cmd.Parameters.AddWithValue("@HotkeyId", (object?)s.HotkeyId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@IsFavorite", s.IsFavorite ? 1 : 0);
        cmd.Parameters.AddWithValue("@IsPinned", s.IsPinned ? 1 : 0);
        cmd.Parameters.AddWithValue("@IsProtected", s.IsProtected ? 1 : 0);
        cmd.Parameters.AddWithValue("@InsertionMode", (int)s.InsertionMode);
        cmd.Parameters.AddWithValue("@UsageCount", s.UsageCount);
        cmd.Parameters.AddWithValue("@CreatedAt", s.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("@ModifiedAt", s.ModifiedAt.ToString("O"));
    }

    private static Snippet MapSnippet(SqliteDataReader r) => new()
    {
        Id = r.GetString(r.GetOrdinal("Id")),
        Title = r.GetString(r.GetOrdinal("Title")),
        Content = r.GetString(r.GetOrdinal("Content")),
        CategoryId = r.GetString(r.GetOrdinal("CategoryId")),
        Tags = r.GetString(r.GetOrdinal("Tags")),
        IconGlyph = r.GetString(r.GetOrdinal("IconGlyph")),
        Color = r.GetString(r.GetOrdinal("Color")),
        HotkeyId = r.IsDBNull(r.GetOrdinal("HotkeyId")) ? null : r.GetString(r.GetOrdinal("HotkeyId")),
        IsFavorite = r.GetInt32(r.GetOrdinal("IsFavorite")) == 1,
        IsPinned = r.GetInt32(r.GetOrdinal("IsPinned")) == 1,
        IsProtected = r.GetInt32(r.GetOrdinal("IsProtected")) == 1,
        InsertionMode = (InsertionMode)r.GetInt32(r.GetOrdinal("InsertionMode")),
        UsageCount = r.GetInt32(r.GetOrdinal("UsageCount")),
        CreatedAt = DateTime.Parse(r.GetString(r.GetOrdinal("CreatedAt"))),
        ModifiedAt = DateTime.Parse(r.GetString(r.GetOrdinal("ModifiedAt")))
    };

    private static async Task<IReadOnlyList<Snippet>> ReadAllAsync(SqliteCommand cmd)
    {
        var list = new List<Snippet>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) list.Add(MapSnippet(reader));
        return list;
    }
}
