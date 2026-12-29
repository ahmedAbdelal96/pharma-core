[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReleaseDirectory,
    [Parameter(Mandatory)][string]$OutputPath,
    [string]$SetupProjectPath = (Join-Path $PSScriptRoot '..\..\deploy\windows\installer\PharmaCore.Setup.csproj'),
    [switch]$GenerateManifestForLocalBuild
)

$ErrorActionPreference = 'Stop'
$release = [IO.Path]::GetFullPath($ReleaseDirectory)
$output = [IO.Path]::GetFullPath($OutputPath)
$project = [IO.Path]::GetFullPath($SetupProjectPath)
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
if ($output.Equals($root, [StringComparison]::OrdinalIgnoreCase) -or $output.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Setup output must be outside the repository.' }
$manifestPath = Join-Path $release 'release-manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    if (-not $GenerateManifestForLocalBuild) { throw 'Release manifest was not found.' }
    $commit = (& git -C $root rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0 -or $commit -notmatch '^[0-9a-f]{40}$') { throw 'Could not identify the source revision for this local package.' }
    $sourceDirty = -not [string]::IsNullOrWhiteSpace((& git -C $root status --porcelain))
    $files = @(Get-ChildItem -LiteralPath $release -File -Recurse | ForEach-Object {
        [pscustomobject]@{ Path = [IO.Path]::GetRelativePath($release, $_.FullName).Replace('\','/'); Bytes = $_.Length; Sha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $_.FullName).Hash }
    })
    $manifest = [pscustomobject]@{ Product = 'PharmaCore'; Commit = $commit; SourceTreeDirty = $sourceDirty; BuiltAtUtc = [DateTimeOffset]::UtcNow; ApiTarget = 'net10.0'; RuntimeIdentifier = 'win-x64'; SelfContained = $true; SingleOrigin = 'http://127.0.0.1:5080'; FrontendNode = (& node --version); Files = $files }
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding utf8
}
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.Product -ne 'PharmaCore' -or $manifest.RuntimeIdentifier -ne 'win-x64' -or $manifest.SelfContained -ne $true) { throw 'Only a self-contained PharmaCore win-x64 release can be embedded.' }
foreach ($file in $manifest.Files) {
    $path = [IO.Path]::GetFullPath((Join-Path $release ([string]$file.Path)))
    if (-not $path.StartsWith($release + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Release payload is missing or invalid: $($file.Path)" }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash -ne [string]$file.Sha256) { throw "Release payload hash mismatch: $($file.Path)" }
}
if (Test-Path -LiteralPath $output) { throw 'Setup output already exists; choose a new output path.' }
$payload = Join-Path $env:TEMP ('PharmaCoreInstallerPayload_' + [guid]::NewGuid().ToString('N') + '.zip')
$stage = Join-Path $env:TEMP ('PharmaCoreSetupPublish_' + [guid]::NewGuid().ToString('N'))
try {
    Compress-Archive -Path (Join-Path $release '*') -DestinationPath $payload -CompressionLevel Optimal
    dotnet publish $project -c Release -r win-x64 --self-contained true -o $stage "-p:InstallerPayloadPath=$payload"
    if ($LASTEXITCODE -ne 0) { throw 'Windows setup publish failed.' }
    $setup = Join-Path $stage 'PharmaCore.Setup.exe'
    if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Published Setup.exe was not found.' }
    $parent = Split-Path -Parent $output
    New-Item -ItemType Directory -Path $parent -Force | Out-Null
    Copy-Item -LiteralPath $setup -Destination $output
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $output).Hash
    $bytes = (Get-Item -LiteralPath $output).Length
    Write-Output "SETUP_EXE=$output bytes=$bytes sha256=$hash commit=$($manifest.Commit)"
} finally {
    if (Test-Path -LiteralPath $payload) { Remove-Item -LiteralPath $payload -Force }
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
