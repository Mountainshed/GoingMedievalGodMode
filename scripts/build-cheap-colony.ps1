<#
.SYNOPSIS
    Builds the data-only "Cheap Colony" Workshop mod (no BepInEx needed: subscribe and play).

.DESCRIPTION
    1. Regenerates the override JSON from your installed game data (cheap-colony\generate.py).
    2. Writes ModInfo.json and Preview.png and validates the package.
    3. Zips it to dist\CheapColony-<version>.zip.
    4. -CopyToModsFolder copies it to Documents\Foxy Voxel\Going Medieval\Mods\CheapColony so you can test it and
       upload it from the game's Mods menu (an existing WorkshopId.json there is kept, so updates reuse the item).

.EXAMPLE
    .\scripts\build-cheap-colony.ps1 -CopyToModsFolder
#>
[CmdletBinding()]
param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Going Medieval',
    [string]$Author = 'Tarkan Rider',
    [string]$Version = '1.0.0',
    [string]$GameVersion = '1.2.20',
    [switch]$CopyToModsFolder
)

$ErrorActionPreference = 'Stop'
$ModFolder = 'CheapColony'
$repo = (Resolve-Path (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..')).Path
$stage = Join-Path $repo "dist\Workshop\$ModFolder"

Write-Host '==> Generating data overrides' -ForegroundColor Cyan
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$python = (Get-Command python -ErrorAction SilentlyContinue).Source
if (-not $python) { throw 'Python 3 is required to generate the data files (winget install Python.Python.3.12).' }
& $python (Join-Path $repo 'cheap-colony\generate.py') --game-dir $GameDir --out (Join-Path $stage 'Data\Models')
if ($LASTEXITCODE -ne 0) { throw 'Data generation failed.' }

Write-Host '==> Writing ModInfo.json and Preview.png' -ForegroundColor Cyan
$modInfo = [ordered]@{
    id          = 'godmode.cheap_colony'
    name        = 'Ultra-Cheap Colony (no BepInEx Install Needed)'
    description = 'A lite, data-only version of God Mode (BepInEx plugin). Every building costs 1 of each material and builds almost instantly, research needs 1 book, workbench jobs finish fast, and crops and trees grow in hours (ripe crops and mature trees last as long as normal). Subscribe and enable it in the Mods menu, no BepInEx needed. Also removes the daily XP cap. Disable it any time to return to normal costs.'
    author      = $Author
    modVersion  = $Version
    gameVersion = $GameVersion
    tags        = @('General')
}
$json = $modInfo | ConvertTo-Json -Depth 3
[System.IO.File]::WriteAllText((Join-Path $stage 'ModInfo.json'), $json, (New-Object System.Text.UTF8Encoding($false)))
Copy-Item (Join-Path $repo 'assets\CheapColony-Preview.png') (Join-Path $stage 'Preview.png') -Force

Write-Host '==> Validating' -ForegroundColor Cyan
$info = Get-Content (Join-Path $stage 'ModInfo.json') -Raw | ConvertFrom-Json
foreach ($key in 'id', 'name', 'description', 'author', 'modVersion', 'gameVersion', 'tags') {
    if ([string]::IsNullOrWhiteSpace([string]$info.$key)) { throw "ModInfo.json missing '$key'" }
}
if ((Get-Item (Join-Path $stage 'Preview.png')).Length -ge 1MB) { throw 'Preview.png must be < 1 MB' }
foreach ($f in Get-ChildItem (Join-Path $stage 'Data\Models') -Filter *.json) {
    $null = Get-Content $f.FullName -Raw | ConvertFrom-Json   # throws on invalid JSON
    Write-Host ("    {0,-30} OK" -f $f.Name) -ForegroundColor Green
}
if (Get-ChildItem $stage -Recurse -File | Where-Object { $_.Extension -in '.dll', '.ps1', '.cmd' }) { throw 'Data-only package must not contain code or scripts.' }

$zip = Join-Path $repo "dist\$ModFolder-$Version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Write-Host "    Zip: $zip" -ForegroundColor Green

if ($CopyToModsFolder) {
    Write-Host '==> Copying to the game''s Mods folder' -ForegroundColor Cyan
    $mods = Join-Path ([Environment]::GetFolderPath('MyDocuments')) "Foxy Voxel\Going Medieval\Mods\$ModFolder"
    if (Test-Path $mods) { Get-ChildItem $mods -Force | Where-Object { $_.Name -ne 'WorkshopId.json' } | Remove-Item -Recurse -Force }
    New-Item -ItemType Directory -Force $mods | Out-Null
    Copy-Item (Join-Path $stage '*') $mods -Recurse -Force
    Write-Host "    Copied to $mods" -ForegroundColor Green
}
Write-Host 'Done.' -ForegroundColor Green
