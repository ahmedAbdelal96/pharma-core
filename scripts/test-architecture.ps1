$ErrorActionPreference = 'Stop'

$checkScript = Join-Path $PSScriptRoot 'check-architecture.ps1'
$fixtureRoot = Join-Path ([System.IO.Path]::GetTempPath()) "pharmacore-architecture-$([Guid]::NewGuid())"

function Write-FixtureFile([string]$RelativePath, [string]$Content) {
    $path = Join-Path $fixtureRoot $RelativePath
    New-Item -ItemType Directory -Force -Path (Split-Path $path) | Out-Null
    [System.IO.File]::WriteAllText($path, $Content)
}

function Assert-ArchitectureRejects([string]$Description) {
    $output = & pwsh -NoProfile -File $checkScript -RootPath $fixtureRoot 2>&1
    if ($LASTEXITCODE -eq 0) {
        throw "Architecture check unexpectedly accepted fixture: $Description"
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

    Write-Output 'Architecture violation fixtures were rejected as expected.'
}
finally {
    if (Test-Path -LiteralPath $fixtureRoot) {
        Remove-Item -LiteralPath $fixtureRoot -Recurse -Force
    }
}
