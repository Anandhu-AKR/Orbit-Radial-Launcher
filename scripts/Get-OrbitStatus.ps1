[CmdletBinding()]
param([string]$BuildRoot = 'B:\CUSTOM TOOLS\Orbit builds')
$latestPath = Join-Path $BuildRoot 'latest.json'
$latest = if (Test-Path -LiteralPath $latestPath) { Get-Content -LiteralPath $latestPath -Raw | ConvertFrom-Json }
$processes = @(Get-CimInstance Win32_Process -Filter "Name='Orbit.App.exe'" | ForEach-Object {
    $path = $_.ExecutablePath
    $version = if ($path -and (Test-Path -LiteralPath $path)) { (Get-Item -LiteralPath $path).VersionInfo.ProductVersion }
    [pscustomobject]@{
        Id = $_.ProcessId
        Path = $path
        Version = $version
        Started = $_.CreationDate
        Mode = if ($_.CommandLine -match '(?:^|\s)--sandbox(?:\s|$)') { 'Sandbox' } else { 'Normal or unknown' }
        MatchesLatest = ($latest -and $path -eq $latest.Executable)
    }
})
[pscustomobject]@{ Latest = $latest; Running = $processes }
