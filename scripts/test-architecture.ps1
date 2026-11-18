$ErrorActionPreference = 'Stop'

$checkScript = Join-Path $PSScriptRoot 'check-architecture.ps1'
$fixtureRoot = Join-Path ([System.IO.Path]::GetTempPath()) "pharmacore-architecture-$([Guid]::NewGuid())"
$psExe = if (Get-Command pwsh -ErrorAction SilentlyContinue) { 'pwsh' } else { 'powershell' }

function Write-FixtureFile([string]$RelativePath, [string]$Content) {
    $path = Join-Path $fixtureRoot $RelativePath
    New-Item -ItemType Directory -Force -Path (Split-Path $path) | Out-Null
    [System.IO.File]::WriteAllText($path, $Content)
}

function Assert-ArchitectureRejects([string]$Description) {
    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'SilentlyContinue'
    $output = & $psExe -NoProfile -File $checkScript -RootPath $fixtureRoot 2>&1 | Out-String
    $code = $LASTEXITCODE
    $ErrorActionPreference = $prev
    if ($code -eq 0) {
        throw "Architecture check unexpectedly accepted fixture: $Description"
    }
}

function Assert-ArchitectureAccepts([string]$Description) {
    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'SilentlyContinue'
    $output = & $psExe -NoProfile -File $checkScript -RootPath $fixtureRoot 2>&1 | Out-String
    $code = $LASTEXITCODE
    $ErrorActionPreference = $prev
    if ($code -ne 0) {
        throw "Architecture check unexpectedly rejected fixture: $Description. Error: $output"
    }
}

try {
    Write-FixtureFile 'frontend/src/common/components/ui/placeholder.tsx' 'export function Placeholder() { return null }'
    Write-FixtureFile 'frontend/src/modules/platform/components/PlatformWidget.tsx' "import { Service } from '@/modules/sales/services/service'`nexport const PlatformWidget = Service"
    Write-FixtureFile 'frontend/src/modules/sales/services/service.ts' 'export const Service = {}'
    Assert-ArchitectureRejects 'alias import from another module private service'

    Remove-Item -LiteralPath (Join-Path $fixtureRoot 'frontend/src/modules/platform/components/PlatformWidget.tsx')
    Write-FixtureFile 'frontend/src/modules/platform/components/PlatformWidget.tsx' "import { Service } from '../../sales/services/service'`nexport const PlatformWidget = Service"
    Assert-ArchitectureRejects 'relative import from another module private service'

    Remove-Item -LiteralPath (Join-Path $fixtureRoot 'frontend/src/modules/platform/components/PlatformWidget.tsx')
    Write-FixtureFile 'frontend/src/app/a.ts' "import './b'"
    Write-FixtureFile 'frontend/src/app/b.ts' "import './a'"
    Assert-ArchitectureRejects 'circular frontend dependency'

    Write-FixtureFile 'backend/src/PharmaCore.Api/Common/BadCommon.cs' 'using PharmaCore.Api.Modules.Platform.Services;'
    Assert-ArchitectureRejects 'Common dependency on a module implementation'

    Remove-Item -LiteralPath (Join-Path $fixtureRoot 'backend/src/PharmaCore.Api/Common/BadCommon.cs')
    Remove-Item -LiteralPath (Join-Path $fixtureRoot 'frontend/src/app/a.ts')
    Remove-Item -LiteralPath (Join-Path $fixtureRoot 'frontend/src/app/b.ts')
    Remove-Item -LiteralPath (Join-Path $fixtureRoot 'frontend/src/modules/sales/services/service.ts')

    Write-FixtureFile 'backend/unauthorized.bak' 'dummy backup content'
    Assert-ArchitectureRejects 'legacy backup file outside docs/old_database'

    Remove-Item -LiteralPath (Join-Path $fixtureRoot 'backend/unauthorized.bak')
    Write-FixtureFile 'docs/old_database_evil/sample.bak' 'dummy backup content'
    Assert-ArchitectureRejects 'legacy backup file in a sibling path with the approved directory prefix'

    Remove-Item -LiteralPath (Join-Path $fixtureRoot 'docs/old_database_evil/sample.bak')
    Write-FixtureFile 'docs/old_database/sample.bak' 'dummy backup content'
    # Base minimal skeleton for valid check
    Write-FixtureFile 'backend/src/PharmaCore.Api/Modules/Platform/DependencyInjection.cs' '// di'
    Assert-ArchitectureAccepts 'legacy backup file inside safe docs/old_database location'

    Write-Output 'Architecture violation fixtures were rejected as expected.'
}
finally {
    if (Test-Path -LiteralPath $fixtureRoot) {
        Remove-Item -LiteralPath $fixtureRoot -Recurse -Force
    }
}
