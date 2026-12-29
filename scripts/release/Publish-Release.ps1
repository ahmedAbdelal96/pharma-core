[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $env:TEMP ('PharmaCoreRelease_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))),
    [ValidateSet('win-x64')][string]$RuntimeIdentifier = 'win-x64'
)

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
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'Repository .NET tools restore failed.' }
    dotnet build $solution -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Release backend build failed.' }
    dotnet publish $apiProject -c Release -r $RuntimeIdentifier --self-contained true -o (Join-Path $output 'api')
    if ($LASTEXITCODE -ne 0) { throw 'Backend publish failed.' }
    # Local development configuration is ignored by Git and may contain workstation credentials.
    # It is unnecessary in the package because the installed Production host receives DPAPI runtime settings.
    $developmentSettings = Join-Path $output 'api\appsettings.Development.json'
    if (Test-Path -LiteralPath $developmentSettings) { Remove-Item -LiteralPath $developmentSettings -Force }
    $migrationScript = Join-Path $output 'ops\PharmaCore.Migrations.sql'
    New-Item -ItemType Directory -Path (Split-Path -Parent $migrationScript) -Force | Out-Null
    dotnet ef migrations script --idempotent --project $apiProject --startup-project $apiProject --configuration Release --output $migrationScript
    if ($LASTEXITCODE -ne 0) { throw 'Idempotent EF forward-migration script generation failed.' }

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
    $webOutput = Join-Path $output 'web'
    Copy-Item -LiteralPath (Join-Path $frontendStage 'dist') -Destination $webOutput -Recurse
    Copy-Item -LiteralPath $webOutput -Destination (Join-Path $output 'api\wwwroot') -Recurse

    $opsOutput = Join-Path $output 'ops'
    New-Item -ItemType Directory -Path $opsOutput -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $root 'scripts\release') -Filter '*.ps1' -File | Copy-Item -Destination $opsOutput
    Get-ChildItem -LiteralPath (Join-Path $root 'deploy\windows') -Filter '*.ps1' -File | Copy-Item -Destination $opsOutput

    $files = Get-ChildItem -LiteralPath $output -File -Recurse | ForEach-Object {
        [pscustomobject]@{ Path = [IO.Path]::GetRelativePath($output, $_.FullName); Bytes = $_.Length; Sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash }
    }
    $manifest = [pscustomobject]@{ Product = 'PharmaCore'; Commit = $commit; BuiltAtUtc = [DateTimeOffset]::UtcNow; ApiTarget = 'net10.0'; RuntimeIdentifier = $RuntimeIdentifier; SelfContained = $true; SingleOrigin = 'http://127.0.0.1:5080'; FrontendNode = (& node --version); Files = @($files) }
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $output 'release-manifest.json') -Encoding utf8
    $archive = Join-Path (Split-Path -Parent $output) ((Split-Path -Leaf $output) + '.zip')
    if (Test-Path -LiteralPath $archive) { throw "Package archive already exists at $archive." }
    Compress-Archive -Path (Join-Path $output '*') -DestinationPath $archive -CompressionLevel Optimal
    $archiveHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash
    $archiveBytes = (Get-Item -LiteralPath $archive).Length
    Write-Output "PACKAGE_ARCHIVE=$archive bytes=$archiveBytes sha256=$archiveHash"
    $installerExe = Join-Path (Split-Path -Parent $output) ((Split-Path -Leaf $output) + '-Setup.exe')
    & (Join-Path $root 'scripts\release\Build-PharmaCore-Setup.ps1') -ReleaseDirectory $output -OutputPath $installerExe
    if ($LASTEXITCODE -ne 0) { throw 'Windows Setup.exe build failed.' }
    Write-Output "RELEASE_BUILD=PASS commit=$commit output=$output files=$($files.Count)"
} finally {
    # Preserve the isolated staging directory for diagnosis if a step failed.
}
