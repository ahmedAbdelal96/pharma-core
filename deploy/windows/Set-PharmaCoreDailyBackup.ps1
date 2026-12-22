[CmdletBinding()]
param(
    [switch]$Disable,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),
    [string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'),
    [Parameter()][string]$BackupDirectory,
    [ValidateRange(1,3650)][int]$RetentionDays = 30,
    [ValidatePattern('^([01]\d|2[0-3]):[0-5]\d$')][string]$DailyTime = '02:00'
)

$ErrorActionPreference = 'Stop'
$taskName = 'PharmaCore Daily PostgreSQL Backup'
if ($Disable) { Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue; Write-Output 'DAILY_BACKUP=DISABLED'; return }
if (-not $BackupDirectory) { $BackupDirectory = Read-Host 'Protected backup directory (prefer a separate protected disk)' }
$directory = [IO.Path]::GetFullPath($BackupDirectory)
$releaseRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$repo = if (Test-Path -LiteralPath (Join-Path $releaseRoot 'release-manifest.json')) { $releaseRoot } else { [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..')) }
if ($directory.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase)) { throw 'Backups cannot be placed in the repository.' }
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$npgsql = Join-Path (Split-Path -Parent $PSScriptRoot) 'api\Npgsql.dll'
Add-Type -Path $npgsql
Write-Host 'Paste the dedicated PostgreSQL backup connection string. Input is hidden and saved encrypted for this Windows user.'
$secureInput = Read-Host 'PostgreSQL backup connection string' -AsSecureString
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureInput)
try { $connectionText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secureInput.Dispose() }
try {
    $connection = [Npgsql.NpgsqlConnectionStringBuilder]::new($connectionText)
    if ([string]::IsNullOrWhiteSpace($connection.Database) -or $connection.Database -eq 'pharmacore_dev' -or $connection.Database -match '^pharmacore_(test|restore)_') { throw 'Backup target must be the installed operational database, not a development/test/restore database.' }
    $runtimeEncrypted = Get-Content -LiteralPath (Join-Path $DataDirectory 'runtime.connection.dpapi') -Raw
    $runtimeSecure = ConvertTo-SecureString -String $runtimeEncrypted.Trim()
    $runtimePointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($runtimeSecure)
    try { $runtimeText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($runtimePointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($runtimePointer); $runtimeSecure.Dispose() }
    $runtimeDb = [Npgsql.NpgsqlConnectionStringBuilder]::new($runtimeText).Database
    if ($runtimeDb -ne $connection.Database) { throw 'Backup connection database does not match the configured runtime database.' }
    $encrypted = ConvertFrom-SecureString -SecureString (ConvertTo-SecureString -String $connectionText -AsPlainText -Force)
    Set-Content -LiteralPath (Join-Path $DataDirectory 'backup.connection.dpapi') -Value $encrypted -Encoding ascii
    $policy = [ordered]@{ BackupDirectory = $directory; RetentionDays = $RetentionDays; DailyTime = $DailyTime }
    $policy | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $DataDirectory 'backup-policy.json') -Encoding utf8
    $release = Join-Path $InstallDirectory (Get-Content -LiteralPath (Join-Path $InstallDirectory 'active-release.txt') -Raw).Trim()
    $invoke = Join-Path $release 'ops\Invoke-PharmaCoreBackup.ps1'
    $powershell = Join-Path $PSHOME 'pwsh.exe'
    if (-not (Test-Path -LiteralPath $powershell)) { throw 'PowerShell 7 pwsh.exe is required for scheduled backups.' }
    $taskArgs = "-NoProfile -ExecutionPolicy RemoteSigned -WindowStyle Hidden -File `"$invoke`" -InstallDirectory `"$InstallDirectory`" -DataDirectory `"$DataDirectory`""
    $action = New-ScheduledTaskAction -Execute $powershell -Argument $taskArgs -WorkingDirectory $release
    $parts = $DailyTime.Split(':'); $at = [datetime]::Today.AddHours([int]$parts[0]).AddMinutes([int]$parts[1])
    $trigger = New-ScheduledTaskTrigger -Daily -At $at
    $settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Hours 2)
    Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -User ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -RunLevel Limited -Force | Out-Null
    Write-Output "DAILY_BACKUP=CONFIGURED database=$($connection.Database) directory=$directory time=$DailyTime retention_days=$RetentionDays secret=DPAPI-user-scope"
} finally { $connectionText = $null; $runtimeText = $null }
