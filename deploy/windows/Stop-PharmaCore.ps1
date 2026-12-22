[CmdletBinding()]
param([string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'),[string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),[ValidateRange(5,120)][int]$TimeoutSeconds = 30)

$ErrorActionPreference = 'Stop'
$pidFile = Join-Path ([IO.Path]::GetFullPath($DataDirectory)) 'api.pid'
if (-not (Test-Path -LiteralPath $pidFile)) { Write-Output 'PHARMACORE_STOP=ALREADY_STOPPED'; return }
$processId = 0
if (-not [int]::TryParse((Get-Content -LiteralPath $pidFile -Raw).Trim(), [ref]$processId)) { throw 'Stored PharmaCore PID is invalid; inspect the process before removing it.' }
$process = Get-Process -Id $processId -ErrorAction SilentlyContinue
if (-not $process) { Remove-Item -LiteralPath $pidFile -Force; Write-Output 'PHARMACORE_STOP=STALE_PID_REMOVED'; return }
$expectedRoot = Join-Path ([IO.Path]::GetFullPath($InstallDirectory)) 'releases'
if (-not $process.Path -or -not $process.Path.StartsWith([IO.Path]::GetFullPath($expectedRoot), [StringComparison]::OrdinalIgnoreCase)) { throw 'PID belongs to a process outside the installed PharmaCore releases. Refusing to stop it.' }
Stop-Process -Id $processId
try { Wait-Process -Id $processId -Timeout $TimeoutSeconds -ErrorAction Stop }
catch { if (Get-Process -Id $processId -ErrorAction SilentlyContinue) { throw 'PharmaCore did not stop gracefully within the timeout.' } }
Remove-Item -LiteralPath $pidFile -Force
Write-Output "PHARMACORE_STOP=PASS pid=$processId"
