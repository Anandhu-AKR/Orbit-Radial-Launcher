using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Data.Sqlite;
using Orbit.Infrastructure.Repositories;
using Orbit.Core.Interfaces;
using Orbit.Core.Models;

namespace Orbit.Infrastructure.Presets;

public class PresetService
{
    private readonly IRepository<Preset> _presetRepo;
    private readonly IDatabaseService _database;
    private readonly ILogger<PresetService> _logger;

    public PresetService(
        IRepository<Preset> presetRepo,
        IDatabaseService database,
        ILogger<PresetService> logger)
    {
        _presetRepo = presetRepo;
        _database = database;
        _logger = logger;
    }

    public async Task SeedBuiltInPresetsAsync()
    {
        var existing = await _presetRepo.GetAllAsync();
        var existingIds = existing.Select(preset => preset.Id).ToHashSet(StringComparer.Ordinal);

        var packs = new[]
        {
            CreatePack("preset_dev", "Developer Workspace", "Code editing, Git, terminal tools & keyboard shortcuts", "Developer", "\uE943", "#10B981", [
                ("VS Code", "\uE943", ActionType.LaunchApplication, "code", ""),
                ("Terminal Here", "\uE756", ActionType.LaunchTerminal, "wt.exe", ""),
                ("GitHub", "\uE774", ActionType.OpenWebsite, "https://github.com", ""),
                ("Format Document", "\uE8D7", ActionType.SendKeyboardShortcut, "Shift+Alt+F", ""),
                ("Toggle Terminal", "\uE756", ActionType.SendKeyboardShortcut, "Ctrl+`", ""),
                ("Command Palette", "\uE71D", ActionType.SendKeyboardShortcut, "Ctrl+Shift+P", "")
            ]),
            CreatePack("preset_office", "Office Productivity", "Documents, spreadsheets, email templates & formatting", "Office", "\uE821", "#3B82F6", [
                ("Notepad", "\uE8C8", ActionType.LaunchApplication, "notepad.exe", ""),
                ("Calculator", "\uE8EF", ActionType.LaunchApplication, "calc.exe", ""),
                ("File Explorer", "\uE838", ActionType.OpenFileExplorer, "", ""),
                ("Search Online", "\uE721", ActionType.OpenWebsite, "https://google.com", ""),
                ("Lock Screen", "\uE72E", ActionType.LockWorkstation, "", ""),
                ("Show Desktop", "\uE7F4", ActionType.ShowDesktop, "", "")
            ]),
            CreatePack("preset_designer", "Designer Workspace", "Creative workflows, assets, design tools & canvas controls", "Design", "\uE790", "#8B5CF6", [
                ("Design Hub", "\uE790", ActionType.OpenWebsite, "https://figma.com", ""),
                ("Asset Folder", "\uE838", ActionType.OpenFileExplorer, "", ""),
                ("Color Tool", "\uE790", ActionType.SendKeyboardShortcut, "Win+Shift+C", ""),
                ("Snip Screen", "\uE722", ActionType.SendKeyboardShortcut, "Win+Shift+S", ""),
                ("Full Screen", "\uE740", ActionType.MaximizeWindow, "", ""),
                ("Task Manager", "\uE9D5", ActionType.OpenTaskManager, "", "")
            ]),
            CreatePack("preset_student", "Student Productivity", "Research links, calculators, notes & distractions control", "Student", "\uE7BE", "#F59E0B", [
                ("Wikipedia", "\uE774", ActionType.OpenWebsite, "https://wikipedia.org", ""),
                ("Calculator", "\uE8EF", ActionType.LaunchApplication, "calc.exe", ""),
                ("Take Note", "\uE8C8", ActionType.LaunchApplication, "notepad.exe", ""),
                ("Mute Volume", "\uE74F", ActionType.VolumeMute, "", ""),
                ("Close Window", "\uE711", ActionType.MinimizeWindow, "", ""),
                ("Study Timer", "\uE823", ActionType.ShowNotification, "Pomodoro session started!", "")
            ]),
            CreatePack("preset_gaming", "Gaming Pack", "Launchers, chat overlays, volume mixer & focus controls", "Gaming", "\uE7FC", "#EF4444", [
                ("Game Bar", "\uE7FC", ActionType.SendKeyboardShortcut, "Win+G", ""),
                ("Volume Up", "\uE995", ActionType.VolumeUp, "", ""),
                ("Volume Down", "\uE994", ActionType.VolumeDown, "", ""),
                ("Mute", "\uE74F", ActionType.VolumeMute, "", ""),
                ("Discord", "\uE717", ActionType.LaunchApplication, "discord", ""),
                ("Lock PC", "\uE72E", ActionType.LockWorkstation, "", "")
            ]),
            CreatePack("preset_general", "General Windows", "Essential Windows window, app, and system shortcuts", "General", "\uE770", "#6366F1", [
                ("File Explorer", "\uE838", ActionType.OpenFileExplorer, "", ""),
                ("Task Manager", "\uE9D5", ActionType.OpenTaskManager, "", ""),
                ("Settings", "\uE713", ActionType.OpenSettings, "", ""),
                ("Terminal", "\uE756", ActionType.LaunchTerminal, "", ""),
                ("Show Desktop", "\uE7F4", ActionType.ShowDesktop, "", ""),
                ("Lock Workstation", "\uE72E", ActionType.LockWorkstation, "", "")
            ])
        };

        foreach (var pack in packs.Where(pack => !existingIds.Contains(pack.Id)))
            await _presetRepo.InsertAsync(pack);
    }

    private static Preset CreatePack(string id, string name, string desc, string category, string icon, string color,
        (string Label, string Glyph, ActionType Type, string Target, string Args)[] items)
    {
        var menuData = new
        {
            SchemaVersion = 1,
            Name = name,
            SectorCount = items.Length,
            Sectors = items.Select((it, i) => new
            {
                Index = i,
                Label = it.Label,
                IconGlyph = it.Glyph,
                Color = color,
                ActionType = it.Type.ToString(),
                Target = it.Target,
                Arguments = it.Args
            }).ToList()
        };

        return new Preset
        {
            Id = id,
            Name = name,
            Description = desc,
            Category = category,
            IconGlyph = icon,
            Color = color,
            IsBuiltIn = true,
            ContentJson = JsonSerializer.Serialize(menuData, new JsonSerializerOptions { WriteIndented = true })
        };
    }

    public Task<IReadOnlyList<Preset>> GetPresetsAsync() => _presetRepo.GetAllAsync();

    public PresetPreview Preview(Preset preset)
    {
        try
        {
            return PresetDocument.Parse(preset).Preview;
        }
        catch (FormatException ex)
        {
            return new PresetPreview(preset.Name, [], ex.Message);
        }
        catch (JsonException)
        {
            return new PresetPreview(preset.Name, [], "The preset format or a field type is invalid.");
        }
    }

    public async Task<bool> InstallPresetAsync(string presetId) => await InstallAsMenuAsync(presetId) != null;

    public async Task<string?> InstallAsMenuAsync(string presetId, string profileId = "")
    {
        var preset = await _presetRepo.GetByIdAsync(presetId);
        if (preset == null) return null;

        try
        {
            var document = PresetDocument.Parse(preset);
            document.Menu.ProfileId = profileId;
            foreach (var action in document.Actions) action.ProfileId = profileId;
            await using var connection = new SqliteConnection(_database.GetConnectionString());
            await connection.OpenAsync();
            await using var transaction = connection.BeginTransaction();
            foreach (var action in document.Actions)
            {
                if (!await ActionRepository.InsertAsync(connection, transaction, action))
                    return null;
            }
            await RadialMenuRepository.InsertAsync(connection, transaction, document.Menu);
            await transaction.CommitAsync();
            return document.Menu.Id;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or SqliteException)
        {
            _logger.LogWarning("Preset installation rejected. Id={PresetId} Error={ErrorType} Code={ErrorCode}",
                presetId, ex.GetType().Name, (ex as SqliteException)?.SqliteExtendedErrorCode);
            return null;
        }
    }
}
