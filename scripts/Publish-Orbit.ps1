[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')][string]$Version,
    [string]$Sdk = 'B:\dotnet\dotnet.exe',
    [string]$BuildRoot = 'B:\CUSTOM TOOLS\Orbit builds'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$BuildRoot = [IO.Path]::GetFullPath($BuildRoot)
$artifact = Join-Path $BuildRoot 'Current'
$exe = Join-Path $artifact 'Orbit.App.exe'
$running = Get-CimInstance Win32_Process -Filter "Name='Orbit.App.exe'" |
    Where-Object { $_.ExecutablePath -eq $exe } | Select-Object -First 1
if ($running) { throw 'Exit Orbit from the Current folder before updating it.' }
New-Item -ItemType Directory -Path $artifact -Force -ErrorAction Stop | Out-Null
$cache = Join-Path $BuildRoot '.nuget'
$env:NUGET_PACKAGES = Join-Path $cache 'packages'
$env:NUGET_HTTP_CACHE_PATH = Join-Path $cache 'http'
$env:NUGET_SCRATCH = Join-Path $cache 'scratch'
& $Sdk clean (Join-Path $root 'Orbit.sln') -c Release -m:1 -nodeReuse:false -v:quiet
if ($LASTEXITCODE -ne 0) { throw "Orbit release clean failed ($LASTEXITCODE)." }
& $Sdk publish (Join-Path $root 'src\Orbit.App\Orbit.App.csproj') -c Release -r win-x64 --self-contained true "-p:Version=$Version" -p:DebugType=embedded -o $artifact -m:1 -nodeReuse:false
if ($LASTEXITCODE -ne 0) { throw "Orbit publish failed ($LASTEXITCODE). The latest pointer was preserved." }
foreach ($file in 'Orbit.App.exe','coreclr.dll','PresentationFramework.dll','e_sqlite3.dll','assets\branding\orbit.ico') {
    if (-not (Test-Path -LiteralPath (Join-Path $artifact $file) -PathType Leaf)) { throw "Missing published file: $file" }
}
$appVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $artifact 'Orbit.App.dll')).Version
foreach ($library in 'Actions','Core','Infrastructure','Radial','Windows','Workflows') {
    $path = Join-Path $artifact "Orbit.$library.dll"
    if ([Reflection.AssemblyName]::GetAssemblyName($path).Version -ne $appVersion) {
        throw "Orbit.$library.dll has a different assembly version from the application."
    }
}
$manifest = [ordered]@{
    Version = $Version
    Executable = $exe
    PublishedUtc = [DateTime]::UtcNow.ToString('o')
    Sha256 = (Get-FileHash -LiteralPath $exe).Hash
}
$tmp = Join-Path $BuildRoot ("latest." + [guid]::NewGuid().ToString('N') + '.tmp')
$pointer = Join-Path $BuildRoot 'latest.json'
$manifest | ConvertTo-Json | Set-Content -LiteralPath $tmp -Encoding utf8
if (Test-Path -LiteralPath $pointer) {
    $previous = Join-Path $BuildRoot 'latest.previous.json'
    [IO.File]::Replace($tmp, $pointer, $previous)
}
else { [IO.File]::Move($tmp, $pointer) }
[pscustomobject]$manifest
