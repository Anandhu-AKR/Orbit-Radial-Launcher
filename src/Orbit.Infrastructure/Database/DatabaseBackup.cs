using System.IO;
using Microsoft.Data.Sqlite;
using Orbit.Core.Interfaces;

namespace Orbit.Infrastructure.Database;

public sealed class DatabaseBackup(IDatabaseService database)
{
    public string Create()
    {
        var sourceSettings = new SqliteConnectionStringBuilder(database.GetConnectionString())
        {
            Mode = SqliteOpenMode.ReadOnly, Pooling = false
        };
        using var source = new SqliteConnection(sourceSettings.ToString());
        source.Open();

        string directory = Path.GetDirectoryName(Path.GetFullPath(sourceSettings.DataSource))!;
        string destination = Path.Combine(directory, $"orbit_backup_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.db");
        using (File.Open(destination, FileMode.CreateNew))
        {
        }

        try
        {
            var destinationSettings = new SqliteConnectionStringBuilder
            {
                DataSource = destination, Mode = SqliteOpenMode.ReadWrite, Pooling = false
            };
            using var copy = new SqliteConnection(destinationSettings.ToString());
            copy.Open();
            source.BackupDatabase(copy);
            return destination;
        }
        catch
        {
            File.Delete(destination);
            throw;
        }
    }
}
