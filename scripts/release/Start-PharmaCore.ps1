[CmdletBinding()]
param([string]$ApiDirectory = (Join-Path $PSScriptRoot '..\..\artifacts\release\api'))

$ErrorActionPreference = 'Stop'
$required = @('ConnectionStrings__PharmaCore','Frontend__Origin','Security__Csrf__AllowedOrigins__0','ASPNETCORE_URLS')
$missing = @($required | Where-Object { [string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($_)) })
if ($missing.Count) { throw "Missing secure runtime configuration keys: $($missing -join ', '). Supply them through the host environment/secret store." }
if ([string]::IsNullOrWhiteSpace($env:LegacyImport__Mode)) { $env:LegacyImport__Mode = 'PostCutover' }
if ($env:LegacyImport__Mode -ne 'PostCutover') { throw 'Production startup requires LegacyImport__Mode=PostCutover.' }
$assembly = Join-Path ([IO.Path]::GetFullPath($ApiDirectory)) 'PharmaCore.Api.dll'
if (-not (Test-Path -LiteralPath $assembly)) { throw "Published API assembly was not found at $assembly." }
$releaseRoot = Split-Path -Parent ([IO.Path]::GetFullPath($ApiDirectory))
$manifestPath = Join-Path $releaseRoot 'release-manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw 'Release manifest is missing; publish through Publish-Release.ps1 before startup.' }
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$relativeAssembly = [IO.Path]::GetRelativePath($releaseRoot, $assembly).Replace('\','/')
$manifestEntry = @($manifest.Files | Where-Object { ([string]$_.Path).Replace('\','/') -eq $relativeAssembly } | Select-Object -First 1)
if ($manifestEntry.Count -ne 1) { throw 'API assembly is not listed in the release manifest.' }
$actualHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $assembly).Hash
if ($actualHash -ne $manifestEntry[0].Sha256) { throw 'Published API assembly hash does not match the release manifest.' }
Write-Output 'Starting PharmaCore API in the foreground. Secrets are read from environment and are not printed.'
Push-Location ([IO.Path]::GetFullPath($ApiDirectory))
try {
    dotnet .\PharmaCore.Api.dll
    if ($LASTEXITCODE -ne 0) { throw "PharmaCore exited with code $LASTEXITCODE." }
} finally { Pop-Location }
