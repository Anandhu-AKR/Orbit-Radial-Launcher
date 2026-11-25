[CmdletBinding()]
param([switch]$Normal, [switch]$Tray, [switch]$SoftwareRendering, [guid]$SandboxId = [guid]::Empty,
    [string]$BuildRoot = 'B:\CUSTOM TOOLS\Orbit builds', [switch]$PassThru)
$ErrorActionPreference = 'Stop'
$status = & (Join-Path $PSScriptRoot 'Get-OrbitStatus.ps1') -BuildRoot $BuildRoot
if (-not $status.Latest) { throw 'Publish a build with Publish-Orbit.ps1 first.' }
$exe = $status.Latest.Executable
if (-not (Test-Path -LiteralPath $exe -PathType Leaf) -or
    (Get-FileHash -LiteralPath $exe).Hash -ne $status.Latest.Sha256) { throw 'The published executable is missing or changed.' }
if ($Normal -and ($Tray -or $SandboxId -ne [guid]::Empty)) { throw '-Tray and -SandboxId require sandbox mode.' }
if ($status.Running) {
    foreach ($existing in $status.Running) {
        Write-Warning "Running Orbit PID $($existing.Id), $($existing.Mode), $($existing.Path)"
    }
    if ($Normal -and ($status.Running | Where-Object Mode -eq 'Normal or unknown')) {
        throw 'Exit the running normal instance before launching another normal build.'
    }
}
$launch = @{ FilePath = $exe; WorkingDirectory = (Split-Path -Parent $exe); PassThru = $true }
$arguments = @()
if (-not $Normal) {
    $arguments = @('--sandbox')
    if ($Tray) { $arguments += '--tray' }
    if ($SandboxId -ne [guid]::Empty) { $arguments += "--sandbox-id=$($SandboxId.ToString('N'))" }
}
if ($SoftwareRendering) { $arguments += '--software-rendering' }
if ($arguments.Count) { $launch.ArgumentList = $arguments }
$process = Start-Process @launch
if ($PassThru) { $process } else { "Launched Orbit $($status.Latest.Version) as PID $($process.Id)." }
