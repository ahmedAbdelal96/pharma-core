[CmdletBinding()]
param(
    [switch]$Disable,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),
    [string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'),
    [Parameter()][string]$BackupDirectory,
    [string]$OffsiteDirectory,
    [ValidateRange(1,3650)][int]$RetentionDays = 30,
    [ValidateRange(0,3650)][int]$OffsiteRetentionDays = 0,
    [ValidateRange(1,30)][int]$MinimumKeepValid = 2,
    [switch]$AllowSameVolumeOffsite,
    [switch]$WakeToRun,
    [ValidatePattern('^([01]\d|2[0-3]):[0-5]\d$')][string]$DailyTime = '02:00',
    [string]$TaskName = 'PharmaCore Daily PostgreSQL Backup',
    [switch]$AllowDisposableTestDatabase,
    [System.Security.SecureString]$BackupConnectionStringSecure
)

$ErrorActionPreference = 'Stop'
$taskName = $TaskName
if ($Disable) { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue; Write-Output 'DAILY_BACKUP=DISABLED'; return }
if (-not $BackupDirectory) { $BackupDirectory = Read-Host 'Protected backup directory (prefer a separate protected disk)' }
$directory = [IO.Path]::GetFullPath($BackupDirectory)
$offsite = $null
if (-not [string]::IsNullOrWhiteSpace($OffsiteDirectory)) { $offsite = [IO.Path]::GetFullPath($OffsiteDirectory) }
$releaseRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$repo = if (Test-Path -LiteralPath (Join-Path $releaseRoot 'release-manifest.json')) { $releaseRoot } else { [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..')) }
if ($directory.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase)) { throw 'Backups cannot be placed in the repository.' }
$dataRoot = [IO.Path]::GetFullPath($DataDirectory)
$installRoot = [IO.Path]::GetFullPath($InstallDirectory)
foreach ($protectedRoot in @($dataRoot, $installRoot)) {
    if ($directory.StartsWith($protectedRoot, [StringComparison]::OrdinalIgnoreCase) -or $protectedRoot.StartsWith($directory, [StringComparison]::OrdinalIgnoreCase)) { throw 'Backup directory must be separate from the PharmaCore data and install directories.' }
}
if ($offsite) {
    if ($offsite.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase)) { throw 'Offsite backups cannot be placed in the repository.' }
    if ($offsite -eq $directory -or $offsite.StartsWith($directory + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or $directory.StartsWith($offsite + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Offsite directory must be separate from the local backup directory.' }
    if (-not $AllowSameVolumeOffsite -and [IO.Path]::GetPathRoot($offsite) -eq [IO.Path]::GetPathRoot($directory)) { throw 'Offsite directory is on the same volume as the local backup; choose another disk/USB/network share, or pass -AllowSameVolumeOffsite only for a rehearsal.' }
} else {
    Write-Warning 'No offsite directory configured: a backup on this PC does not protect against disk failure, theft, or ransomware. Configure -OffsiteDirectory on a separate disk or protected share.'
}
if ([IO.Path]::GetPathRoot($directory) -eq [IO.Path]::GetPathRoot($dataRoot)) {
    Write-Warning 'Backup directory is on the same volume as the PharmaCore data directory; it does not protect against that disk failing.'
}
New-Item -ItemType Directory -Path $directory -Force | Out-Null
if ($offsite) { New-Item -ItemType Directory -Path $offsite -Force | Out-Null }
# Parse/probe via Postgres-Connection.ps1 + psql, not the application's
# Npgsql.dll (its .NET target need not match the PowerShell host runtime).
$connectionHelper = @(
    (Join-Path $PSScriptRoot 'Postgres-Connection.ps1'),
    (Join-Path $PSScriptRoot '..\..\scripts\release\Postgres-Connection.ps1')
) | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not $connectionHelper) { throw 'Postgres-Connection.ps1 helper is missing next to this script.' }
. $connectionHelper
Write-Host 'Using the configured encrypted backup role for this Windows user when available.'
$savedBackupPath = Join-Path $DataDirectory 'backup.connection.dpapi'
$secureInput = if ($BackupConnectionStringSecure) { $BackupConnectionStringSecure } elseif (Test-Path -LiteralPath $savedBackupPath -PathType Leaf) { ConvertTo-SecureString -String ((Get-Content -LiteralPath $savedBackupPath -Raw).Trim()) } else { Read-Host 'PostgreSQL backup connection string (hidden; saved encrypted once)' -AsSecureString }
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureInput)
try { $connectionText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); if (-not $BackupConnectionStringSecure) { $secureInput.Dispose() } }
try {
    $connection = Get-PharmaCorePostgresConnectionInfo $connectionText
    if ($AllowDisposableTestDatabase) {
        if ($connection.Database -notmatch '^pharmacore_test_\w+$' -or $connection.Host -notin @('localhost','127.0.0.1','::1')) { throw 'Disposable backup rehearsal requires a local pharmacore_test_* database.' }
        if ($taskName -notlike 'PharmaCore R6 Test -*') { throw 'Disposable backup rehearsal must use a separate PharmaCore R6 Test task name.' }
    } elseif ($connection.Database -eq 'pharmacore_dev' -or $connection.Database -match '^pharmacore_(test|restore)_') { throw 'Backup target must be the installed operational database, not a development/test/restore database.' }
    $runtimeEncrypted = Get-Content -LiteralPath (Join-Path $DataDirectory 'runtime.connection.dpapi') -Raw
    $runtimeSecure = ConvertTo-SecureString -String $runtimeEncrypted.Trim()
    $runtimePointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($runtimeSecure)
    try { $runtimeText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($runtimePointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($runtimePointer); $runtimeSecure.Dispose() }
    $runtimeDb = (Get-PharmaCorePostgresConnectionInfo $runtimeText).Database
    if ($runtimeDb -ne $connection.Database) { throw 'Backup connection database does not match the configured runtime database.' }
    if ((Invoke-PharmaCorePsqlScalar $connection $connection.Database 'select current_database()') -ne $connection.Database) { throw 'Backup connection database identity did not match its configured target.' }
    $connectionSecure = ConvertTo-SecureString -String $connectionText -AsPlainText -Force
    try { $encrypted = ConvertFrom-SecureString -SecureString $connectionSecure }
    finally { $connectionSecure.Dispose() }
    Set-Content -LiteralPath (Join-Path $DataDirectory 'backup.connection.dpapi') -Value $encrypted -Encoding ascii
    $policy = [ordered]@{ BackupDirectory = $directory; OffsiteDirectory = $offsite; RetentionDays = $RetentionDays; OffsiteRetentionDays = $OffsiteRetentionDays; MinimumKeepValid = $MinimumKeepValid; AllowSameVolumeOffsite = [bool]$AllowSameVolumeOffsite; DailyTime = $DailyTime }
    $policy | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $DataDirectory 'backup-policy.json') -Encoding utf8
    $release = Join-Path $InstallDirectory (Get-Content -LiteralPath (Join-Path $InstallDirectory 'active-release.txt') -Raw).Trim()
    $invoke = Join-Path $release 'ops\Invoke-PharmaCoreBackup.ps1'
    $powershell = Join-Path $PSHOME 'pwsh.exe'
    if (-not (Test-Path -LiteralPath $powershell)) { throw 'PowerShell 7 pwsh.exe is required for scheduled backups.' }
    $taskArgs = "-NoProfile -ExecutionPolicy RemoteSigned -WindowStyle Hidden -File `"$invoke`" -InstallDirectory `"$InstallDirectory`" -DataDirectory `"$DataDirectory`""
    $action = New-ScheduledTaskAction -Execute $powershell -Argument $taskArgs -WorkingDirectory $release
    $parts = $DailyTime.Split(':'); $at = [datetime]::Today.AddHours([int]$parts[0]).AddMinutes([int]$parts[1])
    $trigger = New-ScheduledTaskTrigger -Daily -At $at
    $settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable -WakeToRun:$WakeToRun -ExecutionTimeLimit (New-TimeSpan -Hours 2)
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -User ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -RunLevel Limited -Force | Out-Null
    $offsiteText = if ($offsite) { $offsite } else { 'none' }
    Write-Output "DAILY_BACKUP=CONFIGURED task=$taskName database=$($connection.Database) directory=$directory offsite=$offsiteText time=$DailyTime retention_days=$RetentionDays minimum_keep_valid=$MinimumKeepValid secret=DPAPI-user-scope"
} finally { $connectionText = $null; $runtimeText = $null }
