@echo off
rem Double-click helper: runs the PowerShell installer from this folder without changing your execution policy.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-GodMode-Plugin.ps1" %*
