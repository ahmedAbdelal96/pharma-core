[CmdletBinding()]
param([Parameter(Mandatory)][string]$ReleaseDirectory,[string]$InstallDirectory = (Join-Path $env:TEMP ('PharmaCoreInstalledTest_' + [guid]::NewGuid().ToString('N'))),[int]$Port = 5198)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Run this package acceptance script with PowerShell 7.7+ (pwsh.exe).' }
$release = [IO.Path]::GetFullPath($ReleaseDirectory)
$manifest = Get-Content -LiteralPath (Join-Path $release 'release-manifest.json') -Raw | ConvertFrom-Json
if ($manifest.SelfContained -ne $true -or $manifest.RuntimeIdentifier -ne 'win-x64') { throw 'Expected a self-contained win-x64 package.' }
$api = Join-Path $release 'api'
if (Test-Path -LiteralPath (Join-Path $api 'appsettings.Development.json')) { throw 'Release package must not contain local Development settings.' }
Add-Type -Path (Join-Path $api 'Npgsql.dll')
$developmentSettingsPath = Join-Path $PSScriptRoot '..\..\backend\src\PharmaCore.Api\appsettings.Development.json'
if (-not (Test-Path -LiteralPath $developmentSettingsPath)) { throw 'Local isolated test connection source is unavailable.' }
$settings = Get-Content -LiteralPath $developmentSettingsPath -Raw | ConvertFrom-Json
$connection = [Npgsql.NpgsqlConnectionStringBuilder]::new([string]$settings.ConnectionStrings.PharmaCore)
$connection.Database = 'pharmacore_test_r5'
$probe = [Npgsql.NpgsqlConnection]::new($connection.ConnectionString); $probe.Open(); $database = [string]$probe.Database; $probe.Dispose()
if ($database -notmatch '^pharmacore_test_') { throw 'Refusing published-package test against a non-test database.' }
$data = Join-Path $InstallDirectory 'test-data'
New-Item -ItemType Directory -Path $data -Force | Out-Null
$secure = ConvertTo-SecureString -String $connection.ConnectionString -AsPlainText -Force
ConvertFrom-SecureString -SecureString $secure | Set-Content -LiteralPath (Join-Path $data 'runtime.connection.dpapi') -Encoding ascii
@{Origin="http://127.0.0.1:$Port";ListenUrls="http://127.0.0.1:$Port";TimeZoneId='Africa/Cairo';LegacyImportMode='PostCutover'} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $data 'runtime-settings.json') -Encoding utf8

$installed = $false
$started = $false
try {
    & (Join-Path $release 'ops\Install-PharmaCore.ps1') -ReleaseDirectory $release -InstallDirectory $InstallDirectory
    $installed = $true
    & (Join-Path $release 'ops\Start-PharmaCore.ps1') -InstallDirectory $InstallDirectory -DataDirectory $data -Background -TimeoutSeconds 45
    $started = $true
    $origin = "http://127.0.0.1:$Port"
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $health = Invoke-WebRequest -Uri ($origin + '/health') -UseBasicParsing -TimeoutSec 10
    $root = Invoke-WebRequest -Uri ($origin + '/') -UseBasicParsing -TimeoutSec 10
    $direct = Invoke-WebRequest -Uri ($origin + '/inventory/shortages') -UseBasicParsing -TimeoutSec 10
    $asset = [regex]::Match($root.Content,'(?:src|href)="([^"]+\.js)"').Groups[1].Value
    if (-not $asset) { $asset = [regex]::Match($root.Content,'(?:src|href)="([^"]+\.css)"').Groups[1].Value }
    if (-not $asset) { throw 'Production index did not reference a static asset.' }
    $static = Invoke-WebRequest -Uri ([uri]::new($origin,$asset)) -UseBasicParsing -TimeoutSec 10
    $watch.Stop()
    if ($health.StatusCode -ne 200 -or $root.StatusCode -ne 200 -or $direct.StatusCode -ne 200 -or $static.StatusCode -ne 200) { throw 'Published static/API acceptance failed.' }
    Write-Output "PUBLISHED_ARTIFACT=PASS database=$database origin=$origin health=$($health.StatusCode) root=$($root.StatusCode) direct_route=$($direct.StatusCode) asset=$($static.StatusCode) elapsed_ms=$($watch.ElapsedMilliseconds) install=$InstallDirectory"
} finally {
    if ($started) { & (Join-Path $release 'ops\Stop-PharmaCore.ps1') -InstallDirectory $InstallDirectory -DataDirectory $data }
}
