[CmdletBinding()]
param([string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'))

$ErrorActionPreference = 'Stop'
$dataRoot = [IO.Path]::GetFullPath($DataDirectory)
New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null
$npgsqlPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'api\Npgsql.dll'
if (-not (Test-Path -LiteralPath $npgsqlPath)) { throw 'Npgsql configuration validator is missing from this release.' }
Add-Type -Path $npgsqlPath

Write-Host 'Paste the runtime PostgreSQL connection string. Input is hidden and saved encrypted for this Windows user.'
$secureInput = Read-Host 'PostgreSQL runtime connection string' -AsSecureString
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureInput)
try { $connectionText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secureInput.Dispose() }
try {
    $connection = [Npgsql.NpgsqlConnectionStringBuilder]::new($connectionText)
    if ([string]::IsNullOrWhiteSpace($connection.Host) -or [string]::IsNullOrWhiteSpace($connection.Database) -or [string]::IsNullOrWhiteSpace($connection.Username)) { throw 'Host, Database and Username are required.' }
    if ($connection.Database -eq 'pharmacore_dev' -or $connection.Database -match '^pharmacore_(test|restore)_') { throw 'Installed runtime configuration cannot target a development, test, or restore database.' }
    $origin = 'http://127.0.0.1:5080'
    $settings = [ordered]@{ Origin = $origin; ListenUrls = 'http://127.0.0.1:5080'; TimeZoneId = 'Africa/Cairo'; LegacyImportMode = 'PostCutover' }
    $settings | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dataRoot 'runtime-settings.json') -Encoding utf8
    $encrypted = ConvertFrom-SecureString -SecureString (ConvertTo-SecureString -String $connectionText -AsPlainText -Force)
    Set-Content -LiteralPath (Join-Path $dataRoot 'runtime.connection.dpapi') -Value $encrypted -Encoding ascii
    Write-Output "PHARMACORE_CONFIG=PASS database=$($connection.Database) origin=$origin secret=DPAPI-user-scope legacy=PostCutover"
} finally { $connectionText = $null }
