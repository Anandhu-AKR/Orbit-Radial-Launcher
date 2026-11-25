[CmdletBinding()]
param([ValidateSet('Debug','Release')][string]$Configuration = 'Release', [string]$Sdk = 'B:\dotnet\dotnet.exe')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& $Sdk build (Join-Path $root 'Orbit.sln') -c $Configuration -m:1 -nodeReuse:false
if ($LASTEXITCODE -ne 0) { throw "Orbit build failed ($LASTEXITCODE)." }
