[CmdletBinding()]
param([string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),[string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'))

$ErrorActionPreference = 'Stop'
$release = Join-Path $InstallDirectory (Get-Content -LiteralPath (Join-Path $InstallDirectory 'active-release.txt') -Raw).Trim()
$ops = Join-Path $release 'ops'
& (Join-Path $ops 'Stop-PharmaCore.ps1') -DataDirectory $DataDirectory -InstallDirectory $InstallDirectory
& (Join-Path $ops 'Start-PharmaCore.ps1') -InstallDirectory $InstallDirectory -DataDirectory $DataDirectory -Background
