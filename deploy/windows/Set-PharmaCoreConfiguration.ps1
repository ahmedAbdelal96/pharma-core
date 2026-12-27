[CmdletBinding()]
param([string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'))

$ErrorActionPreference = 'Stop'
$dataRoot = [IO.Path]::GetFullPath($DataDirectory)
New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null
$npgsqlPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'api\Npgsql.dll'
if (-not (Test-Path -LiteralPath $npgsqlPath)) { throw 'Npgsql configuration validator is missing from this release.' }
Add-Type -Path $npgsqlPath

foreach ($name in @('runtime','migration','backup')) {
    if (Test-Path -LiteralPath (Join-Path $dataRoot "$name.connection.dpapi")) { throw 'PharmaCore database roles are already configured for this Windows user. Do not replace them during installation or update.' }
}

function Read-ConnectionText([string]$Prompt) {
    $secureInput = Read-Host $Prompt -AsSecureString
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureInput)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secureInput.Dispose() }
}

function Save-ConnectionSecret([string]$Name, [string]$Value) {
    $secure = ConvertTo-SecureString -String $Value -AsPlainText -Force
    try { ConvertFrom-SecureString -SecureString $secure | Set-Content -LiteralPath (Join-Path $dataRoot "$Name.connection.dpapi") -Encoding ascii }
    finally { $secure.Dispose() }
}

Write-Host 'Set up PostgreSQL roles once. Inputs are hidden, checked against the same target database, and encrypted for this Windows user.'
$connectionText = Read-ConnectionText 'Runtime connection (limited application permissions)'
$migrationText = Read-ConnectionText 'Migration connection (schema changes)'
$backupText = Read-ConnectionText 'Backup connection (read-only backup access)'
try {
    $connection = [Npgsql.NpgsqlConnectionStringBuilder]::new($connectionText)
    if ([string]::IsNullOrWhiteSpace($connection.Host) -or [string]::IsNullOrWhiteSpace($connection.Database) -or [string]::IsNullOrWhiteSpace($connection.Username)) { throw 'Host, Database and Username are required.' }
    if ($connection.Database -eq 'pharmacore_dev' -or $connection.Database -match '^pharmacore_(test|restore)_') { throw 'Installed runtime configuration cannot target a development, test, or restore database.' }
    $migration = [Npgsql.NpgsqlConnectionStringBuilder]::new($migrationText)
    $backup = [Npgsql.NpgsqlConnectionStringBuilder]::new($backupText)
    $usernames = @($connection.Username, $migration.Username, $backup.Username)
    if (($usernames | Select-Object -Unique).Count -ne 3) { throw 'Runtime, migration and backup must use separate PostgreSQL accounts.' }
    foreach ($role in @($migration, $backup)) {
        if ($role.Host -ne $connection.Host -or $role.Port -ne $connection.Port -or $role.Database -ne $connection.Database) { throw 'Runtime, migration and backup connections must identify the same PostgreSQL database.' }
    }
    foreach ($candidate in @($connection, $migration, $backup)) {
        $probe = [Npgsql.NpgsqlConnection]::new($candidate.ConnectionString)
        try { $probe.Open(); if ($probe.Database -ne $connection.Database) { throw 'PostgreSQL database identity did not match the configured target.' } }
        finally { $probe.Dispose() }
    }

    $origin = 'http://127.0.0.1:5080'
    $settings = [ordered]@{ Origin = $origin; ListenUrls = 'http://127.0.0.1:5080'; TimeZoneId = 'Africa/Cairo'; LegacyImportMode = 'PostCutover' }
    $settings | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dataRoot 'runtime-settings.json') -Encoding utf8
    Save-ConnectionSecret 'runtime' $connection.ConnectionString
    Save-ConnectionSecret 'migration' $migration.ConnectionString
    Save-ConnectionSecret 'backup' $backup.ConnectionString
    Write-Output "PHARMACORE_CONFIG=PASS database=$($connection.Database) origin=$origin roles=runtime,migration,backup secret=DPAPI-user-scope legacy=PostCutover"
} finally { $connectionText = $null; $migrationText = $null; $backupText = $null }
