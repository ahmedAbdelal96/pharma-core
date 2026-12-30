[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$BackupPath,
    [string]$ExpectedSha256,
    [int]$ServerMajor = 0
)

# Verifies one PharmaCore backup archive without restoring it:
# file exists and is non-empty, SHA-256 matches the expected value and/or the
# "<archive>.sha256" sidecar (a present sidecar must always match), the
# manifest (when present) agrees, and pg_restore can read the archive TOC.
# Prints BACKUP_VERIFY=PASS only when every check passed; otherwise throws a
# stable error code. It never prints connection strings or secrets.

$ErrorActionPreference = 'Stop'
if (Get-Variable -Name PSNativeCommandUseErrorActionPreference -ErrorAction SilentlyContinue) {
    $PSNativeCommandUseErrorActionPreference = $false
}

$archive = [IO.Path]::GetFullPath($BackupPath)
if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) { throw 'BACKUP_FILE_MISSING' }
$bytes = (Get-Item -LiteralPath $archive).Length
if ($bytes -eq 0) { throw 'BACKUP_EMPTY' }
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
$manifestPath = "$archive.manifest.json"
$database = 'unknown'
if (Test-Path -LiteralPath $manifestPath -PathType Leaf) {
    try { $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json }
    catch { throw 'BACKUP_MANIFEST_UNREADABLE' }
    if ([string]$manifest.Sha256 -ne $hash -or [long]$manifest.Bytes -ne $bytes) { throw 'BACKUP_MANIFEST_MISMATCH' }
    if ($manifest.Database) { $database = [string]$manifest.Database }
}

$pgRestore = Get-Command pg_restore -ErrorAction SilentlyContinue
$pgRestorePath = if ($pgRestore) { $pgRestore.Source } else { $null }
if (-not $pgRestorePath -and $ServerMajor -gt 0) {
    $candidate = "C:\Program Files\PostgreSQL\$ServerMajor\bin\pg_restore.exe"
    if (Test-Path -LiteralPath $candidate) { $pgRestorePath = $candidate }
}
if (-not $pgRestorePath) {
    foreach ($major in @(18, 17, 16)) {
        $candidate = "C:\Program Files\PostgreSQL\$major\bin\pg_restore.exe"
        if (Test-Path -LiteralPath $candidate) { $pgRestorePath = $candidate; break }
    }
}
if (-not $pgRestorePath) { throw 'TOOL_MISSING_PG_RESTORE' }
if ($ServerMajor -gt 0) {
    $versionText = (& $pgRestorePath --version | Select-Object -First 1)
    $versionMatch = [regex]::Match([string]$versionText, '\d+\.\d+')
    if (-not $versionMatch.Success -or [int]($versionMatch.Value.Split('.')[0]) -ne $ServerMajor) { throw 'TOOL_VERSION_MISMATCH_PG_RESTORE' }
}
$toc = & $pgRestorePath --list $archive 2>$null
if ($LASTEXITCODE -ne 0) { throw 'BACKUP_ARCHIVE_UNREADABLE' }
$tocText = ($toc | ForEach-Object { [string]$_ }) -join "`n"
$looksLikePharmaCore = ($tocText -match '__EFMigrationsHistory') -and ($tocText -match 'user_accounts')

Write-Output "BACKUP_VERIFY=PASS path=$archive bytes=$bytes sha256=$hash checksum=$checksumSource database=$database pharmacore_schema=$looksLikePharmaCore"
