[CmdletBinding()]
param([string]$OutputDirectory = (Join-Path $env:TEMP ('PharmaCoreRelease_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))))

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$output = [IO.Path]::GetFullPath($OutputDirectory)
if ($output.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) { throw 'Release output must be outside the repository.' }
if (Test-Path -LiteralPath $output) {
    if (@(Get-ChildItem -LiteralPath $output -Force).Count -gt 0) { throw 'Release output must be an empty directory so stale files cannot enter the artifact.' }
} else {
    New-Item -ItemType Directory -Path $output | Out-Null
}
$commit = (& git -C $root rev-parse HEAD).Trim()
$apiProject = Join-Path $root 'backend\src\PharmaCore.Api\PharmaCore.Api.csproj'
$solution = Join-Path $root 'backend\PharmaCore.slnx'
$frontendSource = Join-Path $root 'frontend'
$frontendStage = Join-Path $env:TEMP ('PharmaCoreFrontendBuild_' + $commit + '_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $frontendStage | Out-Null

try {
    $copyArgs = @($frontendSource, $frontendStage, '/E', '/XD', 'node_modules', 'dist', 'coverage', 'playwright-report', 'test-results', '.vite', '/XF', '.env', '.env.*', '*.local')
    & robocopy.exe @copyArgs | Out-Null
    if ($LASTEXITCODE -gt 7) { throw "Frontend source staging failed with robocopy code $LASTEXITCODE." }

    dotnet restore $solution
    if ($LASTEXITCODE -ne 0) { throw 'Backend restore failed.' }
    dotnet build $solution -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Release backend build failed.' }
    dotnet publish $apiProject -c Release --no-restore -o (Join-Path $output 'api')
    if ($LASTEXITCODE -ne 0) { throw 'Backend publish failed.' }

    Push-Location $frontendStage
    try {
        npm ci
        if ($LASTEXITCODE -ne 0) { throw 'Clean frontend dependency restore failed.' }
        npm run typecheck; if ($LASTEXITCODE -ne 0) { throw 'Frontend typecheck failed.' }
        npm run lint; if ($LASTEXITCODE -ne 0) { throw 'Frontend lint failed.' }
        npm test -- --run; if ($LASTEXITCODE -ne 0) { throw 'Frontend tests failed.' }
        npm audit --audit-level=low; if ($LASTEXITCODE -ne 0) { throw 'Frontend dependency audit failed.' }
        npm run build; if ($LASTEXITCODE -ne 0) { throw 'Frontend production build failed.' }
    } finally { Pop-Location }
    Copy-Item -LiteralPath (Join-Path $frontendStage 'dist') -Destination (Join-Path $output 'web') -Recurse

    $files = Get-ChildItem -LiteralPath $output -File -Recurse | ForEach-Object {
        [pscustomobject]@{ Path = [IO.Path]::GetRelativePath($output, $_.FullName); Bytes = $_.Length; Sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash }
    }
    $manifest = [pscustomobject]@{ Product = 'PharmaCore'; Commit = $commit; BuiltAtUtc = [DateTimeOffset]::UtcNow; ApiTarget = 'net10.0'; FrontendNode = (& node --version); Files = @($files) }
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $output 'release-manifest.json') -Encoding utf8
    Write-Output "RELEASE_BUILD=PASS commit=$commit output=$output files=$($files.Count)"
} finally {
    # Preserve the isolated staging directory for diagnosis if a step failed.
}
