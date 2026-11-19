[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ('pharmacore-review-guards-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempDir | Out-Null
try {
    $matrix = Join-Path $tempDir 'matrix.md'
    $ownership = Join-Path $tempDir 'ownership.md'
    Copy-Item (Join-Path $repoRoot 'docs/database/LEGACY_TABLE_COVERAGE_MATRIX.md') $matrix
    Copy-Item (Join-Path $repoRoot 'docs/database/LEGACY_OWNERSHIP_ACCOUNTABILITY.md') $ownership
    $ownershipText = Get-Content -Raw $ownership
    $ownershipText = $ownershipText -replace '`barcode_temp`', '`removed_table`'
    Set-Content -LiteralPath $ownership -Value $ownershipText -Encoding UTF8
    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $ownershipOutput = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot 'scripts/check-legacy-ownership.ps1') -MatrixPath $matrix -OwnershipPath $ownership 2>&1 }
    finally { $ErrorActionPreference = $previousErrorAction }
    if (($ownershipOutput -join "`n") -notmatch 'Composite ownership rows missing') { throw 'Ownership guard accepted a missing composite-table review.' }

    $catalog = Join-Path $tempDir 'catalog.md'
    Copy-Item (Join-Path $repoRoot 'docs/modules/identity-access/03_AUTHORIZATION_AND_PERMISSION_CATALOG.md') $catalog
    $catalogText = Get-Content -Raw $catalog
    $catalogText = $catalogText -replace '\|\s*\*\*TOTAL\*\*\s*\|\s*\*\*80\*\*\s*\|', '| **TOTAL** | **79** |'
    Set-Content -LiteralPath $catalog -Value $catalogText -Encoding UTF8
    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $permissionOutput = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $repoRoot 'scripts/check-permission-catalog.ps1') -CatalogPath $catalog -RolesPath (Join-Path $repoRoot 'docs/modules/identity-access/04_ROLES_AND_SCOPE.md') -ReconciliationPath (Join-Path $repoRoot 'docs/modules/identity-access/12_PERMISSION_REFERENCE_RECONCILIATION.md') -RuntimeRoots $tempDir 2>&1 }
    finally { $ErrorActionPreference = $previousErrorAction }
    if (($permissionOutput -join "`n") -notmatch 'Catalog summary total does not equal derived row count') { throw 'Permission guard accepted a catalog total mismatch.' }

    Write-Output 'REVIEW_GUARD_NEGATIVE_FIXTURES=PASS'
    Write-Output 'OWNERSHIP_MISSING_ROW=REJECTED'
    Write-Output 'PERMISSION_TOTAL_MISMATCH=REJECTED'
    exit 0
}
finally {
    if (Test-Path -LiteralPath $tempDir) { Remove-Item -LiteralPath $tempDir -Recurse -Force }
}
