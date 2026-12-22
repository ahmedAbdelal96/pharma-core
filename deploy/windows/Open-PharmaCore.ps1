[CmdletBinding()]
param([string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),[string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'))

$ErrorActionPreference = 'Stop'
$active = (Get-Content -LiteralPath (Join-Path $InstallDirectory 'active-release.txt') -Raw).Trim()
$release = Join-Path $InstallDirectory $active
& (Join-Path $release 'ops\Start-PharmaCore.ps1') -InstallDirectory $InstallDirectory -DataDirectory $DataDirectory -Background
$settings = Get-Content -LiteralPath (Join-Path $DataDirectory 'runtime-settings.json') -Raw | ConvertFrom-Json
Start-Process ([string]$settings.Origin)
