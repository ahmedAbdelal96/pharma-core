[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputDirectory,[string]$NpgsqlPath,[ValidateRange(1,3650)][int]$RetentionDays = 30)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:PHARMACORE_BACKUP_CONNECTION_STRING)) { throw 'Inject PHARMACORE_BACKUP_CONNECTION_STRING from the secret store.' }
if (-not $NpgsqlPath) {
    $candidates = @(
        (Join-Path $PSScriptRoot '..\api'),
        (Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\bin\Release\net10.0'),
        (Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\bin\Debug\net10.0'),
        (Join-Path $PSScriptRoot '..\..\artifacts\release\api')
    )
    $NpgsqlPath = ($candidates | ForEach-Object { Join-Path $_ 'Npgsql.dll' } | Where-Object { Test-Path $_ } | Select-Object -First 1)
}
if (-not $NpgsqlPath) { throw 'Npgsql.dll is required to safely parse the configured database identity.' }
Add-Type -Path ([IO.Path]::GetFullPath($NpgsqlPath))
$connection = [Npgsql.NpgsqlConnectionStringBuilder]::new($env:PHARMACORE_BACKUP_CONNECTION_STRING)
if ([string]::IsNullOrWhiteSpace($connection.Database)) { throw 'Backup connection must identify one database.' }
$directory = [IO.Path]::GetFullPath($OutputDirectory)
$releaseRoot = [IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot))
$workspace = if (Test-Path -LiteralPath (Join-Path $releaseRoot 'release-manifest.json')) { $releaseRoot } else { [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..')) }
if ($directory.StartsWith($workspace, [StringComparison]::OrdinalIgnoreCase)) { throw 'Database backups must be written outside the repository.' }
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$identity = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
& icacls.exe $directory /inheritance:r /grant:r "*$($identity):(OI)(CI)F" '*S-1-5-18:(OI)(CI)F' '*S-1-5-32-544:(OI)(CI)F' | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not restrict backup directory ACL.' }
$probe = [Npgsql.NpgsqlConnection]::new($connection.ConnectionString)
$probe.Open(); $serverMajor = [int]($probe.ServerVersion.Split('.')[0]); $probe.Dispose()
$pgDump = Get-Command pg_dump -ErrorAction SilentlyContinue
if (-not $pgDump) {
    $candidate = "C:\Program Files\PostgreSQL\$serverMajor\bin\pg_dump.exe"
    if (Test-Path -LiteralPath $candidate) { $pgDump = Get-Item -LiteralPath $candidate }
}
if (-not $pgDump) { throw "PostgreSQL $serverMajor pg_dump is not available on PATH or its versioned install directory." }
$pgDumpPath = if ($pgDump.PSObject.Properties.Name -contains 'Source') { $pgDump.Source } else { $pgDump.FullName }
$clientVersion = (& $pgDumpPath --version | Select-String -Pattern '\d+\.\d+' -AllMatches).Matches[0].Value
if ([int]($clientVersion.Split('.')[0]) -ne $serverMajor) { throw "pg_dump major version $clientVersion does not match server major $serverMajor." }
$name = '{0}_{1}.dump' -f $connection.Database, (Get-Date -Format 'yyyyMMdd_HHmmss')
$backup = Join-Path $directory $name
$env:PGPASSWORD = $connection.Password
try {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    & $pgDumpPath --host $connection.Host --port $connection.Port --username $connection.Username --format=custom --compress=6 --file $backup --dbname $connection.Database --no-password
    if ($LASTEXITCODE -ne 0) { throw 'pg_dump failed.' }
    $watch.Stop()
    $pgRestore = Get-Command pg_restore -ErrorAction SilentlyContinue
    if (-not $pgRestore) {
        $candidate = "C:\Program Files\PostgreSQL\$serverMajor\bin\pg_restore.exe"
        if (Test-Path -LiteralPath $candidate) { $pgRestore = Get-Item -LiteralPath $candidate }
    }
    if (-not $pgRestore) { throw 'Version-matched pg_restore is required to verify the archive.' }
    $pgRestorePath = if ($pgRestore.PSObject.Properties.Name -contains 'Source') { $pgRestore.Source } else { $pgRestore.FullName }
    $null = & $pgRestorePath --list $backup
    if ($LASTEXITCODE -ne 0) { throw 'pg_restore could not read the resulting backup archive.' }
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $backup).Hash
    $bytes = (Get-Item -LiteralPath $backup).Length
    $validArchives = @()
    $ownedPattern = '^' + [regex]::Escape($connection.Database) + '_\d{8}_\d{6}\.dump$'
    foreach ($candidate in Get-ChildItem -LiteralPath $directory -File -Filter ($connection.Database + '_*.dump')) {
        if ($candidate.Name -notmatch $ownedPattern) { continue }
        $null = & $pgRestorePath --list $candidate.FullName 2>$null
        if ($LASTEXITCODE -eq 0) { $validArchives += $candidate }
    }
    $keepNewest = $validArchives | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
    $cutoff = [DateTime]::UtcNow.AddDays(-$RetentionDays)
    $removed = 0
    foreach ($candidate in $validArchives) {
        if ($candidate.FullName -eq $keepNewest.FullName) { continue }
        if ($candidate.LastWriteTimeUtc -lt $cutoff) { Remove-Item -LiteralPath $candidate.FullName -Force; $removed++ }
    }
    Write-Output "BACKUP=PASS database=$($connection.Database) path=$backup bytes=$bytes sha256=$hash elapsed_seconds=$([math]::Round($watch.Elapsed.TotalSeconds,1)) acl=restricted retention_days=$RetentionDays removed_verified_old=$removed kept_last_valid=$($keepNewest.Name)"
} finally { $env:PGPASSWORD = $null }
