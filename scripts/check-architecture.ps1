[CmdletBinding()]
param(
    [string]$RootPath
)

$ErrorActionPreference = 'Stop'

$repoRoot = if ($RootPath) {
    (Resolve-Path -LiteralPath $RootPath).Path
} else {
    (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
}

function Get-RelativePath([string]$BasePath, [string]$TargetPath) {
    $baseFull = [System.IO.Path]::GetFullPath($BasePath).TrimEnd('\', '/') + '\'
    $targetFull = [System.IO.Path]::GetFullPath($TargetPath)
    $baseUri = [System.Uri]::new($baseFull)
    $targetUri = [System.Uri]::new($targetFull)
    return [System.Uri]::UnescapeDataString($baseUri.MakeRelativeUri($targetUri).ToString()).Replace('/', '\')
}

function Get-SourceFiles([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        return @()
    }

    $files = [System.Collections.Generic.List[System.IO.FileInfo]]::new()
    foreach ($filePath in [System.IO.Directory]::EnumerateFiles($Path, '*', [System.IO.SearchOption]::AllDirectories)) {
        $file = [System.IO.FileInfo]::new($filePath)
        if ($file.Extension -in '.cs', '.ts', '.tsx', '.js', '.jsx') {
            $files.Add($file)
        }
    }

    return $files.ToArray()
}

function Get-RepositoryFiles([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        return @()
    }

    # Do not walk Git internals, build output, or dependency trees. The scan still
    # includes source locations and the approved docs/old_database directory,
    # including untracked files, so the legacy-artifact gate remains effective.
    $excludedDirectoryNames = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($name in '.git', 'bin', 'obj', 'node_modules') {
        [void]$excludedDirectoryNames.Add($name)
    }

    $files = [System.Collections.Generic.List[System.IO.FileInfo]]::new()
    $pending = [System.Collections.Generic.Queue[string]]::new()
    $pending.Enqueue([System.IO.Path]::GetFullPath($Path))

    while ($pending.Count -gt 0) {
        $current = $pending.Dequeue()

        foreach ($filePath in [System.IO.Directory]::EnumerateFiles($current)) {
            $files.Add([System.IO.FileInfo]::new($filePath))
        }

        foreach ($directoryPath in [System.IO.Directory]::EnumerateDirectories($current)) {
            $directory = [System.IO.DirectoryInfo]::new($directoryPath)
            if ($directory.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
                continue
            }
            if (-not $excludedDirectoryNames.Contains($directory.Name)) {
                $pending.Enqueue($directory.FullName)
            }
        }
    }

    return $files.ToArray()
}

function Assert-Condition([bool]$Condition, [string]$Message) {
    if (-not $Condition) {
        throw $Message
    }
}

$apiRoot = Join-Path $repoRoot 'backend/src/PharmaCore.Api'
$moduleRoot = Join-Path $apiRoot 'Modules'
$commonRoot = Join-Path $apiRoot 'Common'

$rootControllers = Join-Path $apiRoot 'Controllers'
$rootControllerFiles = Get-SourceFiles $rootControllers | Where-Object { $_.Name -like '*Controller.cs' }
Assert-Condition ($rootControllerFiles.Count -eq 0) 'Root-level backend Controllers are not allowed; controllers belong to modules.'

$backendFiles = Get-SourceFiles $apiRoot
foreach ($controller in ($backendFiles | Where-Object { $_.Name -like '*Controller.cs' })) {
    Assert-Condition ($controller.FullName -match '\\Modules\\[^\\]+\\Controllers\\') "Controller '$($controller.FullName)' is outside its owning module."
}

$safeBackupDir = [System.IO.Path]::GetFullPath((Join-Path $repoRoot 'docs/old_database')).TrimEnd('\', '/') + [System.IO.Path]::DirectorySeparatorChar
$legacyFiles = Get-RepositoryFiles $repoRoot |
    Where-Object { $_.Extension -in '.bak', '.mdf', '.ldf' }

foreach ($file in $legacyFiles) {
    $fullPath = [System.IO.Path]::GetFullPath($file.FullName)
    # The separator is part of the prefix so docs/old_database_evil cannot be
    # accepted as a sibling of the approved docs/old_database directory.
    $isInSafeDir = $fullPath.StartsWith($safeBackupDir, [System.StringComparison]::OrdinalIgnoreCase)
    Assert-Condition $isInSafeDir "Legacy database artifacts must only reside in 'docs/old_database/': $($file.FullName)"

    if (Test-Path -LiteralPath (Join-Path $repoRoot '.git') -PathType Container) {
        $relPath = if ($file.FullName.StartsWith($repoRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
            $file.FullName.Substring($repoRoot.Length).TrimStart('\', '/').Replace('\', '/')
        } else {
            $file.Name
        }
        $tracked = & git -C $repoRoot ls-files -- $relPath 2>$null
        Assert-Condition ([string]::IsNullOrWhiteSpace($tracked)) "Legacy database artifact must not be tracked by Git: $($file.FullName)"
    }
}

foreach ($commonFile in (Get-SourceFiles $commonRoot)) {
    $content = Get-Content -LiteralPath $commonFile.FullName -Raw
    Assert-Condition ($content -notmatch 'PharmaCore\.Api\.Modules\.') "Common file '$($commonFile.FullName)' depends on a business module."
}

foreach ($moduleDirectory in (Get-ChildItem -LiteralPath $moduleRoot -Directory -ErrorAction SilentlyContinue)) {
    $diFile = Join-Path $moduleDirectory.FullName 'DependencyInjection.cs'
    Assert-Condition (Test-Path -LiteralPath $diFile -PathType Leaf) "Module '$($moduleDirectory.Name)' must expose DependencyInjection.cs."

    foreach ($moduleFile in (Get-SourceFiles $moduleDirectory.FullName)) {
        $sourceModule = $moduleDirectory.Name
        $content = Get-Content -LiteralPath $moduleFile.FullName -Raw
        foreach ($privateImport in [regex]::Matches($content, 'PharmaCore\.Api\.Modules\.([A-Za-z0-9_]+)\.(Controllers|Repositories|Services)(?:\.|;|\s)')) {
            $importedModule = $privateImport.Groups[1].Value
            Assert-Condition ($importedModule -eq $sourceModule) "Module '$sourceModule' imports private implementation code from module '$importedModule'."
        }
    }
}

$frontendRoot = Join-Path $repoRoot 'frontend/src'
$frontendModulesRoot = Join-Path $frontendRoot 'modules'
$frontendUiRoot = Join-Path $frontendRoot 'common/components/ui'
$oldFrontendUiRoot = Join-Path $frontendRoot 'components/ui'
Assert-Condition ((Get-SourceFiles $oldFrontendUiRoot).Count -eq 0) 'Shared UI components must live under frontend/src/common/components/ui.'
Assert-Condition (Test-Path -LiteralPath $frontendUiRoot -PathType Container) 'The shared frontend UI directory is missing.'

function Resolve-FrontendImport([System.IO.FileInfo]$Importer, [string]$Specifier) {
    if ($Specifier.StartsWith('@/')) {
        $candidate = Join-Path $frontendRoot $Specifier.Substring(2)
    } elseif ($Specifier.StartsWith('./') -or $Specifier.StartsWith('../')) {
        $candidate = Join-Path $Importer.DirectoryName $Specifier
    } else {
        return $null
    }

    $candidates = @($candidate)
    if ([string]::IsNullOrEmpty([System.IO.Path]::GetExtension($candidate))) {
        $candidates += "$candidate.ts", "$candidate.tsx", "$candidate.js", "$candidate.jsx", (Join-Path $candidate 'index.ts'), (Join-Path $candidate 'index.tsx')
    }

    foreach ($path in $candidates) {
        if (Test-Path -LiteralPath $path -PathType Leaf) {
            return (Get-Item -LiteralPath $path).FullName
        }
    }

    return $null
}

$frontendFiles = Get-SourceFiles $frontendRoot
$frontendGraph = @{}
foreach ($frontendFile in $frontendFiles) {
    $frontendGraph[$frontendFile.FullName] = [System.Collections.Generic.List[string]]::new()
}

foreach ($frontendFile in $frontendFiles) {
    $relativeToModules = Get-RelativePath $frontendModulesRoot $frontendFile.FullName
    $pathParts = $relativeToModules -split '[\\/]'
    $sourceModule = if ($pathParts.Count -gt 1 -and $pathParts[0] -notin '.', '..') { $pathParts[0] } else { $null }
    $content = Get-Content -LiteralPath $frontendFile.FullName -Raw

    $importPattern = @'
(?:from\s+|import\s+(?:\(\s*)?)['"]([^'"]+)['"]
'@
    foreach ($importMatch in [regex]::Matches($content, $importPattern.Trim())) {
        $specifier = $importMatch.Groups[1].Value
        $resolved = Resolve-FrontendImport $frontendFile $specifier
        if ($resolved -and $frontendGraph.ContainsKey($resolved)) {
            $frontendGraph[$frontendFile.FullName].Add($resolved)
        }

        if (-not $sourceModule) {
            continue
        }

        $importedModule = $null
        $privateArea = $null
        if ($specifier -match '^@/modules/([^/]+)/(components|hooks|services|types|pages)(?:/|$)') {
            $importedModule = $Matches[1]
            $privateArea = $Matches[2]
        } elseif ($resolved -and $resolved.StartsWith($frontendModulesRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
            $relativeImport = (Get-RelativePath $frontendModulesRoot $resolved) -split '[\\/]'
            if ($relativeImport.Count -gt 2 -and $relativeImport[1] -in 'components', 'hooks', 'services', 'types', 'pages') {
                $importedModule = $relativeImport[0]
                $privateArea = $relativeImport[1]
            }
        }

        if ($importedModule -and $importedModule -ne $sourceModule) {
            throw "Frontend module '$sourceModule' imports private '$privateArea' code from module '$importedModule'."
        }
    }
}

$visitState = @{}
function Visit-FrontendNode([string]$Node, [System.Collections.Generic.List[string]]$Path) {
    if ($visitState[$Node] -eq 1) {
        throw "Circular frontend dependency detected: $($Path -join ' -> ') -> $Node"
    }
    if ($visitState[$Node] -eq 2) {
        return
    }

    $visitState[$Node] = 1
    $nextPath = [System.Collections.Generic.List[string]]::new($Path)
    $nextPath.Add($Node)
    foreach ($neighbor in $frontendGraph[$Node]) {
        Visit-FrontendNode $neighbor $nextPath
    }
    $visitState[$Node] = 2
}

foreach ($frontendFile in $frontendFiles) {
    Visit-FrontendNode $frontendFile.FullName ([System.Collections.Generic.List[string]]::new())
}

Write-Output 'PharmaCore architecture checks passed.'
