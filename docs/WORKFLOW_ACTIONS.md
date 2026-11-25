# Orbit — Workflow Actions & Automation Engine

## 1. Sequential Workflow Pipeline
Orbit's automation engine (`Orbit.Workflows.Engine.WorkflowEngine`) executes multi-step productivity recipes with fine-grained error continuation, step delays, and status tracking.

---

## 2. Reusable Action Block Library

| Action Type | Target Configuration | Parameter Description |
|---|---|---|
| `LaunchApplication` | Executable path or URI | Launches app, toolchain, or system utility |
| `LaunchWithArguments` | Executable path | Passes command-line arguments to target |
| `SendKeyboardShortcut` | Shortcut string (e.g., `Ctrl+Shift+P`) | Simulates key sequence using native `SendInput` |
| `OpenWebsite` | URL | Launches URL in default web browser |
| `OpenFile` | File path | Opens file with default association |
| `OpenFolder` | Directory path | Opens folder in File Explorer |
| `LaunchTerminal` | Working directory or command | Opens Windows Terminal / PowerShell session |
| `CopyText` | Plain text | Places text on clipboard |
| `PasteText` | Snippet / template text | Pastes text directly into active application |
| `InsertSnippet` | Snippet ID | Inserts personal snippet with dynamic variables |
| `RunPowerShell` | PowerShell script command | Executes command in isolated background process |
| `RunTaskScheduler` | Task name | Triggers a Windows scheduled task |
| `MinimizeWindow` | None | Minimizes active window |
| `MaximizeWindow` | None | Maximizes active window |
| `RestoreWindow` | None | Restores active window |
| `LockWorkstation` | None | Secures Windows session |
| `ShowDesktop` | None | Minimizes all windows to reveal desktop |
| `ShowNotification` | Toast message | Displays Windows notification toast |
| `Wait` | Milliseconds | Pauses workflow execution |
| `ExecuteWorkflow` | Child workflow ID | Runs sub-workflow pipeline |

---

## 3. Resilience & Cancellation
- **Cooperative Cancellation**: Every step accepts a `CancellationToken`. Workflows can be canceled mid-execution via hotkey or UI.
- **`ContinueOnError`**: Configurable per-step toggle allowing pipeline execution to continue even if a non-critical step fails.
- **Audit Logging**: Successful and failed runs are recorded in `ExecutionLogs` with duration metrics (never logging private passwords or snippet contents).
