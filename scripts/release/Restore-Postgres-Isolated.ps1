[CmdletBinding(SupportsShouldProcess)]
param([Parameter(Mandatory)][string]$BackupPath,[Parameter(Mandatory)][ValidatePattern('^(pharmacore_restore_|pharmacore_test_)\w+$')][string]$TargetDatabase,[string]$NpgsqlPath)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($env:PHARMACORE_RESTORE_CONNECTION_STRING)) { throw 'Inject PHARMACORE_RESTORE_CONNECTION_STRING from the secret store.' }
if (-not $NpgsqlPath) {
    $candidates = @(
        (Join-Path $PSScriptRoot '..\api'),
        (Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\bin\Release\net10.0'),
        (Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\bin\Debug\net10.0'),
        (Join-Path $PSScriptRoot '..\..\artifacts\release\api')
    )
    $NpgsqlPath = ($candidates | ForEach-Object { Join-Path $_ 'Npgsql.dll' } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1)
}
if (-not $NpgsqlPath) { throw 'Npgsql.dll is required to safely parse the configured database identity.' }
$npgsql = [IO.Path]::GetFullPath($NpgsqlPath)
if (-not (Test-Path -LiteralPath $npgsql)) { throw 'Npgsql.dll is required to safely parse the configured database identity.' }
Add-Type -Path $npgsql
$source = [Npgsql.NpgsqlConnectionStringBuilder]::new($env:PHARMACORE_RESTORE_CONNECTION_STRING)
if ($TargetDatabase -eq $source.Database) { throw 'Restore target must be a new database, never the configured source/active database.' }
$archive = [IO.Path]::GetFullPath($BackupPath)
if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) { throw 'Backup file does not exist.' }
$probe = [Npgsql.NpgsqlConnection]::new($source.ConnectionString)
$probe.Open(); $serverMajor = [int]($probe.ServerVersion.Split('.')[0]); $probe.Dispose()
$pgRestore = Get-Command pg_restore -ErrorAction SilentlyContinue
if (-not $pgRestore) {
    $candidate = "C:\Program Files\PostgreSQL\$serverMajor\bin\pg_restore.exe"
    if (Test-Path -LiteralPath $candidate) { $pgRestore = Get-Item -LiteralPath $candidate }
}
if (-not $pgRestore) { throw "PostgreSQL $serverMajor pg_restore is not available on PATH or its versioned install directory." }
$pgRestorePath = if ($pgRestore.PSObject.Properties.Name -contains 'Source') { $pgRestore.Source } else { $pgRestore.FullName }
$clientVersion = (& $pgRestorePath --version | Select-String -Pattern '\d+\.\d+' -AllMatches).Matches[0].Value
if ([int]($clientVersion.Split('.')[0]) -ne $serverMajor) { throw "pg_restore major version $clientVersion does not match server major $serverMajor." }
$null = & $pgRestorePath --list $archive
if ($LASTEXITCODE -ne 0) { throw 'Backup archive integrity listing failed.' }

if ($PSCmdlet.ShouldProcess("new isolated database $TargetDatabase", 'restore verified PostgreSQL archive')) {
    $admin = [Npgsql.NpgsqlConnectionStringBuilder]::new($source.ConnectionString); $admin.Database = 'postgres'
    $connection = [Npgsql.NpgsqlConnection]::new($admin.ConnectionString); $connection.Open()
    try {
        $check = $connection.CreateCommand(); $check.CommandText = 'select exists(select 1 from pg_database where datname=@name)'; [void]$check.Parameters.AddWithValue('name',$TargetDatabase)
        if ([bool]$check.ExecuteScalar()) { throw 'Restore target already exists; this script never overwrites or resets databases.' }
        $create = $connection.CreateCommand(); $create.CommandText = "CREATE DATABASE `"$TargetDatabase`";"; [void]$create.ExecuteNonQuery()
    } finally { $connection.Dispose() }

    $env:PGPASSWORD = $source.Password
    try {
        $watch = [Diagnostics.Stopwatch]::StartNew()
        & $pgRestorePath --host $source.Host --port $source.Port --username $source.Username --dbname $TargetDatabase --no-owner --no-privileges --exit-on-error $archive
        if ($LASTEXITCODE -ne 0) { throw 'Restore failed; the isolated target was retained for diagnosis.' }
        $watch.Stop()
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash
        Write-Output "RESTORE=PASS target=$TargetDatabase sourceDatabase=$($source.Database) archiveSha256=$hash elapsed_seconds=$([math]::Round($watch.Elapsed.TotalSeconds,1)) existingTarget=NO"
    } finally { $env:PGPASSWORD = $null }
}
