[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

function Read-ConnectionPart([string]$connectionString, [string]$name) {
    $match = [regex]::Match($connectionString, "(?i)(?:^|;)$([regex]::Escape($name))=([^;]*)")
    if (-not $match.Success -or [string]::IsNullOrWhiteSpace($match.Groups[1].Value)) {
        throw "ConnectionStrings:PharmaCore must include $name for the real acceptance database."
    }
    return $match.Groups[1].Value.Trim()
}

$connectionString = $env:ConnectionStrings__PharmaCore
if ([string]::IsNullOrWhiteSpace($connectionString)) {
    throw 'ConnectionStrings__PharmaCore is required. Point it to a disposable PostgreSQL database.'
}

$sourceDatabase = Read-ConnectionPart $connectionString 'Database'
if ($sourceDatabase -notmatch '^(?i)pharmacore_test(?:_|$)') {
    throw "Refusing real acceptance preparation for database '$sourceDatabase'. Use a disposable PostgreSQL connection; only pharmacore_test_* will be created."
}

$ownerPassword = $env:PHARMACORE_E2E_OWNER_PASSWORD
if ([string]::IsNullOrWhiteSpace($ownerPassword)) {
    throw 'PHARMACORE_E2E_OWNER_PASSWORD is required and is never read from the repository.'
}

$project = Join-Path $PSScriptRoot '..\backend\src\PharmaCore.Api\PharmaCore.Api.csproj'
$project = [IO.Path]::GetFullPath($project)

$env:PHARMACORE_DISPOSABLE_DATABASE = 'true'
$env:ASPNETCORE_ENVIRONMENT = 'Testing'

$psql = Get-Command psql -ErrorAction SilentlyContinue
if ($null -eq $psql) {
    $knownPsql = 'C:\Program Files\PostgreSQL\18\bin\psql.exe'
    if (Test-Path -LiteralPath $knownPsql) { $psql = Get-Item -LiteralPath $knownPsql }
}
if ($null -eq $psql) { throw 'psql is required to verify the disposable database owner before browser execution.' }
$psqlPath = if ($psql.PSObject.Properties.Name -contains 'Source') { $psql.Source } else { $psql.FullName }

# Every browser run receives a new database. Existing test databases are never reset or reused.
$database = 'pharmacore_test_r1c_e2e_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '_' + ([Guid]::NewGuid().ToString('N').Substring(0, 6))
$hostName = Read-ConnectionPart $connectionString 'Host'
$port = Read-ConnectionPart $connectionString 'Port'
$username = Read-ConnectionPart $connectionString 'Username'
$env:PGPASSWORD = Read-ConnectionPart $connectionString 'Password'
$createdb = Get-Command createdb -ErrorAction SilentlyContinue
if ($null -ne $createdb) { $createdbPath = $createdb.Source }
else {
    $candidate = Join-Path (Split-Path $psqlPath -Parent) 'createdb.exe'
    if (-not (Test-Path -LiteralPath $candidate)) { $candidate = 'C:\Program Files\PostgreSQL\18\bin\createdb.exe' }
    if (Test-Path -LiteralPath $candidate) { $createdbPath = $candidate }
}
if ([string]::IsNullOrWhiteSpace($createdbPath)) { throw 'createdb is required to make a fresh isolated browser-test database.' }
& $createdbPath -h $hostName -p $port -U $username -O $username $database
if ($LASTEXITCODE -ne 0) { throw 'Could not create a fresh disposable PostgreSQL database for browser acceptance.' }
$connectionString = [regex]::Replace($connectionString, '(?i)(Database|Initial Catalog)=[^;]*', "Database=$database", 1)
$env:ConnectionStrings__PharmaCore = $connectionString

Write-Output "REAL_E2E_DATABASE=$database"
Write-Output 'REAL_E2E_MIGRATIONS=START'
& dotnet run --no-build --no-launch-profile --project $project -- --migrate-disposable-test-db
if ($LASTEXITCODE -ne 0) { throw "EF migration replay failed with exit code $LASTEXITCODE." }
Write-Output 'REAL_E2E_MIGRATIONS=PASS'

$env:PGPASSWORD = Read-ConnectionPart $connectionString 'Password'

$schemaReady = & $psqlPath -h $hostName -p $port -U $username -d $database -tAc 'SELECT to_regclass(''public.user_accounts'') IS NOT NULL AND (SELECT COUNT(*) >= 1 FROM public."__EFMigrationsHistory");'
if ($LASTEXITCODE -ne 0 -or $schemaReady.Trim() -ne 't') { throw 'Disposable database migrations could not be verified in the newly created database.' }

$ownerExists = & $psqlPath -h $hostName -p $port -U $username -d $database -tAc "SELECT EXISTS (SELECT 1 FROM public.user_accounts WHERE normalized_username = 'OWNER');"
if ($LASTEXITCODE -ne 0) { throw 'Could not verify the owner account in the disposable database.' }

if ($ownerExists.Trim() -ne 't') {
    Write-Output 'REAL_E2E_OWNER=BOOTSTRAP'
    $env:PHARMACORE_BOOTSTRAP_PASSWORD = $ownerPassword
    & dotnet run --no-build --no-launch-profile --project $project -- --bootstrap --username owner --display-name 'Real Acceptance Owner'
    Remove-Item Env:PHARMACORE_BOOTSTRAP_PASSWORD -ErrorAction SilentlyContinue
    if ($LASTEXITCODE -ne 0) { throw "Owner bootstrap failed with exit code $LASTEXITCODE." }
} else {
    Write-Output 'REAL_E2E_OWNER=EXISTING'
}

Write-Output 'REAL_E2E_PERMISSIONS=PROVISION'
& dotnet run --no-build --no-launch-profile --project $project -- --provision-disposable-test-owner
if ($LASTEXITCODE -ne 0) { throw "Disposable owner permission provisioning failed with exit code $LASTEXITCODE." }

Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
Remove-Item Env:PHARMACORE_MIGRATION_CONNECTION_STRING -ErrorAction SilentlyContinue
Write-Output 'REAL_E2E_READY=PASS'
