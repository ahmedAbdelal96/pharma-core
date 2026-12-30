[CmdletBinding()]
param(
    [string]$ApiDirectory,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),
    [string]$DataDirectory = (Join-Path $env:LOCALAPPDATA 'PharmaCore\data'),
    [switch]$Background,
    [ValidateRange(5,120)][int]$TimeoutSeconds = 30
)

$ErrorActionPreference = 'Stop'
$installRoot = [IO.Path]::GetFullPath($InstallDirectory)
$dataRoot = [IO.Path]::GetFullPath($DataDirectory)
if (-not $ApiDirectory) {
    $activePath = Join-Path $installRoot 'active-release.txt'
    if (Test-Path -LiteralPath $activePath) {
        $release = [IO.Path]::GetFullPath((Join-Path $installRoot (Get-Content -LiteralPath $activePath -Raw).Trim()))
        if (-not $release.StartsWith((Join-Path $installRoot 'releases') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Active release path escapes the installed releases directory.' }
        $ApiDirectory = Join-Path $release 'api'
    } else {
        $ApiDirectory = Join-Path $installRoot 'api'
    }
}
$apiRoot = [IO.Path]::GetFullPath($ApiDirectory)
$runtimeSecretPath = Join-Path $dataRoot 'runtime.connection.dpapi'
$runtimeSettingsPath = Join-Path $dataRoot 'runtime-settings.json'
if (-not (Test-Path -LiteralPath $runtimeSecretPath -PathType Leaf) -or -not (Test-Path -LiteralPath $runtimeSettingsPath -PathType Leaf)) {
    throw 'Runtime configuration is missing. Run Set-PharmaCoreConfiguration.ps1 first.'
}
$settings = Get-Content -LiteralPath $runtimeSettingsPath -Raw | ConvertFrom-Json
if ($settings.LegacyImportMode -notin @('PreCutover','PostCutover')) { throw 'Installed runtime legacy import mode is invalid.' }
$encryptedConnection = (Get-Content -LiteralPath $runtimeSecretPath -Raw).Trim()
$secureConnection = ConvertTo-SecureString -String $encryptedConnection
$pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureConnection)
try { $connectionString = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer); $secureConnection.Dispose() }

$required = @('PharmaCore.Api.exe','wwwroot\index.html')
foreach ($relative in $required) { if (-not (Test-Path -LiteralPath (Join-Path $apiRoot $relative) -PathType Leaf)) { throw "Release is missing required file '$relative'." } }
$manifestPath = Join-Path (Split-Path -Parent $apiRoot) 'release-manifest.json'
if (Test-Path -LiteralPath $manifestPath) {
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $relativeAssembly = [IO.Path]::GetRelativePath((Split-Path -Parent $apiRoot), (Join-Path $apiRoot 'PharmaCore.Api.exe')).Replace('\','/')
    $entry = @($manifest.Files | Where-Object { ([string]$_.Path).Replace('\','/') -eq $relativeAssembly } | Select-Object -First 1)
    if ($entry.Count -ne 1 -or (Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $apiRoot 'PharmaCore.Api.exe')).Hash -ne $entry[0].Sha256) { throw 'Installed API executable does not match its release manifest.' }
}

$origin = [string]$settings.Origin
$baseUri = [uri]$origin
if ($baseUri.Scheme -ne 'http' -or $baseUri.Host -notin @('127.0.0.1','localhost','[::1]')) { throw 'Local runtime origin must be loopback HTTP. Configure TLS and explicit network access before any LAN use.' }
$previous = @{}
try {
    foreach ($name in @('ConnectionStrings__PharmaCore','Frontend__Origin','Security__Csrf__AllowedOrigins__0','LegacyImport__Mode','ASPNETCORE_URLS','ASPNETCORE_ENVIRONMENT','PharmacyTime__TimeZoneId','Logging__File__Directory','Platform__BackupStatusPath')) { $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
    $env:ConnectionStrings__PharmaCore = $connectionString
    $env:Frontend__Origin = $origin
    $env:Security__Csrf__AllowedOrigins__0 = $origin
    $env:LegacyImport__Mode = [string]$settings.LegacyImportMode
    $env:ASPNETCORE_URLS = [string]$settings.ListenUrls
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    $env:PharmacyTime__TimeZoneId = [string]$settings.TimeZoneId
    $env:Logging__File__Directory = Join-Path $dataRoot 'logs'
    $env:Platform__BackupStatusPath = Join-Path $dataRoot 'backup-status.json'
    New-Item -ItemType Directory -Path $env:Logging__File__Directory -Force | Out-Null

    $pidPath = Join-Path $dataRoot 'api.pid'
    if (Test-Path -LiteralPath $pidPath) {
        $existingId = 0
        if ([int]::TryParse((Get-Content -LiteralPath $pidPath -Raw).Trim(), [ref]$existingId)) {
            $existing = Get-Process -Id $existingId -ErrorAction SilentlyContinue
            if ($existing) {
                $expectedExe = [IO.Path]::GetFullPath((Join-Path $apiRoot 'PharmaCore.Api.exe'))
                if (-not $existing.Path -or -not $existing.Path.Equals($expectedExe,[StringComparison]::OrdinalIgnoreCase)) { Remove-Item -LiteralPath $pidPath -Force }
                else {
                    try {
                        $listener = Get-NetTCPConnection -State Listen -LocalPort $baseUri.Port -ErrorAction SilentlyContinue | Where-Object { $_.OwningProcess -eq $existingId }
                        if (-not $listener) { throw 'PID does not own the configured listener.' }
                        Invoke-WebRequest -Uri ([uri]::new($origin, '/health')) -UseBasicParsing -TimeoutSec 3 | Out-Null
                        Write-Output "PHARMACORE_ALREADY_RUNNING=YES pid=$existingId origin=$origin"
                        return
                    } catch { throw "The installed PharmaCore process (PID $existingId) exists but its listener/health check failed. Stop and inspect it before starting another instance." }
                }
            }
        }
        Remove-Item -LiteralPath $pidPath -Force
    }

    $boundListener = Get-NetTCPConnection -State Listen -LocalPort $baseUri.Port -ErrorAction SilentlyContinue
    if ($boundListener) { throw "Port $($baseUri.Port) is already in use by PID $($boundListener[0].OwningProcess). PharmaCore will not start a second listener." }
    $watch = [Diagnostics.Stopwatch]::StartNew()
    if ($Background) {
        $process = Start-Process -FilePath (Join-Path $apiRoot 'PharmaCore.Api.exe') -WorkingDirectory $apiRoot -WindowStyle Hidden -PassThru
        Set-Content -LiteralPath $pidPath -Value $process.Id -Encoding ascii
        $healthy = $false
        while ($watch.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
            if ($process.HasExited) { throw "PharmaCore exited during startup with code $($process.ExitCode). Review logs under $dataRoot\logs." }
            try { Invoke-WebRequest -Uri ([uri]::new($origin, '/health')) -UseBasicParsing -TimeoutSec 2 | Out-Null; $healthy = $true; break } catch { Start-Sleep -Milliseconds 500 }
        }
        if (-not $healthy) { throw "PharmaCore did not become healthy within $TimeoutSeconds seconds. Review logs under $dataRoot\logs." }
        Write-Output "PHARMACORE_START=PASS pid=$($process.Id) origin=$origin startup_seconds=$([math]::Round($watch.Elapsed.TotalSeconds,1))"
    } else {
        Write-Output "Starting PharmaCore in the foreground at $origin. Press Ctrl+C to stop."
        & (Join-Path $apiRoot 'PharmaCore.Api.exe')
        if ($LASTEXITCODE -ne 0) { throw "PharmaCore exited with code $LASTEXITCODE." }
    }
} finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
    $connectionString = $null
}
