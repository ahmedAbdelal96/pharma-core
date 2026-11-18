[CmdletBinding()]
param(
    [string]$MatrixPath,
    [string]$OwnershipPath
)

$ErrorActionPreference = 'Stop'
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($MatrixPath)) { $MatrixPath = Join-Path $scriptRoot '..\docs\database\LEGACY_TABLE_COVERAGE_MATRIX.md' }
if ([string]::IsNullOrWhiteSpace($OwnershipPath)) { $OwnershipPath = Join-Path $scriptRoot '..\docs\database\LEGACY_OWNERSHIP_ACCOUNTABILITY.md' }

$matrixRows = @(Get-Content -LiteralPath $MatrixPath | Where-Object { $_ -match '^\| `[^`]+` \|' })
$ownershipText = Get-Content -Raw -LiteralPath $OwnershipPath
$compositeTables = [System.Collections.Generic.List[string]]::new()
foreach ($row in $matrixRows) {
    $parts = $row.Trim('|').Split('|') | ForEach-Object { $_.Trim() }
    if ($parts.Count -ge 4 -and $parts[3] -match '\+') {
        [void]$compositeTables.Add($parts[0].Trim('`'))
    }
}
if ($matrixRows.Count -ne 113) { throw "Expected 113 matrix rows, found $($matrixRows.Count)." }
if ($compositeTables.Count -ne 53) { throw "Expected 53 composite candidate-owner rows, found $($compositeTables.Count)." }
$missing = @($compositeTables | Where-Object { $ownershipText -notmatch [regex]::Escape("``$_``") })
if ($missing.Count -gt 0) { throw "Composite ownership rows missing from accountability review: $($missing -join ', ')" }
Write-Output "LEGACY_OWNERSHIP_CHECK=PASS"
Write-Output "MATRIX_ROWS=$($matrixRows.Count)|COMPOSITE_ROWS=$($compositeTables.Count)|REVIEWED=TRUE"
