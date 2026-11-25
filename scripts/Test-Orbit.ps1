[CmdletBinding()]
param([string]$Sdk = 'B:\dotnet\dotnet.exe', [switch]$SkipBuild, [switch]$PublishedSmoke,
    [string]$BuildRoot = 'B:\CUSTOM TOOLS\Orbit builds')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$testArgs = @('test', (Join-Path $root 'Orbit.sln'), '-c', 'Release', '-m:1', '-nodeReuse:false')
if ($SkipBuild) { $testArgs += @('--no-build','--no-restore') }
& $Sdk @testArgs
if ($LASTEXITCODE -ne 0) { throw "Orbit tests failed ($LASTEXITCODE)." }
if ($PublishedSmoke) {
    & powershell.exe -NoProfile -STA -File (Join-Path $PSScriptRoot 'Test-OrbitPublished.ps1') -BuildRoot $BuildRoot
    if ($LASTEXITCODE -ne 0) { throw "Packaged smoke test failed ($LASTEXITCODE)." }
}
