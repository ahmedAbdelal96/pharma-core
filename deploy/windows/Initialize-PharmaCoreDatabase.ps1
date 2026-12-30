[CmdletBinding()]
param([string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),[string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'))

$ErrorActionPreference = 'Stop'
$release = Join-Path $InstallDirectory (Get-Content -LiteralPath (Join-Path $InstallDirectory 'active-release.txt') -Raw).Trim()
$ops = Join-Path $release 'ops'
$api = Join-Path $release 'api'
$migrationSecretPath = Join-Path $DataDirectory 'migration.connection.dpapi'
if (-not (Test-Path -LiteralPath $migrationSecretPath -PathType Leaf)) { throw 'Configure the PostgreSQL roles once with Set-PharmaCoreConfiguration.ps1 before initializing the database.' }
$migrationSecure = ConvertTo-SecureString -String ((Get-Content -LiteralPath $migrationSecretPath -Raw).Trim())
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($migrationSecure)
try { $migrationText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $migrationSecure.Dispose() }
Write-Host 'Enter the initial owner account name and display name.'
$username = Read-Host 'Owner username'
$displayName = Read-Host 'Owner display name'
if ([string]::IsNullOrWhiteSpace($username) -or [string]::IsNullOrWhiteSpace($displayName)) { throw 'Owner username and display name are required.' }
Write-Host 'The temporary owner password is hidden and will not be stored.'
$bootstrapSecure = Read-Host 'Temporary owner password' -AsSecureString
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($bootstrapSecure)
try { $bootstrapPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $bootstrapSecure.Dispose() }
$runtimeSecure = ConvertTo-SecureString -String ((Get-Content -LiteralPath (Join-Path $DataDirectory 'runtime.connection.dpapi') -Raw).Trim())
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($runtimeSecure)
try { $runtimeText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $runtimeSecure.Dispose() }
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
$migrationDb = Get-PharmaCorePostgresConnectionInfo $migrationText
$runtimeDb = Get-PharmaCorePostgresConnectionInfo $runtimeText
if ($migrationDb.Host -ne $runtimeDb.Host -or $migrationDb.Port -ne $runtimeDb.Port -or $migrationDb.Database -ne $runtimeDb.Database) { throw 'Migration and runtime connections must identify the same operational database.' }
if ($runtimeDb.Database -eq 'pharmacore_dev' -or $runtimeDb.Database -match '^pharmacore_(test|restore)_') { throw 'Fresh installation cannot target a development, test, or restore database.' }
try {
    $env:PHARMACORE_MIGRATION_CONNECTION_STRING = $migrationText
    & (Join-Path $ops 'Invoke-Migrations.ps1') -MigrationScriptPath (Join-Path $ops 'PharmaCore.Migrations.sql')
    $env:ConnectionStrings__PharmaCore = $runtimeText
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    $env:LegacyImport__Mode = 'PreCutover'
    $env:PHARMACORE_BOOTSTRAP_PASSWORD = $bootstrapPassword
    & (Join-Path $api 'PharmaCore.Api.exe') --bootstrap --username $username --display-name $displayName
    if ($LASTEXITCODE -ne 0) { throw 'Owner bootstrap failed. It is one-time and will not overwrite existing identity evidence.' }
    Write-Output "FRESH_DATABASE=PASS owner=$username password_change_required=YES; next configure the primary store and initial financial account in PharmaCore."
} finally {
    foreach ($name in @('PHARMACORE_MIGRATION_CONNECTION_STRING','ConnectionStrings__PharmaCore','ASPNETCORE_ENVIRONMENT','LegacyImport__Mode','PHARMACORE_BOOTSTRAP_PASSWORD')) { [Environment]::SetEnvironmentVariable($name,$null,'Process') }
    $migrationText = $null; $bootstrapPassword = $null; $runtimeText = $null
}
