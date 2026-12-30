[CmdletBinding()]
param([string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'))

$ErrorActionPreference = 'Stop'
$dataRoot = [IO.Path]::GetFullPath($DataDirectory)
New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null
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
    $connection = Get-PharmaCorePostgresConnectionInfo $connectionText
    if ($connection.Database -eq 'pharmacore_dev' -or $connection.Database -match '^pharmacore_(test|restore)_') { throw 'Installed runtime configuration cannot target a development, test, or restore database.' }
    $migration = Get-PharmaCorePostgresConnectionInfo $migrationText
    $backup = Get-PharmaCorePostgresConnectionInfo $backupText
    $usernames = @($connection.Username, $migration.Username, $backup.Username)
    if (($usernames | Select-Object -Unique).Count -ne 3) { throw 'Runtime, migration and backup must use separate PostgreSQL accounts.' }
    foreach ($role in @($migration, $backup)) {
        if ($role.Host -ne $connection.Host -or $role.Port -ne $connection.Port -or $role.Database -ne $connection.Database) { throw 'Runtime, migration and backup connections must identify the same PostgreSQL database.' }
    }
    foreach ($candidate in @($connection, $migration, $backup)) {
        if ((Invoke-PharmaCorePsqlScalar $candidate $candidate.Database 'select current_database()') -ne $connection.Database) { throw 'PostgreSQL database identity did not match the configured target.' }
    }

    $origin = 'http://127.0.0.1:5080'
    $settings = [ordered]@{ Origin = $origin; ListenUrls = 'http://127.0.0.1:5080'; TimeZoneId = 'Africa/Cairo'; LegacyImportMode = 'PreCutover' }
    $settings | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dataRoot 'runtime-settings.json') -Encoding utf8
    Save-ConnectionSecret 'runtime' $connectionText
    Save-ConnectionSecret 'migration' $migrationText
    Save-ConnectionSecret 'backup' $backupText
    Write-Output "PHARMACORE_CONFIG=PASS database=$($connection.Database) origin=$origin roles=runtime,migration,backup secret=DPAPI-user-scope legacy=PreCutover"
} finally { $connectionText = $null; $migrationText = $null; $backupText = $null }
