<#
.SYNOPSIS
    Builds Going Medieval God Mode, deploys it to your local BepInEx install, and stages the Steam Workshop package.

.DESCRIPTION
    1. Compiles the Release DLL with `dotnet build` (warnings are errors).
    2. Copies the DLL to <GameDir>\BepInEx\plugins\GoingMedievalGodMode\ for immediate testing
       (skipped automatically while the game is running, because the DLL is locked).
    3. Stages a Workshop-ready folder at dist\Workshop\GoingMedievalGodMode\:
         ModInfo.json, Preview.png, Data\ (empty), BepInEx\plugins\GoingMedievalGodMode\GoingMedievalGodMode.dll,
         Install-GodMode-Plugin.ps1 / .cmd, HOW-TO-INSTALL.txt and HOW-TO-INSTALL-CHINESE.txt
    4. Validates the package (ModInfo.json keys, Preview.png size, DLL present) and writes a zip next to it.
    5. Optionally copies the staged package to Documents\Foxy Voxel\Going Medieval\Mods\GoingMedievalGodMode so it can
       be uploaded from the game's own Mods menu.

.EXAMPLE
    .\scripts\build-and-deploy.ps1
.EXAMPLE
    .\scripts\build-and-deploy.ps1 -Author "YourSteamName" -CopyToModsFolder
.EXAMPLE
    .\scripts\build-and-deploy.ps1 -SkipDeploy -GameDir "D:\SteamLibrary\steamapps\common\Going Medieval"
#>
[CmdletBinding()]
param(
    [string]$GameDir,
    [string]$Author = 'YOUR_NAME_HERE',
    [string]$GameVersion,
    # Version shown to players (ModInfo.json). Defaults to the DLL's version; the DLL keeps its own internal version.
    [string]$PublicVersion,
    [switch]$SkipDeploy,
    [switch]$CopyToModsFolder,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$PluginName = 'GoingMedievalGodMode'
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repo = (Resolve-Path (Join-Path $scriptDir '..')).Path
$project = Join-Path $repo "src\$PluginName\$PluginName.csproj"
$dist = Join-Path $repo 'dist'
$stage = Join-Path $dist "Workshop\$PluginName"

function Write-Step([string]$text) { Write-Host "`n==> $text" -ForegroundColor Cyan }
function Write-Ok([string]$text) { Write-Host "    $text" -ForegroundColor Green }
function Write-Warn([string]$text) { Write-Host "    WARNING: $text" -ForegroundColor Yellow }

# ---------------------------------------------------------------------------------------------------------------
Write-Step 'Resolving paths'
if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $props = Join-Path $repo 'Directory.Build.props'
    if (Test-Path $props) {
        $xml = [xml](Get-Content $props -Raw)
        $node = $xml.Project.PropertyGroup | ForEach-Object { $_.GameDir } | Where-Object { $_ } | Select-Object -First 1
        if ($node) { $GameDir = [string]$node }
    }
}
if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Going Medieval'
}
if (-not (Test-Path (Join-Path $GameDir 'Going Medieval.exe'))) {
    throw "Going Medieval not found at '$GameDir'. Pass -GameDir or set GameDir in Directory.Build.props (see Directory.Build.props.example)."
}
if (-not (Test-Path (Join-Path $repo 'Directory.Build.props'))) {
    Write-Warn 'Directory.Build.props not found; creating it from the example with your game path.'
    (Get-Content (Join-Path $repo 'Directory.Build.props.example') -Raw) -replace '<GameDir>.*</GameDir>', "<GameDir>$GameDir</GameDir>" |
        Set-Content (Join-Path $repo 'Directory.Build.props') -Encoding UTF8
}
Write-Ok "Game:    $GameDir"
Write-Ok "Project: $project"

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet -and (Test-Path 'C:\Program Files\dotnet\dotnet.exe')) { $dotnet = 'C:\Program Files\dotnet\dotnet.exe' }
if (-not $dotnet) { throw 'dotnet SDK not found. Install the .NET 8 SDK: winget install Microsoft.DotNet.SDK.8' }

# ---------------------------------------------------------------------------------------------------------------
Write-Step "Building ($Configuration)"
& $dotnet build $project -c $Configuration -nologo -v minimal "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed (exit $LASTEXITCODE)." }
$dll = Join-Path $repo "src\$PluginName\bin\$Configuration\$PluginName.dll"
if (-not (Test-Path $dll)) { throw "Build output not found: $dll" }
$version = [System.Reflection.AssemblyName]::GetAssemblyName($dll).Version
$versionText = '{0}.{1}.{2}' -f $version.Major, $version.Minor, $version.Build
if ([string]::IsNullOrWhiteSpace($PublicVersion)) { $PublicVersion = $versionText }
Write-Ok "Built $PluginName.dll v$versionText ($([math]::Round((Get-Item $dll).Length / 1KB)) KB)"

# ---------------------------------------------------------------------------------------------------------------
if ($SkipDeploy) {
    Write-Step 'Local deploy skipped (-SkipDeploy)'
}
else {
    Write-Step 'Deploying to local BepInEx'
    $bepinexCore = Join-Path $GameDir 'BepInEx\core\BepInEx.dll'
    if (-not (Test-Path $bepinexCore)) {
        Write-Warn 'BepInEx 5 is not installed in the game folder; skipping local deploy.'
    }
    elseif (Get-Process -Name 'Going Medieval' -ErrorAction SilentlyContinue) {
        Write-Warn 'Going Medieval is running (the plugin DLL is locked). Close the game and re-run to deploy.'
    }
    else {
        $pluginDir = Join-Path $GameDir "BepInEx\plugins\$PluginName"
        New-Item -ItemType Directory -Force $pluginDir | Out-Null
        Copy-Item $dll $pluginDir -Force
        Write-Ok "Copied to $pluginDir"
    }
}

# ---------------------------------------------------------------------------------------------------------------
Write-Step 'Staging Steam Workshop package'
if ([string]::IsNullOrWhiteSpace($GameVersion)) {
    # The game's build string lives in globalgamemanagers; fall back to the last verified version.
    $GameVersion = '1.2.30'
    $ggm = Join-Path $GameDir 'Going Medieval_Data\globalgamemanagers'
    if (Test-Path $ggm) {
        $bytes = [System.IO.File]::ReadAllBytes($ggm)
        $text = [System.Text.Encoding]::ASCII.GetString($bytes)
        $match = [regex]::Matches($text, '(?<![\d.])(\d+\.\d+\.\d+)(?![\d.a-z])') | Where-Object { $_.Value -notmatch '^20\d\d\.' } | Select-Object -First 1
        if ($match) { $GameVersion = $match.Value }
    }
}

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$stagePlugin = Join-Path $stage "BepInEx\plugins\$PluginName"
New-Item -ItemType Directory -Force $stagePlugin | Out-Null
New-Item -ItemType Directory -Force (Join-Path $stage 'Data') | Out-Null

Copy-Item $dll $stagePlugin -Force
Copy-Item (Join-Path $repo 'assets\Preview.png') (Join-Path $stage 'Preview.png') -Force
Copy-Item (Join-Path $repo 'packaging\Install-GodMode-Plugin.ps1') $stage -Force
Copy-Item (Join-Path $repo 'packaging\Install-GodMode-Plugin.cmd') $stage -Force
Copy-Item (Join-Path $repo 'packaging\HOW-TO-INSTALL.txt') $stage -Force
Copy-Item (Join-Path $repo 'packaging\HOW-TO-INSTALL-CHINESE.txt') $stage -Force

$modInfo = (Get-Content (Join-Path $repo 'packaging\ModInfo.template.json') -Raw).
    Replace('{{AUTHOR}}', $Author).
    Replace('{{VERSION}}', $PublicVersion).
    Replace('{{GAME_VERSION}}', $GameVersion)
# UTF-8 without BOM: Unity's JsonUtility is strict about leading bytes.
[System.IO.File]::WriteAllText((Join-Path $stage 'ModInfo.json'), $modInfo, (New-Object System.Text.UTF8Encoding($false)))
Write-Ok "Staged at $stage"

# ---------------------------------------------------------------------------------------------------------------
Write-Step 'Validating package'
$problems = @()
$info = Get-Content (Join-Path $stage 'ModInfo.json') -Raw | ConvertFrom-Json
foreach ($key in 'id', 'name', 'description', 'author', 'modVersion', 'gameVersion', 'tags') {
    if (-not ($info.PSObject.Properties.Name -contains $key) -or [string]::IsNullOrWhiteSpace([string]$info.$key)) { $problems += "ModInfo.json is missing '$key'" }
}
if ($info.tags -notcontains 'General') { $problems += "ModInfo.json tags must include 'General'" }
$preview = Get-Item (Join-Path $stage 'Preview.png')
if ($preview.Length -ge 1MB) { $problems += "Preview.png is $($preview.Length) bytes (must be < 1 MB)" }
Add-Type -AssemblyName System.Drawing
$img = [System.Drawing.Image]::FromFile($preview.FullName)
try { if ($img.Width -ne 1280 -or $img.Height -ne 720) { $problems += "Preview.png is $($img.Width)x$($img.Height) (expected 1280x720)" } } finally { $img.Dispose() }
if (-not (Test-Path (Join-Path $stagePlugin "$PluginName.dll"))) { $problems += 'Plugin DLL missing from package' }
if ($problems.Count -gt 0) { $problems | ForEach-Object { Write-Host "    ERROR: $_" -ForegroundColor Red }; throw 'Package validation failed.' }
if ($info.author -eq 'YOUR_NAME_HERE') { Write-Warn "ModInfo.json author is still 'YOUR_NAME_HERE'. Re-run with -Author ""Your Name"" before uploading." }
Write-Ok "ModInfo.json OK (id '$($info.id)', v$($info.modVersion), game $($info.gameVersion))"
Write-Ok ("Preview.png OK ({0:N0} KB, 1280x720)" -f ($preview.Length / 1KB))

$zip = Join-Path $dist "$PluginName-$PublicVersion.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Write-Ok "Zip: $zip"

Write-Host "`n    Package contents:" -ForegroundColor Gray
Get-ChildItem $stage -Recurse | ForEach-Object {
    $rel = $_.FullName.Substring($stage.Length).TrimStart('\')
    if ($_.PSIsContainer) { Write-Host "      $rel\" -ForegroundColor DarkGray } else { Write-Host ("      {0}  ({1:N0} KB)" -f $rel, [math]::Max(1, $_.Length / 1KB)) -ForegroundColor Gray }
}

# ---------------------------------------------------------------------------------------------------------------
if ($CopyToModsFolder) {
    Write-Step 'Copying package to the game''s local Mods folder (for upload from the in-game Mods menu)'
    $mods = Join-Path ([Environment]::GetFolderPath('MyDocuments')) "Foxy Voxel\Going Medieval\Mods\$PluginName"
    if (Test-Path $mods) {
        # Keep WorkshopId.json (written by the game after the first upload) so updates go to the same Workshop item.
        Get-ChildItem $mods -Force | Where-Object { $_.Name -ne 'WorkshopId.json' } | Remove-Item -Recurse -Force
    }
    New-Item -ItemType Directory -Force $mods | Out-Null
    Copy-Item (Join-Path $stage '*') $mods -Recurse -Force
    Write-Ok "Copied to $mods"
}

Write-Host "`nDone." -ForegroundColor Green
