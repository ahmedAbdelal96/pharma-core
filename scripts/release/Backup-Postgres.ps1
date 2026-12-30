[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$OffsiteDirectory,
    [string]$NpgsqlPath, # deprecated, ignored: kept so existing callers do not break
    [ValidateRange(1, 3650)][int]$RetentionDays = 30,
    [ValidateRange(0, 3650)][int]$OffsiteRetentionDays = 0,
    [ValidateRange(1, 30)][int]$MinimumKeepValid = 2,
    [switch]$AllowSameVolumeOffsite
)

# PharmaCore PostgreSQL backup.
#
# Contract (fail-closed, never a false PASS):
# - The dump is written to a *.partial file first and is only renamed to its
#   final *.dump name after pg_restore --list can read it and its SHA-256 has
#   been computed. A failed run therefore never leaves a file that looks like
#   a finished backup, and never truncates an earlier backup.
# - Every finished backup gets a "<name>.dump.sha256" sidecar and a
#   "<name>.dump.manifest.json" next to it. Restore/verify tooling checks the
#   sidecar before trusting the archive.
# - When -OffsiteDirectory is configured, the backup is not a PASS until the
#   offsite copy exists and its SHA-256 matches. A copy failure is an overall
#   failure (the verified local backup is kept and named in the error line).
# - Retention deletes only archives that are still readable by pg_restore,
#   whose sidecar (when present) still matches, that are older than the
#   retention window, and that are beyond the newest $MinimumKeepValid valid
#   archives. The last valid backups are therefore never deleted, and corrupt
#   or unverifiable files are reported, never silently removed.
# - The connection string and password are never printed or logged.

$ErrorActionPreference = 'Stop'
if (Get-Variable -Name PSNativeCommandUseErrorActionPreference -ErrorAction SilentlyContinue) {
    $PSNativeCommandUseErrorActionPreference = $false
}

function Resolve-ToolPath([string]$Name, [int]$ServerMajor) {
    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $candidate = "C:\Program Files\PostgreSQL\$ServerMajor\bin\$Name.exe"
    if (Test-Path -LiteralPath $candidate) { return $candidate }
    throw "TOOL_MISSING_$($Name.ToUpperInvariant().Replace('-', '_'))"
}

function Assert-ToolMajor([string]$ToolPath, [int]$ServerMajor, [string]$Name) {
    $versionText = (& $ToolPath --version | Select-Object -First 1)
    $match = [regex]::Match([string]$versionText, '\d+\.\d+')
    if (-not $match.Success -or [int]($match.Value.Split('.')[0]) -ne $ServerMajor) {
        throw "TOOL_VERSION_MISMATCH_$($Name.ToUpperInvariant().Replace('-', '_'))"
    }
    return $match.Value
}

function Restrict-DirectoryAcl([string]$Directory) {
    if ($env:OS -ne 'Windows_NT') { return }
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    & icacls.exe $Directory /inheritance:r /grant:r "*$($identity):(OI)(CI)F" '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'BACKUP_ACL_FAILED' }
}

function Test-ArchiveReadable([string]$PgRestorePath, [string]$ArchivePath) {
    $null = & $PgRestorePath --list $ArchivePath 2>$null
    return ($LASTEXITCODE -eq 0)
}

function Get-SidecarHash([string]$ArchivePath) {
    $sidecar = "$ArchivePath.sha256"
    if (-not (Test-Path -LiteralPath $sidecar -PathType Leaf)) { return $null }
    $text = ((Get-Content -LiteralPath $sidecar -Raw) -join '').Trim()
    $match = [regex]::Match($text, '^[0-9A-Fa-f]{64}')
    if (-not $match.Success) { return '' }
    return $match.Value.ToUpperInvariant()
}

function Invoke-Retention([string]$Directory, [string]$Database, [string]$PgRestorePath, [int]$Days, [int]$KeepValid) {
    $pattern = '^' + [regex]::Escape($Database) + '_\d{8}_\d{6}(_[0-9a-f]{8})?\.dump$'
    $valid = @()
    $invalid = 0
    foreach ($candidate in Get-ChildItem -LiteralPath $Directory -File -Filter ($Database + '_*.dump')) {
        if ($candidate.Name -notmatch $pattern) { continue }
        if (-not (Test-ArchiveReadable $PgRestorePath $candidate.FullName)) { $invalid++; continue }
        $sidecarHash = Get-SidecarHash $candidate.FullName
        if ($null -ne $sidecarHash) {
            $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $candidate.FullName).Hash
            if ($sidecarHash -ne $actual) { $invalid++; continue }
        }
        $valid += $candidate
    }
    $ordered = @($valid | Sort-Object LastWriteTimeUtc -Descending)
    $protected = @($ordered | Select-Object -First $KeepValid | ForEach-Object { $_.FullName })
    $cutoff = [DateTime]::UtcNow.AddDays(-$Days)
    $removed = 0
    foreach ($candidate in $ordered) {
        if ($protected -contains $candidate.FullName) { continue }
        if ($candidate.LastWriteTimeUtc -ge $cutoff) { continue }
        Remove-Item -LiteralPath $candidate.FullName -Force
        foreach ($suffix in @('.sha256', '.manifest.json')) {
            $side = $candidate.FullName + $suffix
            if (Test-Path -LiteralPath $side -PathType Leaf) { Remove-Item -LiteralPath $side -Force }
        }
        $removed++
    }
    $keptValid = $ordered.Count - $removed
    return [pscustomobject]@{ Removed = $removed; KeptValid = $keptValid; Invalid = $invalid }
}

if ([string]::IsNullOrWhiteSpace($env:PHARMACORE_BACKUP_CONNECTION_STRING)) { throw 'BACKUP_CONNECTION_MISSING' }
# Connection parsing/probing goes through Postgres-Connection.ps1 + psql, not
# the application's Npgsql.dll (its .NET target need not match PowerShell's).
$connectionHelper = Join-Path $PSScriptRoot 'Postgres-Connection.ps1'
if (-not (Test-Path -LiteralPath $connectionHelper -PathType Leaf)) { throw 'POSTGRES_CONNECTION_HELPER_MISSING' }
. $connectionHelper
$connection = Get-PharmaCorePostgresConnectionInfo $env:PHARMACORE_BACKUP_CONNECTION_STRING

$directory = [IO.Path]::GetFullPath($OutputDirectory)
$releaseRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$workspace = if (Test-Path -LiteralPath (Join-Path $releaseRoot 'release-manifest.json')) { $releaseRoot } else { [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..')) }
if ($directory.StartsWith($workspace, [StringComparison]::OrdinalIgnoreCase)) { throw 'BACKUP_INSIDE_REPOSITORY' }

$offsite = $null
if (-not [string]::IsNullOrWhiteSpace($OffsiteDirectory)) {
    $offsite = [IO.Path]::GetFullPath($OffsiteDirectory)
    if ($offsite.StartsWith($workspace, [StringComparison]::OrdinalIgnoreCase)) { throw 'OFFSITE_INSIDE_REPOSITORY' }
    if ($offsite -eq $directory -or $offsite.StartsWith($directory + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or $directory.StartsWith($offsite + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'OFFSITE_SAME_AS_LOCAL'
    }
    $localRoot = [IO.Path]::GetPathRoot($directory)
    $offsiteRoot = [IO.Path]::GetPathRoot($offsite)
    if (-not $AllowSameVolumeOffsite -and $localRoot -eq $offsiteRoot) { throw 'OFFSITE_SAME_VOLUME' }
    if ($OffsiteRetentionDays -eq 0) { $OffsiteRetentionDays = $RetentionDays }
}

New-Item -ItemType Directory -Path $directory -Force | Out-Null
Restrict-DirectoryAcl $directory
if ($offsite) {
    New-Item -ItemType Directory -Path $offsite -Force | Out-Null
    Restrict-DirectoryAcl $offsite
}

# One backup at a time per directory: a manual run and the scheduled run must
# not race each other (or retention) on the same files.
$lockStream = $null
try {
    $lockStream = [IO.File]::Open((Join-Path $directory '.pharmacore-backup.lock'), [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
} catch [IO.IOException] {
    throw 'BACKUP_ALREADY_RUNNING'
}

$partialPath = $null
$finalPath = $null
try {
    $identity = Invoke-PharmaCorePsqlScalar $connection $connection.Database "select current_database() || '|' || current_setting('server_version_num')"
    $identityParts = $identity.Split('|')
    if ($identityParts.Count -ne 2 -or $identityParts[0] -ne $connection.Database) { throw 'BACKUP_DATABASE_IDENTITY_MISMATCH' }
    $serverMajor = [int][math]::Floor([int]$identityParts[1] / 10000)

    $pgDumpPath = Resolve-ToolPath 'pg_dump' $serverMajor
    $pgDumpVersion = Assert-ToolMajor $pgDumpPath $serverMajor 'pg_dump'
    $pgRestorePath = Resolve-ToolPath 'pg_restore' $serverMajor
    $null = Assert-ToolMajor $pgRestorePath $serverMajor 'pg_restore'

    # Refuse to start a dump that obviously cannot fit, instead of failing
    # halfway and filling the disk the pharmacy runs on.
    $newestExisting = Get-ChildItem -LiteralPath $directory -File -Filter ($connection.Database + '_*.dump') |
        Sort-Object Length -Descending | Select-Object -First 1
    if ($newestExisting) {
        $drive = [IO.DriveInfo]::new([IO.Path]::GetPathRoot($directory))
        if ($drive.IsReady -and $drive.AvailableFreeSpace -lt ($newestExisting.Length * 2)) { throw 'BACKUP_DISK_SPACE_LOW' }
    }

    $stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $suffix = [Guid]::NewGuid().ToString('N').Substring(0, 8)
    $name = '{0}_{1}_{2}.dump' -f $connection.Database, $stamp, $suffix
    $finalPath = Join-Path $directory $name
    $partialPath = "$finalPath.partial"
    if (Test-Path -LiteralPath $finalPath) { throw 'BACKUP_NAME_COLLISION' }

    $env:PGPASSWORD = $connection.Password
    $watch = [Diagnostics.Stopwatch]::StartNew()
    try {
        & $pgDumpPath --host $connection.Host --port $connection.Port --username $connection.Username --format=custom --compress=6 --file $partialPath --dbname $connection.Database --no-password
        if ($LASTEXITCODE -ne 0) { throw 'PG_DUMP_FAILED' }
    } finally { $env:PGPASSWORD = $null }
    $watch.Stop()

    if (-not (Test-Path -LiteralPath $partialPath -PathType Leaf) -or (Get-Item -LiteralPath $partialPath).Length -eq 0) { throw 'BACKUP_EMPTY' }
    if (-not (Test-ArchiveReadable $pgRestorePath $partialPath)) { throw 'BACKUP_ARCHIVE_UNREADABLE' }
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $partialPath).Hash
    $bytes = (Get-Item -LiteralPath $partialPath).Length

    Move-Item -LiteralPath $partialPath -Destination $finalPath
    $partialPath = $null
    $manifest = [ordered]@{
        Database = $connection.Database
        CreatedAtUtc = [DateTimeOffset]::UtcNow.ToString('o')
        FileName = $name
        Bytes = $bytes
        Sha256 = $hash
        Format = 'pg_dump custom'
        ServerMajor = $serverMajor
        PgDumpVersion = $pgDumpVersion
    }
    try {
        Set-Content -LiteralPath "$finalPath.sha256" -Value "$hash  $name" -Encoding ascii
        $manifest | ConvertTo-Json | Set-Content -LiteralPath "$finalPath.manifest.json" -Encoding utf8
    } catch {
        # Without its checksum sidecar this archive must not be trusted or
        # counted as the newest valid backup.
        Remove-Item -LiteralPath $finalPath -Force -ErrorAction SilentlyContinue
        throw 'BACKUP_SIDECAR_FAILED'
    }

    $offsitePath = $null
    if ($offsite) {
        $offsitePath = Join-Path $offsite $name
        $offsitePartial = "$offsitePath.partial"
        try {
            Copy-Item -LiteralPath $finalPath -Destination $offsitePartial -Force
            $copyHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $offsitePartial).Hash
            if ($copyHash -ne $hash) { throw 'OFFSITE_CHECKSUM_MISMATCH' }
            if (-not (Test-ArchiveReadable $pgRestorePath $offsitePartial)) { throw 'OFFSITE_ARCHIVE_UNREADABLE' }
            Move-Item -LiteralPath $offsitePartial -Destination $offsitePath -Force
            Set-Content -LiteralPath "$offsitePath.sha256" -Value "$hash  $name" -Encoding ascii
            $manifest | ConvertTo-Json | Set-Content -LiteralPath "$offsitePath.manifest.json" -Encoding utf8
        } catch {
            Remove-Item -LiteralPath $offsitePartial -Force -ErrorAction SilentlyContinue
            Write-Output "BACKUP=FAIL code=OFFSITE_COPY_FAILED database=$($connection.Database) path=$finalPath bytes=$bytes sha256=$hash local_backup=verified"
            throw 'OFFSITE_COPY_FAILED'
        }
    }

    $retention = Invoke-Retention $directory $connection.Database $pgRestorePath $RetentionDays $MinimumKeepValid
    $offsiteRemoved = 0
    $offsiteInvalid = 0
    if ($offsite) {
        $offsiteRetention = Invoke-Retention $offsite $connection.Database $pgRestorePath $OffsiteRetentionDays $MinimumKeepValid
        $offsiteRemoved = $offsiteRetention.Removed
        $offsiteInvalid = $offsiteRetention.Invalid
    }
    $offsiteText = if ($offsitePath) { $offsitePath } else { 'none' }
    Write-Output "BACKUP=PASS database=$($connection.Database) path=$finalPath bytes=$bytes sha256=$hash elapsed_seconds=$([math]::Round($watch.Elapsed.TotalSeconds, 1)) acl=restricted checksum=sidecar offsite=$offsiteText retention_days=$RetentionDays removed_verified_old=$($retention.Removed) kept_valid=$($retention.KeptValid) invalid_kept=$($retention.Invalid) offsite_removed_verified_old=$offsiteRemoved offsite_invalid_kept=$offsiteInvalid"
} catch {
    if ($partialPath -and (Test-Path -LiteralPath $partialPath)) {
        Remove-Item -LiteralPath $partialPath -Force -ErrorAction SilentlyContinue
    }
    throw
} finally {
    $env:PGPASSWORD = $null
    if ($lockStream) { $lockStream.Dispose() }
}
