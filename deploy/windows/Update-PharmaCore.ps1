[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReleaseDirectory,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),
    [string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'),
    [string]$BackupDirectory,
    [ValidateRange(1,3650)][int]$RetentionDays = 30,
    [System.Security.SecureString]$BackupConnectionStringSecure,
    [System.Security.SecureString]$MigrationConnectionStringSecure
)

$ErrorActionPreference = 'Stop'
$source = [IO.Path]::GetFullPath($ReleaseDirectory)
$root = [IO.Path]::GetFullPath($InstallDirectory)
$data = [IO.Path]::GetFullPath($DataDirectory)
$manifest = Get-Content -LiteralPath (Join-Path $source 'release-manifest.json') -Raw | ConvertFrom-Json
if ($manifest.Product -ne 'PharmaCore' -or $manifest.SelfContained -ne $true -or [string]$manifest.Commit -notmatch '^[0-9a-f]{40}$') { throw 'Update package manifest is invalid or incompatible.' }
foreach ($file in $manifest.Files) {
    $candidate = [IO.Path]::GetFullPath((Join-Path $source ([string]$file.Path)))
    if (-not $candidate.StartsWith($source + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path -LiteralPath $candidate -PathType Leaf)) { throw "Update package file is missing or escapes the package: $($file.Path)" }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $candidate).Hash -ne [string]$file.Sha256) { throw "Update package hash validation failed for $($file.Path)." }
}
$activeFile = Join-Path $root 'active-release.txt'
if (-not (Test-Path -LiteralPath $activeFile)) { throw 'No installed release was found.' }
$oldRelative = (Get-Content -LiteralPath $activeFile -Raw).Trim()
$oldRelease = [IO.Path]::GetFullPath((Join-Path $root $oldRelative))
$oldHash = ([string](Get-Content -LiteralPath (Join-Path $oldRelease 'release-manifest.json') -Raw | ConvertFrom-Json).Commit)
if ($oldHash -eq [string]$manifest.Commit) { throw 'The requested release is already active.' }
$destination = Join-Path (Join-Path $root 'releases') ([string]$manifest.Commit)
if (Test-Path -LiteralPath $destination) { throw 'The target release directory already exists. Inspect it before retrying.' }
$required = [long](($manifest.Files | Measure-Object -Property Bytes -Sum).Sum * 1.5)
$volume = Get-Volume -DriveLetter ([IO.Path]::GetPathRoot($root).Substring(0,1))
if ($volume.SizeRemaining -lt $required) { throw "Insufficient update space. Required at least $required bytes free." }
# Parse/probe via Postgres-Connection.ps1 + psql, not the application's
# Npgsql.dll (its .NET target need not match the PowerShell host runtime,
# so Add-Type can fail to expose its types on a correctly installed PC).
# Passwords travel only through PGPASSWORD inside the helper, never on a
# command line or in output.
$connectionHelper = @(
    (Join-Path $PSScriptRoot 'Postgres-Connection.ps1'),
    (Join-Path $PSScriptRoot '..\..\scripts\release\Postgres-Connection.ps1')
) | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not $connectionHelper) { throw 'Postgres-Connection.ps1 helper is missing next to this script.' }
. $connectionHelper
$runtimeSecure = ConvertTo-SecureString -String ((Get-Content -LiteralPath (Join-Path $data 'runtime.connection.dpapi') -Raw).Trim())
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($runtimeSecure)
try { $runtimeText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $runtimeSecure.Dispose() }
$runtimeDb = Get-PharmaCorePostgresConnectionInfo $runtimeText

if (-not $BackupDirectory) {
    $policyPath = Join-Path $data 'backup-policy.json'
    if (Test-Path -LiteralPath $policyPath -PathType Leaf) { $BackupDirectory = [string](Get-Content -LiteralPath $policyPath -Raw | ConvertFrom-Json).BackupDirectory }
    if (-not $BackupDirectory) { $BackupDirectory = Join-Path $env:LOCALAPPDATA 'PharmaCore\backups' }
}
function Read-SecureText([System.Security.SecureString]$SecureValue) {
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($SecureValue)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
}
$backupPath = Join-Path $data 'backup.connection.dpapi'
$backupSecure = if ($BackupConnectionStringSecure) { $BackupConnectionStringSecure } elseif (Test-Path -LiteralPath $backupPath -PathType Leaf) { ConvertTo-SecureString -String ((Get-Content -LiteralPath $backupPath -Raw).Trim()) } else { throw 'Backup role is not configured. Run Set-PharmaCoreConfiguration.ps1 once before updating.' }
try { $backupText = Read-SecureText $backupSecure }
finally { if (-not $BackupConnectionStringSecure) { $backupSecure.Dispose() } }
$backupDb = Get-PharmaCorePostgresConnectionInfo $backupText
if ($backupDb.Host -ne $runtimeDb.Host -or $backupDb.Port -ne $runtimeDb.Port -or $backupDb.Database -ne $runtimeDb.Database) { throw 'Backup connection target does not match the installed runtime database.' }
if ((Invoke-PharmaCorePsqlScalar $backupDb $backupDb.Database 'select current_database()') -ne $runtimeDb.Database) { throw 'Backup connection database identity did not match the installed runtime database.' }

$migrationPath = Join-Path $data 'migration.connection.dpapi'
$migrationSecure = if ($MigrationConnectionStringSecure) { $MigrationConnectionStringSecure } elseif (Test-Path -LiteralPath $migrationPath -PathType Leaf) { ConvertTo-SecureString -String ((Get-Content -LiteralPath $migrationPath -Raw).Trim()) } else { throw 'Migration role is not configured. Run Set-PharmaCoreConfiguration.ps1 once before updating.' }
try { $migrationText = Read-SecureText $migrationSecure }
finally { if (-not $MigrationConnectionStringSecure) { $migrationSecure.Dispose() } }
$migrationDb = Get-PharmaCorePostgresConnectionInfo $migrationText
if ($migrationDb.Host -ne $runtimeDb.Host -or $migrationDb.Port -ne $runtimeDb.Port -or $migrationDb.Database -ne $runtimeDb.Database) { throw 'Migration connection target does not match the installed runtime database.' }

$oldEnvironment = $env:PHARMACORE_BACKUP_CONNECTION_STRING
$env:PHARMACORE_BACKUP_CONNECTION_STRING = $backupText
$stopped = $false
$migrationStarted = $false
try {
    $oldOps = Join-Path $oldRelease 'ops'
    & (Join-Path $oldOps 'Stop-PharmaCore.ps1') -InstallDirectory $root -DataDirectory $data
    $stopped = $true
    $backupOutput = & (Join-Path $oldOps 'Backup-Postgres.ps1') -OutputDirectory $BackupDirectory -RetentionDays $RetentionDays
    if (-not ($backupOutput | Where-Object { [string]$_ -like 'BACKUP=PASS *' })) { throw 'Protected pre-update backup did not complete and validate.' }

    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    New-Item -ItemType Directory -Path $destination | Out-Null
    Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $destination -Recurse -Force
    $env:PHARMACORE_MIGRATION_CONNECTION_STRING = $migrationText
    $migrationStarted = $true
    & (Join-Path $destination 'ops\Invoke-Migrations.ps1') -MigrationScriptPath (Join-Path $destination 'ops\PharmaCore.Migrations.sql')

    $pointerFile = Join-Path $root 'active-release.next'
    Set-Content -LiteralPath $pointerFile -Value (Join-Path 'releases' ([string]$manifest.Commit)) -Encoding ascii
    Move-Item -LiteralPath $pointerFile -Destination $activeFile -Force
    & (Join-Path $destination 'ops\Start-PharmaCore.ps1') -InstallDirectory $root -DataDirectory $data -Background
    Write-Output "UPDATE=PASS old_commit=$oldHash new_commit=$($manifest.Commit) database=$($runtimeDb.Database) backup=verified migration=forward_only"
} catch {
    if (-not $stopped) { throw }
    if (-not $migrationStarted) {
        try { & (Join-Path $oldRelease 'ops\Start-PharmaCore.ps1') -InstallDirectory $root -DataDirectory $data -Background } catch { Write-Error -Message 'Update stopped before migration and the prior application could not restart; inspect its logs.' }
    }
    Write-Error -Message 'Update did not complete. Existing and staged releases are preserved. Do not restore or point to an older binary until schema compatibility and the database backup are reviewed.'
    throw
} finally {
    $env:PHARMACORE_BACKUP_CONNECTION_STRING = $oldEnvironment
    $env:PHARMACORE_MIGRATION_CONNECTION_STRING = $null
    $backupText = $null; $migrationText = $null; $runtimeText = $null
}
