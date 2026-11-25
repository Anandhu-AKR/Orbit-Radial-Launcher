# Orbit — Presets Format & Community Architecture

## 1. Overview
Orbit includes a declarative local preset system (`Orbit.Infrastructure.Presets.PresetService`) allowing users to install, export, duplicate, and share curated radial menu and workflow collections.

---

## 2. Built-In Preset Packs

Orbit includes 6 pre-configured preset packs seeded into SQLite on startup:
1. **Developer Workspace**: VS Code, Windows Terminal, GitHub, Format Document (`Shift+Alt+F`), Toggle Terminal (`Ctrl+\``), and Command Palette (`Ctrl+Shift+P`).
2. **Office Productivity**: Notepad, Calculator, File Explorer, Search Online, Lock PC, and Show Desktop.
3. **Designer Workspace**: Figma, Asset Folder, Color Tool (`Win+Shift+C`), Snip Screen (`Win+Shift+S`), Maximize Window, and Task Manager.
4. **Student Productivity**: Wikipedia, Calculator, Notepad, Volume Mute, Minimize Window, and Pomodoro Notification.
5. **Gaming Pack**: Xbox Game Bar (`Win+G`), Volume Up/Down/Mute, Discord, and Lock PC.
6. **General Windows**: Essential window management and quick system utility shortcuts.

---

## 3. Declarative JSON Schema
```json
{
  "$schema": "https://orbit.local/schemas/preset-v1.json",
  "id": "preset_dev",
  "name": "Developer Workspace",
  "description": "Code editing, Git, terminal tools & keyboard shortcuts",
  "author": "Orbit",
  "version": "1.0.0",
  "category": "Developer",
  "iconGlyph": "\uE943",
  "color": "#10B981",
  "menu": {
    "name": "Developer Workspace",
    "sectorCount": 6,
    "sectors": [
      {
        "index": 0,
        "label": "VS Code",
        "iconGlyph": "\uE943",
        "color": "#10B981",
        "actionType": "LaunchApplication",
        "target": "code",
        "arguments": ""
      },
      {
        "index": 1,
        "label": "Format Document",
        "iconGlyph": "\uE8D7",
        "color": "#10B981",
        "actionType": "SendKeyboardShortcut",
        "target": "Shift+Alt+F",
        "arguments": ""
      }
    ]
  }
}
```

---

## 4. Security & Safety Principles
- **No Unrestricted Script Execution**: Installing a preset never silently executes arbitrary binaries or shell commands.
- **Schema Validation**: Imported JSON is validated against strict property constraints.
- **ID De-duplication**: Replaced IDs are assigned newly generated GUIDs during installation to prevent overwriting existing user data.
