<#
.SYNOPSIS
    Installs (or removes) the Going Medieval God Mode BepInEx plugin from this Steam Workshop folder.

.DESCRIPTION
    Safe helper shipped with the Workshop item. It:
      * finds your Going Medieval install (from this Workshop folder's location, Steam's library list, or -GameDir),
      * checks that BepInEx 5 (x64) is installed,
      * copies BepInEx\plugins\GoingMedievalGodMode\GoingMedievalGodMode.dll into the game folder.
    It never downloads anything, never touches your saves, and only ever writes to
    <Game>\BepInEx\plugins\GoingMedievalGodMode\.

.PARAMETER GameDir
    Optional path to the Going Medieval install folder (the one containing "Going Medieval.exe").

.PARAMETER Uninstall
    Removes <Game>\BepInEx\plugins\GoingMedievalGodMode\ (your settings in BepInEx\config are kept).

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Install-GodMode-Plugin.ps1
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Install-GodMode-Plugin.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Going Medieval"
#>
[CmdletBinding()]
param(
    [string]$GameDir,
    [switch]$Uninstall,
    [switch]$NoPause
)

$ErrorActionPreference = 'Stop'
$PluginName = 'GoingMedievalGodMode'
$GameFolderName = 'Going Medieval'
$BepInExUrl = 'https://github.com/BepInEx/BepInEx/releases (download BepInEx_win_x64_5.4.x.zip)'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

function Write-Info([string]$t) { Write-Host $t }
function Write-Good([string]$t) { Write-Host $t -ForegroundColor Green }
function Write-Bad([string]$t) { Write-Host $t -ForegroundColor Red }
function Exit-Script([int]$code) {
    if (-not $NoPause) { Write-Host ''; Read-Host 'Press Enter to close' | Out-Null }
    exit $code
}

function Test-GameDir([string]$dir) {
    return -not [string]::IsNullOrWhiteSpace($dir) -and (Test-Path (Join-Path $dir 'Going Medieval.exe'))
}

function Find-GameDir {
    # 1) This script lives in <Library>\steamapps\workshop\content\1029780\<id>\ -> <Library>\steamapps\common\Going Medieval
    $probe = $here
    for ($i = 0; $i -lt 5 -and $probe; $i++) {
        if ((Split-Path -Leaf $probe) -eq 'steamapps') {
            $candidate = Join-Path $probe "common\$GameFolderName"
            if (Test-GameDir $candidate) { return $candidate }
        }
        $probe = Split-Path -Parent $probe
    }

    # 2) Steam libraries listed in libraryfolders.vdf
    $steamRoots = @()
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam') {
        try {
            $item = Get-ItemProperty -Path $key -ErrorAction Stop
            foreach ($name in 'SteamPath', 'InstallPath') {
                if ($item.PSObject.Properties.Name -contains $name -and $item.$name) { $steamRoots += ($item.$name -replace '/', '\') }
            }
        }
        catch { }
    }
    $steamRoots += 'C:\Program Files (x86)\Steam'
    $libraries = @()
    foreach ($root in ($steamRoots | Select-Object -Unique)) {
        $libraries += $root
        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libraries += ($m.Groups[1].Value -replace '\\\\', '\')
            }
        }
    }
    foreach ($lib in ($libraries | Select-Object -Unique)) {
        $candidate = Join-Path $lib "steamapps\common\$GameFolderName"
        if (Test-GameDir $candidate) { return $candidate }
    }
    return $null
}

function Get-PeMachine([string]$path) {
    # Returns 'x64', 'x86' or 'unknown' from the PE header.
    try {
        $fs = [System.IO.File]::OpenRead($path)
        try {
            $br = New-Object System.IO.BinaryReader($fs)
            $fs.Seek(0x3C, 'Begin') | Out-Null
            $peOffset = $br.ReadInt32()
            $fs.Seek($peOffset + 4, 'Begin') | Out-Null
            switch ($br.ReadUInt16()) { 0x8664 { 'x64' } 0x014c { 'x86' } default { 'unknown' } }
        }
        finally { $fs.Dispose() }
    }
    catch { 'unknown' }
}

Write-Host '=== Going Medieval God Mode - plugin installer ===' -ForegroundColor Cyan

# --- Locate the game ---------------------------------------------------------------------------------------------
if (-not (Test-GameDir $GameDir)) {
    if ($GameDir) { Write-Bad "No 'Going Medieval.exe' in: $GameDir" }
    $GameDir = Find-GameDir
}
if (-not (Test-GameDir $GameDir)) {
    Write-Bad 'Could not find your Going Medieval installation.'
    Write-Info 'Re-run with:  powershell -ExecutionPolicy Bypass -File Install-GodMode-Plugin.ps1 -GameDir "<path to Going Medieval>"'
    Exit-Script 1
}
Write-Info "Game folder: $GameDir"
$pluginDir = Join-Path $GameDir "BepInEx\plugins\$PluginName"

# --- Uninstall ---------------------------------------------------------------------------------------------------
if ($Uninstall) {
    if (Test-Path $pluginDir) {
        Remove-Item $pluginDir -Recurse -Force
        Write-Good "Removed $pluginDir"
        Write-Info 'Your saves are unaffected. Settings remain in BepInEx\config\goingmedieval.godmode.cfg (safe to delete).'
    }
    else {
        Write-Info 'The plugin is not installed; nothing to remove.'
    }
    Exit-Script 0
}

# --- Check BepInEx 5 x64 ------------------------------------------------------------------------------------------
$core = Join-Path $GameDir 'BepInEx\core\BepInEx.dll'
$loader = Join-Path $GameDir 'winhttp.dll'
if (Test-Path (Join-Path $GameDir 'BepInEx\core\BepInEx.Core.dll')) {
    Write-Bad 'BepInEx 6 detected. This plugin requires BepInEx 5 (x64). Remove BepInEx 6 and install BepInEx 5.4.x x64.'
    Write-Info "Download: $BepInExUrl"
    Exit-Script 1
}
if (-not (Test-Path $core) -or -not (Test-Path $loader)) {
    Write-Bad 'BepInEx 5 (x64) is not installed in the game folder.'
    Write-Info 'Install it first:'
    Write-Info "  1. Download $BepInExUrl"
    Write-Info "  2. Extract the zip's contents directly into: $GameDir"
    Write-Info '     (winhttp.dll and the BepInEx folder must sit next to "Going Medieval.exe")'
    Write-Info '  3. Start the game once and quit, then run this installer again.'
    Exit-Script 1
}
$coreVersion = (Get-Item $core).VersionInfo.FileVersion
if (-not $coreVersion -or -not $coreVersion.StartsWith('5.')) {
    Write-Bad "Unsupported BepInEx version '$coreVersion'. This plugin requires BepInEx 5.4.x (x64)."
    Exit-Script 1
}
$arch = Get-PeMachine $loader
if ($arch -eq 'x86') {
    Write-Bad 'The installed BepInEx is the 32-bit (x86) build. Going Medieval is 64-bit: install BepInEx_win_x64_5.4.x instead.'
    Exit-Script 1
}
Write-Good "BepInEx $coreVersion ($arch) found."

# --- Copy the plugin ---------------------------------------------------------------------------------------------
$source = Join-Path $here "BepInEx\plugins\$PluginName\$PluginName.dll"
if (-not (Test-Path $source)) {
    Write-Bad "Plugin file not found next to this script: $source"
    Write-Info 'Make sure you run this from the God Mode Workshop folder (re-subscribe or verify the item if files are missing).'
    Exit-Script 1
}
if (Get-Process -Name 'Going Medieval' -ErrorAction SilentlyContinue) {
    Write-Bad 'Going Medieval is running. Close the game, then run this installer again.'
    Exit-Script 1
}
New-Item -ItemType Directory -Force $pluginDir | Out-Null
Copy-Item $source $pluginDir -Force
$installed = [System.Reflection.AssemblyName]::GetAssemblyName((Join-Path $pluginDir "$PluginName.dll")).Version
Write-Good "Installed God Mode v$($installed.Major).$($installed.Minor).$($installed.Build) to:"
Write-Info "  $pluginDir"
Write-Info ''
Write-Info 'Start the game, load a colony and press F8 (or click the "God Mode" button) to open the window.'
Write-Info 'Options > Game > "God Mode Interface" turns the whole interface on/off. Re-run this installer after Workshop updates.'
Exit-Script 0
