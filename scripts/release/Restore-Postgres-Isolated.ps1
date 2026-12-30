[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$BackupPath,
    [Parameter(Mandatory)][ValidatePattern('^(pharmacore_restore_|pharmacore_test_)\w+$')][string]$TargetDatabase,
    [string]$NpgsqlPath, # deprecated, ignored: kept so existing callers do not break
    [string]$ExpectedSha256,
    [switch]$AllowUnverifiedChecksum,
    [switch]$AllowRemoteRestoreTarget
)

# Restores a PharmaCore backup into a NEW isolated database only.
#
# Fail-closed contract:
# - The archive checksum must verify against -ExpectedSha256 and/or its
#   "<archive>.sha256" sidecar. A present sidecar must always match. With
#   neither, the restore refuses unless -AllowUnverifiedChecksum is given
#   explicitly (legacy archives), and that fact is printed in the result.
# - The archive TOC must contain the PharmaCore schema markers
#   (__EFMigrationsHistory, user_accounts) before any database is created,
#   so an empty or foreign dump can never produce a false RESTORE=PASS.
# - The target must not exist, must not be the configured source database,
#   and by default must be on a local PostgreSQL server. Restoring onto a
#   remote (possibly production) server requires -AllowRemoteRestoreTarget.
# - After pg_restore, the target is verified over a real connection:
#   current_database() identity, migration history rows, and core identity
#   tables. A verification failure is a failure; the isolated target is
#   retained for diagnosis and is never overwritten by a retry.

$ErrorActionPreference = 'Stop'
if (Get-Variable -Name PSNativeCommandUseErrorActionPreference -ErrorAction SilentlyContinue) {
    $PSNativeCommandUseErrorActionPreference = $false
}
if ([string]::IsNullOrWhiteSpace($env:PHARMACORE_RESTORE_CONNECTION_STRING)) { throw 'RESTORE_CONNECTION_MISSING' }
$connectionHelper = Join-Path $PSScriptRoot 'Postgres-Connection.ps1'
if (-not (Test-Path -LiteralPath $connectionHelper -PathType Leaf)) { throw 'POSTGRES_CONNECTION_HELPER_MISSING' }
. $connectionHelper
$source = Get-PharmaCorePostgresConnectionInfo $env:PHARMACORE_RESTORE_CONNECTION_STRING
if ($TargetDatabase -eq $source.Database) { throw 'RESTORE_TARGET_IS_SOURCE' }
if (-not $AllowRemoteRestoreTarget -and $source.Host -notin @('localhost', '127.0.0.1', '::1')) { throw 'RESTORE_TARGET_NOT_LOCAL' }

$archive = [IO.Path]::GetFullPath($BackupPath)
if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) { throw 'BACKUP_FILE_MISSING' }
if ((Get-Item -LiteralPath $archive).Length -eq 0) { throw 'BACKUP_EMPTY' }
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash
$checksumSource = 'none'
if (-not [string]::IsNullOrWhiteSpace($ExpectedSha256)) {
    if ($ExpectedSha256.Trim().ToUpperInvariant() -ne $hash) { throw 'BACKUP_CHECKSUM_MISMATCH' }
    $checksumSource = 'expected'
}
$sidecar = "$archive.sha256"
if (Test-Path -LiteralPath $sidecar -PathType Leaf) {
    $sidecarText = ((Get-Content -LiteralPath $sidecar -Raw) -join '').Trim()
    $match = [regex]::Match($sidecarText, '^[0-9A-Fa-f]{64}')
    if (-not $match.Success -or $match.Value.ToUpperInvariant() -ne $hash) { throw 'BACKUP_SIDECAR_CHECKSUM_MISMATCH' }
    $checksumSource = if ($checksumSource -eq 'expected') { 'expected+sidecar' } else { 'sidecar' }
}
if ($checksumSource -eq 'none' -and -not $AllowUnverifiedChecksum) { throw 'BACKUP_CHECKSUM_UNVERIFIED' }

$serverVersionNum = Invoke-PharmaCorePsqlScalar $source $source.Database "select current_setting('server_version_num')"
$serverMajor = [int][math]::Floor([int]$serverVersionNum / 10000)
$pgRestore = Get-Command pg_restore -ErrorAction SilentlyContinue
$pgRestorePath = if ($pgRestore) { $pgRestore.Source } else { $null }
if (-not $pgRestorePath) {
    $candidate = "C:\Program Files\PostgreSQL\$serverMajor\bin\pg_restore.exe"
    if (Test-Path -LiteralPath $candidate) { $pgRestorePath = $candidate }
}
if (-not $pgRestorePath) { throw 'TOOL_MISSING_PG_RESTORE' }
$versionText = (& $pgRestorePath --version | Select-Object -First 1)
$versionMatch = [regex]::Match([string]$versionText, '\d+\.\d+')
if (-not $versionMatch.Success -or [int]($versionMatch.Value.Split('.')[0]) -ne $serverMajor) { throw 'TOOL_VERSION_MISMATCH_PG_RESTORE' }
$toc = & $pgRestorePath --list $archive 2>$null
if ($LASTEXITCODE -ne 0) { throw 'BACKUP_ARCHIVE_UNREADABLE' }
$tocText = ($toc | ForEach-Object { [string]$_ }) -join "`n"
if ($tocText -notmatch '__EFMigrationsHistory' -or $tocText -notmatch 'user_accounts') { throw 'BACKUP_NOT_PHARMACORE_SCHEMA' }

if ($PSCmdlet.ShouldProcess("new isolated database $TargetDatabase", 'restore verified PostgreSQL archive')) {
    $exists = Invoke-PharmaCorePsqlScalar $source 'postgres' "select exists(select 1 from pg_database where datname = '$TargetDatabase')"
    if ($exists -eq 't') { throw 'RESTORE_TARGET_EXISTS' }
    $null = Invoke-PharmaCorePsqlScalar $source 'postgres' "CREATE DATABASE `"$TargetDatabase`""

    $env:PGPASSWORD = $source.Password
    try {
        $watch = [Diagnostics.Stopwatch]::StartNew()
        & $pgRestorePath --host $source.Host --port $source.Port --username $source.Username --dbname $TargetDatabase --no-owner --no-privileges --exit-on-error $archive
        if ($LASTEXITCODE -ne 0) { throw 'RESTORE_FAILED_TARGET_RETAINED' }
        $watch.Stop()
    } finally { $env:PGPASSWORD = $null }

    # Post-restore verification on the target itself: identity, applied
    # migrations, and the core identity tables must all be present.
    $identity = Invoke-PharmaCorePsqlScalar $source $TargetDatabase 'select current_database()'
    if ($identity -ne $TargetDatabase) { throw 'RESTORE_VERIFY_IDENTITY_MISMATCH' }
    $migrationCount = [long](Invoke-PharmaCorePsqlScalar $source $TargetDatabase 'select count(*) from "__EFMigrationsHistory"')
    if ($migrationCount -le 0) { throw 'RESTORE_VERIFY_NO_MIGRATIONS' }
    $identityTables = [long](Invoke-PharmaCorePsqlScalar $source $TargetDatabase "select count(*) from pg_tables where schemaname = 'public' and tablename in ('user_accounts','roles','permissions','role_permissions')")
    if ($identityTables -ne 4) { throw 'RESTORE_VERIFY_IDENTITY_TABLES_MISSING' }
    $tableCount = [long](Invoke-PharmaCorePsqlScalar $source $TargetDatabase "select count(*) from pg_tables where schemaname = 'public'")

    Write-Output "RESTORE=PASS target=$TargetDatabase sourceDatabase=$($source.Database) archiveSha256=$hash checksum=$checksumSource migrations=$migrationCount publicTables=$tableCount elapsed_seconds=$([math]::Round($watch.Elapsed.TotalSeconds, 1)) existingTarget=NO verified=identity+migrations+identity_tables"
}
