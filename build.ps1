<#
.SYNOPSIS
  Builds a LocalExile mod of this repository for Waypoint: out\<id>\ (install it with "Install from folder") and
  out\<id>-<version>.zip.

.DESCRIPTION
  Stages what goes into Mods\Binaries\<id>\: mod.json, settings.json and icon.png when present, the shared scripts
  (mods\<id>\*.cs) and server scripts (mods\<id>\Server\*.cs, flattened), the folder nativeClient.payloadDir names, and,
  when mods\<id>\Client\ has a project, the client DLL it builds (nativeClient.assembly). mods\<id>\ itself cannot be
  installed when it has a Client\ project: Waypoint would take the client source for client files.

  The client project finds LocalExile.Client.Sdk.dll in the LocalExile folder beside "My Mods", or pass -LocalExile.
  Needs the .NET 10 SDK for a client half. Works in Windows PowerShell 5.1 and PowerShell 7.

.EXAMPLE
  .\build.ps1
.EXAMPLE
  .\build.ps1 -Id mymod -LocalExile D:\Games\LocalExile\LocalExile
#>
param([string]$Id, [string]$LocalExile, [string]$Client324)
$ErrorActionPreference = 'Stop'

# Raider Ascendancy: generate what the package carries before staging it.
#  - client-tables\raider.json, the server's edits, from RaiderData.cs (tools\RaiderEdits; no game data).
#  - client-assets\, the tree background, from the user's own client (tools\RaiderArt; game art: never commit it).
#    -Client324 <3.24 client folder or Content.ggpk> takes the 3.24 textures themselves instead.
$installRoot = if ($LocalExile) { (Resolve-Path -LiteralPath $LocalExile).Path } else { Join-Path $PSScriptRoot '..\..\LocalExile' }
if (-not (Test-Path (Join-Path $installRoot 'Client'))) { throw "No LocalExile at $installRoot (pass -LocalExile)." }
$raider = Join-Path $PSScriptRoot 'mods\raiderascendancy'
& dotnet run --project (Join-Path $PSScriptRoot 'tools\RaiderEdits') -c Release -- (Join-Path $raider 'client-tables\raider.json')
if ($LASTEXITCODE -ne 0) { throw "tools\RaiderEdits failed (exit $LASTEXITCODE)." }
$assets = Join-Path $raider 'client-assets'
if (Test-Path $assets) { Remove-Item -Recurse -Force $assets }
$node = Join-Path $installRoot 'Tools\node'
$env:PATH = "$node;$env:PATH"   # LECE's asset pipeline decompresses the bundles with node
$artArgs = @('--client', (Join-Path $installRoot 'Client'), '--out', $assets, '--cache', (Join-Path $PSScriptRoot 'tools\RaiderArt\cache'))
if ($Client324) { $artArgs += @('--client324', (Resolve-Path -LiteralPath $Client324).Path) }
& dotnet run --project (Join-Path $PSScriptRoot 'tools\RaiderArt') -c Release -- @artArgs
if ($LASTEXITCODE -ne 0) { throw "tools\RaiderArt failed (exit $LASTEXITCODE)." }

$mods = Join-Path $PSScriptRoot 'mods'
if (-not $Id) {
    $found = @(Get-ChildItem -LiteralPath $mods -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'mod.json') })
    if ($found.Count -ne 1) { throw "Found $($found.Count) mods under $mods; pass -Id." }
    $Id = $found[0].Name
}
$m = Join-Path $mods $Id
$manifest = Get-Content -Raw (Join-Path $m 'mod.json') | ConvertFrom-Json
if ($manifest.id -ne $Id) { throw "mod.json's id '$($manifest.id)' is not its folder's name '$Id'." }
$version = $manifest.version
$out = Join-Path $PSScriptRoot 'out'
$stage = Join-Path $out $Id

if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force $stage | Out-Null

foreach ($name in 'mod.json', 'settings.json', 'icon.png') {
    $p = Join-Path $m $name
    if (Test-Path $p) { Copy-Item $p $stage }
}
# The client table edits the Gateway applies at start (ModClientTables, from the core patch).
$tables = Join-Path $m 'client-tables'
if (Test-Path $tables) { Copy-Item -Recurse $tables (Join-Path $stage 'client-tables') }
$scripts = @(Get-ChildItem -LiteralPath $m -Filter '*.cs' -File)
$serverDir = Join-Path $m 'Server'
if (Test-Path $serverDir) { $scripts += @(Get-ChildItem -LiteralPath $serverDir -Filter '*.cs' -File) }
$names = @{}
foreach ($s in $scripts) {
    if ($names.ContainsKey($s.Name)) { throw "Two scripts are named $($s.Name) (mod root and Server\); rename one." }
    $names[$s.Name] = $true
    Copy-Item $s.FullName $stage
}

$native = $manifest.nativeClient
if ($native -and $native.payloadDir) {
    $payload = Join-Path $m $native.payloadDir
    if (-not (Test-Path $payload)) { throw "nativeClient.payloadDir '$($native.payloadDir)' does not exist (build it first?)." }
    Copy-Item -Recurse $payload (Join-Path $stage $native.payloadDir)
    foreach ($r in @($native.replaces)) {
        if ($r -and -not (Test-Path (Join-Path $payload $r))) { throw "nativeClient.replaces names $r, which is not in $payload." }
    }
}

$clientDir = Join-Path $m 'Client'
$csproj = @()
if (Test-Path $clientDir) { $csproj = @(Get-ChildItem -LiteralPath $clientDir -Filter '*.csproj' -File) }
if ($csproj.Count -gt 1) { throw "More than one project in $clientDir." }
if ($csproj.Count -eq 1) {
    if (-not ($native -and $native.assembly)) { throw "$clientDir has a project but mod.json has no nativeClient.assembly." }
    $build = Join-Path $out "build\$Id.Client\"
    $props = @("-p:ModClientOutput=$build")
    if ($LocalExile) { $props += "-p:LocalExileRoot=$((Resolve-Path -LiteralPath $LocalExile).Path)" }
    & dotnet build $csproj[0].FullName -c Release -v q -nologo @props
    if ($LASTEXITCODE -ne 0) { throw "Building the client half failed (exit $LASTEXITCODE)." }
    $dll = Join-Path $build $native.assembly
    if (-not (Test-Path $dll)) { throw "No ${dll}: the client project found no LocalExile.Client.Sdk.dll (pass -LocalExile), or its AssemblyName differs from nativeClient.assembly." }
    Copy-Item $dll $stage
}

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = Join-Path $out "$Id-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
$archive = [System.IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    Get-ChildItem $stage -Recurse -File | ForEach-Object {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName,
            $_.FullName.Substring($stage.Length + 1).Replace('\', '/'))
    }
} finally { $archive.Dispose() }

Write-Host "Install $stage with Waypoint's 'Install from folder' (or $zip)."
