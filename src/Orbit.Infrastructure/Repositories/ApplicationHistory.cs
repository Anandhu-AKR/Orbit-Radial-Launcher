using Microsoft.Data.Sqlite;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Repositories;

public sealed record ApplicationHistoryItem(string Target, string Name, ActionType Type, bool Favourite, string LastLaunch);

public sealed class ApplicationHistory(IDatabaseService database)
{
    public const int MaximumDialPins = 8;

    public Task<IReadOnlyList<ApplicationHistoryItem>> ReadAsync() => ReadAsync(pinsOnly: false);

    public Task<IReadOnlyList<ApplicationHistoryItem>> ReadDialPinsAsync() => ReadAsync(pinsOnly: true);

    private async Task<IReadOnlyList<ApplicationHistoryItem>> ReadAsync(bool pinsOnly)
    {
        await using var connection = new SqliteConnection(database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new SqliteCommand("""
            SELECT Target, Name, Type, Favourite, LastLaunch FROM ApplicationHistory
            WHERE Favourite <> 0 OR (@PinsOnly = 0 AND LastLaunch <> '')
            ORDER BY CASE WHEN @PinsOnly = 1 THEN rowid END, LastLaunch DESC
            LIMIT CASE WHEN @PinsOnly = 1 THEN @Max ELSE -1 END
            """, connection);
        command.Parameters.AddWithValue("@PinsOnly", pinsOnly ? 1 : 0);
        command.Parameters.AddWithValue("@Max", MaximumDialPins);
        var result = new List<ApplicationHistoryItem>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            result.Add(new(reader.GetString(0), reader.GetString(1), (ActionType)reader.GetInt32(2),
                reader.GetInt32(3) != 0, reader.GetString(4)));
        return result;
    }

    public Task<bool> ToggleFavouriteAsync(OrbitAction action) => WriteAsync(action, pinOperation: true);
    public Task<bool> PinAsync(OrbitAction action) => WriteAsync(action, pinOperation: true, keepPinned: true);
    public Task RecordLaunchAsync(OrbitAction action) => WriteAsync(action, pinOperation: false);

    private async Task<bool> WriteAsync(OrbitAction action, bool pinOperation, bool keepPinned = false)
    {
        await using var connection = new SqliteConnection(database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new SqliteCommand("""
            INSERT INTO ApplicationHistory (Target,Name,Type,Favourite,LastLaunch)
            SELECT @Target,@Name,@Type,@PinOperation,@Launch
            WHERE @PinOperation = 0
               OR EXISTS (SELECT 1 FROM ApplicationHistory WHERE Target = @Target AND Favourite <> 0)
               OR (SELECT COUNT(*) FROM ApplicationHistory WHERE Favourite <> 0) < @Max
            ON CONFLICT(Target) DO UPDATE SET Name=excluded.Name,Type=excluded.Type,
                Favourite=CASE
                    WHEN @KeepPinned=1 THEN 1
                    WHEN @PinOperation=1 THEN 1-ApplicationHistory.Favourite
                    ELSE ApplicationHistory.Favourite END,
                LastLaunch=CASE WHEN @PinOperation=0 THEN @Launch ELSE ApplicationHistory.LastLaunch END
            """, connection);
        command.Parameters.AddWithValue("@Target", action.Target);
        command.Parameters.AddWithValue("@Name", action.Name);
        command.Parameters.AddWithValue("@Type", (int)action.Type);
        command.Parameters.AddWithValue("@PinOperation", pinOperation ? 1 : 0);
        command.Parameters.AddWithValue("@KeepPinned", keepPinned ? 1 : 0);
        command.Parameters.AddWithValue("@Launch", pinOperation ? "" : DateTime.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("@Max", MaximumDialPins);
        return await command.ExecuteNonQueryAsync() > 0;
    }
}
