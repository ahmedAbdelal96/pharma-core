[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReleaseDirectory,
    [string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\PharmaCore'),
    [switch]$ConfigureRuntime
)

$ErrorActionPreference = 'Stop'
$source = [IO.Path]::GetFullPath($ReleaseDirectory)
$root = [IO.Path]::GetFullPath($InstallDirectory)
$manifestPath = Join-Path $source 'release-manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) { throw 'Release manifest was not found. Extract the validated PharmaCore release archive first.' }
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.Product -ne 'PharmaCore' -or $manifest.SelfContained -ne $true -or $manifest.RuntimeIdentifier -ne 'win-x64') { throw 'Release manifest is not a self-contained PharmaCore win-x64 package.' }
if ([string]$manifest.Commit -notmatch '^[0-9a-f]{40}$') { throw 'Release manifest commit is invalid.' }
foreach ($file in $manifest.Files) {
    $path = [IO.Path]::GetFullPath((Join-Path $source ([string]$file.Path)))
    if (-not $path.StartsWith($source + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Release manifest contains a path outside the package.' }
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Release file is missing: $($file.Path)" }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash -ne [string]$file.Sha256) { throw "Release file hash does not match: $($file.Path)" }
}
$releaseName = [string]$manifest.Commit
$releasesRoot = Join-Path $root 'releases'
$destination = Join-Path $releasesRoot $releaseName
if (Test-Path -LiteralPath $destination) { throw 'This release is already installed. Use the update workflow.' }
$available = (Get-Volume -DriveLetter ([IO.Path]::GetPathRoot($root).Substring(0,1))).SizeRemaining
$required = [long](($manifest.Files | Measure-Object -Property Bytes -Sum).Sum * 1.3)
if ($available -lt $required) { throw "Insufficient space for the release. Required approximately $required bytes." }
New-Item -ItemType Directory -Path $releasesRoot -Force | Out-Null
New-Item -ItemType Directory -Path $destination | Out-Null
Get-ChildItem -LiteralPath $source -Force | Copy-Item -Destination $destination -Recurse -Force
Set-Content -LiteralPath (Join-Path $root 'active-release.txt') -Value (Join-Path 'releases' $releaseName) -Encoding ascii
$dataRoot = Join-Path $env:LOCALAPPDATA 'PharmaCore\data'
New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Desktop')) 'PharmaCore.lnk'
$pwshCandidates = @(
    (Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps\pwsh.exe'),
    (Join-Path $env:ProgramFiles 'PowerShell\7\pwsh.exe')
)
$pwshPath = $pwshCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not $pwshPath) { throw 'PowerShell 7 is required. Install it from Microsoft, then run the installer again.' }
$pwshVersion = & $pwshPath -NoLogo -NoProfile -Command '$PSVersionTable.PSVersion.ToString()'
if ($LASTEXITCODE -ne 0 -or [version]$pwshVersion -lt [version]'7.0') { throw 'The installed PowerShell 7 executable failed its version check.' }
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $pwshPath
$openScript = Join-Path $destination 'ops\Open-PharmaCore.ps1'
$shortcut.Arguments = "-NoProfile -ExecutionPolicy RemoteSigned -File `"$openScript`" -InstallDirectory `"$root`" -DataDirectory `"$dataRoot`""
$shortcut.WorkingDirectory = $destination
$shortcut.Description = 'Start PharmaCore and open its local browser application'
$shortcut.Save()
Write-Output "INSTALL=PASS commit=$releaseName install=$destination shortcut=$shortcutPath data=$dataRoot"
if ($ConfigureRuntime) { & (Join-Path $destination 'ops\Set-PharmaCoreConfiguration.ps1') -DataDirectory $dataRoot }
