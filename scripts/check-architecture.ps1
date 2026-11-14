$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$rootControllers = Join-Path $repoRoot 'backend/src/PharmaCore.Api/Controllers'
$rootControllerFiles = if (Test-Path -LiteralPath $rootControllers) { Get-ChildItem -LiteralPath $rootControllers -File -Recurse } else { @() }
if ($rootControllerFiles) {
    throw "Root-level backend Controllers folder is not allowed; controllers belong to modules."
}

$trackedLegacyFiles = Get-ChildItem -LiteralPath $repoRoot -Recurse -File -Force |
    Where-Object { $_.Extension -in '.bak', '.mdf', '.ldf' -and $_.FullName -notmatch '\\bin\\|\\obj\\|\\node_modules\\' }
if ($trackedLegacyFiles) {
    throw "Legacy database artifacts must not be present in the repository: $($trackedLegacyFiles.FullName -join ', ')"
}

$moduleFiles = Get-ChildItem -LiteralPath (Join-Path $repoRoot 'frontend/src/modules') -Recurse -File |
    Where-Object { $_.Extension -in '.ts', '.tsx' }
foreach ($moduleFile in $moduleFiles) {
    $sourceModule = [regex]::Match($moduleFile.FullName, 'frontend\\src\\modules\\([^\\]+)').Groups[1].Value
    $content = Get-Content -LiteralPath $moduleFile.FullName -Raw
    $privateImports = [regex]::Matches($content, '@/modules/([^/]+)/(components|hooks|services|types|pages)/')
    foreach ($privateImport in $privateImports) {
        if ($privateImport.Groups[1].Value -ne $sourceModule) {
            throw "Frontend module '$sourceModule' imports private files from '$($privateImport.Groups[1].Value)'."
        }
    }
}

Write-Output 'PharmaCore architecture checks passed.'
