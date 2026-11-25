using System.IO;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Orbit.Core.Models;
using Orbit.Infrastructure.Database;
using Orbit.Infrastructure.Presets;
using Orbit.Infrastructure.Repositories;
using Xunit;

namespace Orbit.Infrastructure.Tests;

public sealed class PersistenceTests : IAsyncLifetime
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"Orbit-tests-{Guid.NewGuid():N}.db");
    private DatabaseService _database = null!;
    private PresetRepository _presets = null!;
    private PresetService _service = null!;

    public Task InitializeAsync()
    {
        _database = new DatabaseService(NullLogger<DatabaseService>.Instance, _path);
        _presets = new PresetRepository(_database);
        _service = new PresetService(_presets, _database, NullLogger<PresetService>.Instance);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        using var connection = new SqliteConnection(_database.GetConnectionString());
        SqliteConnection.ClearPool(connection);
        File.Delete(_path);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task ExistingMenuSurvivesIdempotentMigration()
    {
        await ExecuteAsync("""
            CREATE TABLE RadialMenus (
                Id TEXT PRIMARY KEY, Name TEXT NOT NULL, SectorCount INTEGER NOT NULL,
                InnerRadius REAL NOT NULL, OuterRadius REAL NOT NULL, ProfileId TEXT NOT NULL,
                IsDefault INTEGER NOT NULL
            );
            INSERT INTO RadialMenus VALUES ('existing','Existing menu',6,50,180,'local-profile',1);
            """);

        await _database.InitializeAsync();
        await _database.InitializeAsync();

        var menu = Assert.IsType<RadialMenu>(await new RadialMenuRepository(_database).GetByIdAsync("existing"));
        Assert.Equal("Existing menu", menu.Name);
        Assert.Equal("local-profile", menu.ProfileId);
        Assert.Equal("", menu.Description);
        Assert.Null(menu.ParentMenuId);
    }

    [Fact]
    public async Task BackupContainsCurrentDataInConfiguredProfile()
    {
        await _database.InitializeAsync();
        var preset = await InsertPresetAsync(ValidPreset);
        string backup = new DatabaseBackup(_database).Create();
        var copy = new DatabaseService(NullLogger<DatabaseService>.Instance, backup);
        try
        {
            Assert.NotEqual(_path, backup);
            Assert.Equal(Path.GetDirectoryName(_path), Path.GetDirectoryName(backup));
            Assert.NotNull(await new PresetRepository(copy).GetByIdAsync(preset.Id));
        }
        finally
        {
            using var connection = new SqliteConnection(copy.GetConnectionString());
            SqliteConnection.ClearPool(connection);
            File.Delete(backup);
        }
    }

    [Fact]
    public async Task SeedPreservesLocalPresetsAndMakesBuiltInsAvailable()
    {
        await _database.InitializeAsync();
        await _presets.InsertAsync(new Preset { Name = "Local fixture", ContentJson = ValidPreset });
        await _service.SeedBuiltInPresetsAsync();
        await _service.SeedBuiltInPresetsAsync();

        var presets = await _service.GetPresetsAsync();
        Assert.Equal(7, presets.Count);
        Assert.All(presets, preset => Assert.True(_service.Preview(preset).CanInstall, preset.Name));
        var gaming = Assert.Single(presets, preset => preset.Id == "preset_gaming");
        Assert.Equal(3, _service.Preview(gaming).Items.Count(item => !item.Available));
    }

    [Fact]
    public async Task InstallProducesMenuSectorsAndResolvableActions()
    {
        await _database.InitializeAsync();
        var preset = await InsertPresetAsync(ValidPreset);

        Assert.True(await _service.InstallPresetAsync(preset.Id));
        var menu = Assert.Single(await new RadialMenuRepository(_database).GetAllAsync());
        Assert.Equal("Example", menu.Name);
        Assert.False(menu.IsDefault);
        Assert.Equal(4, menu.Sectors.Count);
        var actions = (await new ActionRepository(_database).GetAllAsync()).ToDictionary(action => action.Id);
        Assert.Equal(4, actions.Count);
        Assert.All(menu.Sectors, sector => Assert.Equal(ActionType.OpenWebsite, actions[sector.ActionId!].Type));
    }

    [Theory]
    [InlineData("RunPowerShell")]
    [InlineData("DoesNotExist")]
    [InlineData("0")]
    public async Task InvalidFinalSectorNeverWritesEarlierActions(string action)
    {
        await _database.InitializeAsync();
        string payload = ValidPreset.Replace(
            "\"label\":\"Four\",\"actionType\":\"OpenWebsite\"",
            $"\"label\":\"Four\",\"actionType\":\"{action}\"");
        Assert.NotEqual(ValidPreset, payload);
        var preset = await InsertPresetAsync(payload);

        Assert.False(_service.Preview(preset).CanInstall);
        Assert.False(await _service.InstallPresetAsync(preset.Id));
        Assert.Empty(await new RadialMenuRepository(_database).GetAllAsync());
        Assert.Empty(await new ActionRepository(_database).GetAllAsync());
    }

    [Fact]
    public async Task SectorWriteFailureRollsBackActionsAndMenu()
    {
        await _database.InitializeAsync();
        var preset = await InsertPresetAsync(ValidPreset);
        await ExecuteAsync("""
            CREATE TRIGGER TestRejectFinalSector BEFORE INSERT ON RadialSectors
            WHEN NEW.Idx = 3 BEGIN SELECT RAISE(ABORT, 'Injected fixture failure'); END;
            """);

        Assert.False(await _service.InstallPresetAsync(preset.Id));
        Assert.Empty(await new RadialMenuRepository(_database).GetAllAsync());
        Assert.Empty(await new ActionRepository(_database).GetAllAsync());
        await using var connection = new SqliteConnection(_database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new SqliteCommand("SELECT COUNT(*) FROM RadialSectors", connection);
        Assert.Equal(0L, await command.ExecuteScalarAsync());
    }

    private async Task<Preset> InsertPresetAsync(string json)
    {
        var preset = new Preset { Name = "Fixture", ContentJson = json };
        Assert.True(await _presets.InsertAsync(preset));
        return preset;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqliteConnection(_database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new SqliteCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private const string ValidPreset = """
        {
          "schemaVersion":1,
          "name":"Example",
          "sectorCount":4,
          "sectors":[
            {"index":0,"label":"One","actionType":"OpenWebsite","target":"https://example.invalid/1"},
            {"index":1,"label":"Two","actionType":"OpenWebsite","target":"https://example.invalid/2"},
            {"index":2,"label":"Three","actionType":"OpenWebsite","target":"https://example.invalid/3"},
            {"index":3,"label":"Four","actionType":"OpenWebsite","target":"https://example.invalid/4"}
          ]
        }
        """;
}
