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

.PARAMETER Language
    Language of the messages. Chinese on a Chinese Windows, otherwise English. Pass zh or en to choose.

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
    [string]$Language = (Get-UICulture).Name,
    [switch]$Uninstall,
    [switch]$NoPause
)

$ErrorActionPreference = 'Stop'
$PluginName = 'GoingMedievalGodMode'
$GameFolderName = 'Going Medieval'
$BepInExUrl = 'https://github.com/BepInEx/BepInEx/releases (download BepInEx_win_x64_5.4.x.zip)'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

$chinese = $Language -like 'zh*'
function Tx([string]$english, [string]$zh) { if ($chinese) { $zh } else { $english } }
function Write-Info([string]$t) { Write-Host $t }
function Write-Good([string]$t) { Write-Host $t -ForegroundColor Green }
function Write-Bad([string]$t) { Write-Host $t -ForegroundColor Red }
function Exit-Script([int]$code) {
    if (-not $NoPause) { Write-Host ''; Read-Host (Tx 'Press Enter to close' '按回车键关闭') | Out-Null }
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

Write-Host (Tx '=== Going Medieval God Mode - plugin installer ===' '=== Going Medieval 上帝模式 - 插件安装程序 ===') -ForegroundColor Cyan

# --- Locate the game ---------------------------------------------------------------------------------------------
if (-not (Test-GameDir $GameDir)) {
    if ($GameDir) { Write-Bad (Tx "No 'Going Medieval.exe' in: $GameDir" "此处没有 'Going Medieval.exe'：$GameDir") }
    $GameDir = Find-GameDir
}
if (-not (Test-GameDir $GameDir)) {
    Write-Bad (Tx 'Could not find your Going Medieval installation.' '找不到 Going Medieval 的安装位置。')
    Write-Info (Tx 'Re-run with:  powershell -ExecutionPolicy Bypass -File Install-GodMode-Plugin.ps1 -GameDir "<path to Going Medieval>"' '请这样重新运行：  powershell -ExecutionPolicy Bypass -File Install-GodMode-Plugin.ps1 -GameDir "<Going Medieval 文件夹路径>"')
    Exit-Script 1
}
Write-Info (Tx "Game folder: $GameDir" "游戏文件夹：$GameDir")
$pluginDir = Join-Path $GameDir "BepInEx\plugins\$PluginName"

# --- Uninstall ---------------------------------------------------------------------------------------------------
if ($Uninstall) {
    if (Test-Path $pluginDir) {
        Remove-Item $pluginDir -Recurse -Force
        Write-Good (Tx "Removed $pluginDir" "已移除 $pluginDir")
        Write-Info (Tx 'Your saves are unaffected. Settings remain in BepInEx\config\goingmedieval.godmode.cfg (safe to delete).' '存档不受影响。设置仍保留在 BepInEx\config\goingmedieval.godmode.cfg 中（可以安全删除）。')
    }
    else {
        Write-Info (Tx 'The plugin is not installed; nothing to remove.' '插件未安装，无需移除。')
    }
    Exit-Script 0
}

# --- Check BepInEx 5 x64 ------------------------------------------------------------------------------------------
$core = Join-Path $GameDir 'BepInEx\core\BepInEx.dll'
$loader = Join-Path $GameDir 'winhttp.dll'
if (Test-Path (Join-Path $GameDir 'BepInEx\core\BepInEx.Core.dll')) {
    Write-Bad (Tx 'BepInEx 6 detected. This plugin requires BepInEx 5 (x64). Remove BepInEx 6 and install BepInEx 5.4.x x64.' '检测到 BepInEx 6。本插件需要 BepInEx 5 (x64)。请移除 BepInEx 6，并安装 BepInEx 5.4.x x64。')
    Write-Info (Tx "Download: $BepInExUrl" "下载地址：$BepInExUrl")
    Exit-Script 1
}
if (-not (Test-Path $core) -or -not (Test-Path $loader)) {
    Write-Bad (Tx 'BepInEx 5 (x64) is not installed in the game folder.' '游戏文件夹中没有安装 BepInEx 5 (x64)。')
    Write-Info (Tx 'Install it first:' '请先安装：')
    Write-Info (Tx "  1. Download $BepInExUrl" "  1. 下载 $BepInExUrl")
    Write-Info (Tx "  2. Extract the zip's contents directly into: $GameDir" "  2. 将压缩包内的全部内容直接解压到：$GameDir")
    Write-Info (Tx '     (winhttp.dll and the BepInEx folder must sit next to "Going Medieval.exe")' '     （winhttp.dll 和 BepInEx 文件夹必须与 "Going Medieval.exe" 放在一起）')
    Write-Info (Tx '  3. Start the game once and quit, then run this installer again.' '  3. 启动一次游戏并退出，然后重新运行本安装程序。')
    Exit-Script 1
}
$coreVersion = (Get-Item $core).VersionInfo.FileVersion
if (-not $coreVersion -or -not $coreVersion.StartsWith('5.')) {
    Write-Bad (Tx "Unsupported BepInEx version '$coreVersion'. This plugin requires BepInEx 5.4.x (x64)." "不支持的 BepInEx 版本「$coreVersion」。本插件需要 BepInEx 5.4.x (x64)。")
    Exit-Script 1
}
$arch = Get-PeMachine $loader
if ($arch -eq 'x86') {
    Write-Bad (Tx 'The installed BepInEx is the 32-bit (x86) build. Going Medieval is 64-bit: install BepInEx_win_x64_5.4.x instead.' '当前安装的是 32 位 (x86) 的 BepInEx。Going Medieval 是 64 位游戏，请改为安装 BepInEx_win_x64_5.4.x。')
    Exit-Script 1
}
Write-Good (Tx "BepInEx $coreVersion ($arch) found." "已找到 BepInEx $coreVersion ($arch)。")

# --- Copy the plugin ---------------------------------------------------------------------------------------------
$source = Join-Path $here "BepInEx\plugins\$PluginName\$PluginName.dll"
if (-not (Test-Path $source)) {
    Write-Bad (Tx "Plugin file not found next to this script: $source" "在本脚本旁找不到插件文件：$source")
    Write-Info (Tx 'Make sure you run this from the God Mode Workshop folder (re-subscribe or verify the item if files are missing).' '请确认是在上帝模式的创意工坊文件夹中运行（如果缺少文件，请重新订阅）。')
    Exit-Script 1
}
if (Get-Process -Name 'Going Medieval' -ErrorAction SilentlyContinue) {
    Write-Bad (Tx 'Going Medieval is running. Close the game, then run this installer again.' 'Going Medieval 正在运行。请关闭游戏，然后重新运行本安装程序。')
    Exit-Script 1
}
New-Item -ItemType Directory -Force $pluginDir | Out-Null
Copy-Item $source $pluginDir -Force
$installed = [System.Reflection.AssemblyName]::GetAssemblyName((Join-Path $pluginDir "$PluginName.dll")).Version
Write-Good (Tx "Installed God Mode v$($installed.Major).$($installed.Minor).$($installed.Build) to:" "已安装上帝模式 v$($installed.Major).$($installed.Minor).$($installed.Build)，位置：")
Write-Info "  $pluginDir"
Write-Info ''
Write-Info (Tx 'Start the game, load a colony and press F8 (or click the "God Mode" button) to open the window.' '启动游戏并载入定居点，按 F8 键（或点击「上帝模式」按钮）打开窗口。')
Write-Info (Tx 'Options > Game > "God Mode Interface" turns the whole interface on/off. Re-run this installer after Workshop updates.' '「选项 > 游戏 > 上帝模式界面」可开启或关闭整个界面。创意工坊更新后，请重新运行本安装程序。')
Exit-Script 0
