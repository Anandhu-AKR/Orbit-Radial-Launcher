# Orbit — External Automation Providers

## 1. Architecture
Orbit provides a standardized extensible architecture for invoking external Windows automation engines without coupling the radial menu renderer directly to external tooling.

---

## 2. Supported Automation Providers

### 2.1 PowerShell Actions (`RunPowerShellExecutor`)
- **Execution Mechanism**: Invokes `powershell.exe` with `-NoProfile -NonInteractive -ExecutionPolicy Bypass`.
- **Output Capture**: Captures `StandardOutput` and `StandardError` with execution timing.
- **Safety**: PowerShell commands must be explicitly created or confirmed by the user. Imported presets cannot run PowerShell scripts without explicit user review.

### 2.2 Windows Task Scheduler (`RunTaskSchedulerExecutor`)
- **Execution Mechanism**: Triggers registered tasks via `schtasks.exe /run /tn "<TaskName>"`.
- **Use Case**: Allows users to trigger existing system tasks, maintenance scripts, or elevated tasks configured in Windows Task Scheduler without elevating the main Orbit process.

### 2.3 Application Protocol & URI Schemes
- **Execution Mechanism**: Dispatches configured URI protocols (`mailto:`, `vscode:`, `spotify:`, `slack:`, etc.) via Windows ShellExecute.
- **Validation**: Restricts pseudo-protocols (`javascript:`, `data:`, `file:`) to prevent script injection.

### 2.4 Power Automate Desktop (Adapter-Ready)
- Architecture allows triggering Power Automate Desktop flows via local CLI dispatcher where installed.
