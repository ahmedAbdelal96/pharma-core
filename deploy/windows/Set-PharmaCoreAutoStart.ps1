[CmdletBinding()]
param([switch]$Disable,[string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),[string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'))

$ErrorActionPreference = 'Stop'
$taskName = 'PharmaCore Local Application'
if ($Disable) { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue; Write-Output 'AUTOSTART=DISABLED'; return }
$release = Join-Path $InstallDirectory (Get-Content -LiteralPath (Join-Path $InstallDirectory 'active-release.txt') -Raw).Trim()
$start = Join-Path $release 'ops\Start-PharmaCore.ps1'
if (-not (Test-Path -LiteralPath $start)) { throw 'Installed startup script is missing.' }
$powershell = Join-Path $PSHOME 'pwsh.exe'
if (-not (Test-Path -LiteralPath $powershell)) { throw 'PowerShell 7 pwsh.exe is required for the scheduled application startup.' }
$args = "-NoProfile -ExecutionPolicy RemoteSigned -WindowStyle Hidden -File `"$start`" -InstallDirectory `"$InstallDirectory`" -DataDirectory `"$DataDirectory`" -Background"
$action = New-ScheduledTaskAction -Execute $powershell -Argument $args -WorkingDirectory $release
$trigger = New-ScheduledTaskTrigger -AtLogOn -User ([Security.Principal.WindowsIdentity]::GetCurrent().Name)
$settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Hours 0)
Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -User ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -RunLevel Limited -Force | Out-Null
Write-Output "AUTOSTART=ENABLED task=$taskName user=$([Security.Principal.WindowsIdentity]::GetCurrent().Name)"
