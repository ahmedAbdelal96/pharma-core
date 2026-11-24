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

$database = Read-ConnectionPart $connectionString 'Database'
if ($database -notmatch '^(?i)pharmacore_test(?:_|$)') {
    throw "Refusing real acceptance preparation for database '$database'. Use a database named pharmacore_test or pharmacore_test_* only."
}

$ownerPassword = $env:PHARMACORE_E2E_OWNER_PASSWORD
if ([string]::IsNullOrWhiteSpace($ownerPassword)) {
    throw 'PHARMACORE_E2E_OWNER_PASSWORD is required and is never read from the repository.'
}

$project = Join-Path $PSScriptRoot '..\backend\src\PharmaCore.Api\PharmaCore.Api.csproj'
$project = [IO.Path]::GetFullPath($project)

$env:PHARMACORE_DISPOSABLE_DATABASE = 'true'

Write-Output "REAL_E2E_DATABASE=$database"
Write-Output 'REAL_E2E_MIGRATIONS=START'
& dotnet ef database update --project $project --no-build
if ($LASTEXITCODE -ne 0) { throw "EF migration replay failed with exit code $LASTEXITCODE." }
Write-Output 'REAL_E2E_MIGRATIONS=PASS'

$psql = Get-Command psql -ErrorAction SilentlyContinue
if ($null -eq $psql) {
    $knownPsql = 'C:\Program Files\PostgreSQL\18\bin\psql.exe'
    if (Test-Path -LiteralPath $knownPsql) { $psql = Get-Item -LiteralPath $knownPsql }
}
if ($null -eq $psql) { throw 'psql is required to verify the disposable database owner before browser execution.' }
$psqlPath = if ($psql.PSObject.Properties.Name -contains 'Source') { $psql.Source } else { $psql.FullName }

$env:PGPASSWORD = Read-ConnectionPart $connectionString 'Password'
$hostName = Read-ConnectionPart $connectionString 'Host'
$port = Read-ConnectionPart $connectionString 'Port'
$username = Read-ConnectionPart $connectionString 'Username'

$ownerExists = & $psqlPath -h $hostName -p $port -U $username -d $database -tAc "SELECT EXISTS (SELECT 1 FROM public.user_accounts WHERE normalized_username = 'OWNER');"
if ($LASTEXITCODE -ne 0) { throw 'Could not verify the owner account in the disposable database.' }

if ($ownerExists.Trim() -ne 't') {
    Write-Output 'REAL_E2E_OWNER=BOOTSTRAP'
    $env:PHARMACORE_BOOTSTRAP_PASSWORD = $ownerPassword
    & dotnet run --no-build --project $project -- --bootstrap --username owner --display-name 'Real Acceptance Owner'
    Remove-Item Env:PHARMACORE_BOOTSTRAP_PASSWORD -ErrorAction SilentlyContinue
    if ($LASTEXITCODE -ne 0) { throw "Owner bootstrap failed with exit code $LASTEXITCODE." }
} else {
    Write-Output 'REAL_E2E_OWNER=EXISTING'
}

Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
Write-Output 'REAL_E2E_READY=PASS'
