[CmdletBinding()]
param(
    [switch]$Disable,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),
    [string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'),
    [Parameter()][string]$BackupDirectory,
    [ValidateRange(1,3650)][int]$RetentionDays = 30,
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
$releaseRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$repo = if (Test-Path -LiteralPath (Join-Path $releaseRoot 'release-manifest.json')) { $releaseRoot } else { [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..')) }
if ($directory.StartsWith($repo, [StringComparison]::OrdinalIgnoreCase)) { throw 'Backups cannot be placed in the repository.' }
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$npgsql = Join-Path (Split-Path -Parent $PSScriptRoot) 'api\Npgsql.dll'
Add-Type -Path $npgsql
Write-Host 'Using the configured encrypted backup role for this Windows user when available.'
$savedBackupPath = Join-Path $DataDirectory 'backup.connection.dpapi'
$secureInput = if ($BackupConnectionStringSecure) { $BackupConnectionStringSecure } elseif (Test-Path -LiteralPath $savedBackupPath -PathType Leaf) { ConvertTo-SecureString -String ((Get-Content -LiteralPath $savedBackupPath -Raw).Trim()) } else { Read-Host 'PostgreSQL backup connection string (hidden; saved encrypted once)' -AsSecureString }
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureInput)
try { $connectionText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); if (-not $BackupConnectionStringSecure) { $secureInput.Dispose() } }
try {
    $connection = [Npgsql.NpgsqlConnectionStringBuilder]::new($connectionText)
    if ([string]::IsNullOrWhiteSpace($connection.Database)) { throw 'Backup target must identify one database.' }
    if ($AllowDisposableTestDatabase) {
        if ($connection.Database -notmatch '^pharmacore_test_\w+$' -or $connection.Host -notin @('localhost','127.0.0.1','::1')) { throw 'Disposable backup rehearsal requires a local pharmacore_test_* database.' }
        if ($taskName -notlike 'PharmaCore R6 Test -*') { throw 'Disposable backup rehearsal must use a separate PharmaCore R6 Test task name.' }
    } elseif ($connection.Database -eq 'pharmacore_dev' -or $connection.Database -match '^pharmacore_(test|restore)_') { throw 'Backup target must be the installed operational database, not a development/test/restore database.' }
    $runtimeEncrypted = Get-Content -LiteralPath (Join-Path $DataDirectory 'runtime.connection.dpapi') -Raw
    $runtimeSecure = ConvertTo-SecureString -String $runtimeEncrypted.Trim()
    $runtimePointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($runtimeSecure)
    try { $runtimeText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($runtimePointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($runtimePointer); $runtimeSecure.Dispose() }
    $runtimeDb = [Npgsql.NpgsqlConnectionStringBuilder]::new($runtimeText).Database
    if ($runtimeDb -ne $connection.Database) { throw 'Backup connection database does not match the configured runtime database.' }
    $probe = [Npgsql.NpgsqlConnection]::new($connection.ConnectionString)
    $probe.Open()
    try {
        $identityCommand = $probe.CreateCommand(); $identityCommand.CommandText = 'select current_database()'
        if ([string]$identityCommand.ExecuteScalar() -ne $connection.Database) { throw 'Backup connection database identity did not match its configured target.' }
    } finally { $probe.Dispose() }
    $connectionSecure = ConvertTo-SecureString -String $connectionText -AsPlainText -Force
    try { $encrypted = ConvertFrom-SecureString -SecureString $connectionSecure }
    finally { $connectionSecure.Dispose() }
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
    Write-Output "DAILY_BACKUP=CONFIGURED task=$taskName database=$($connection.Database) directory=$directory time=$DailyTime retention_days=$RetentionDays secret=DPAPI-user-scope"
} finally { $connectionText = $null; $runtimeText = $null }
