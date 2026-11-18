[CmdletBinding()]
param(
    [string]$InventoryPath,
    [string]$MatrixPath
)

$ErrorActionPreference = 'Stop'
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($InventoryPath)) { $InventoryPath = Join-Path $scriptRoot '..\docs\database\legacy-schema-inventory.md' }
if ([string]::IsNullOrWhiteSpace($MatrixPath)) { $MatrixPath = Join-Path $scriptRoot '..\docs\database\LEGACY_TABLE_COVERAGE_MATRIX.md' }

function Get-InventoryTables([string]$Path) {
    $lines = Get-Content -LiteralPath $Path
    $start = [Array]::IndexOf($lines, '## Tables')
    $end = [Array]::IndexOf($lines, '## Columns')
    if ($start -lt 0 -or $end -le $start) {
        throw "Could not locate the Tables section in $Path."
    }

    $lines[($start + 1)..($end - 1)] |
        Where-Object { $_ -match '^\| dbo \|' } |
        ForEach-Object {
            $parts = $_.Trim('|').Split('|')
            $parts[1].Trim()
        }
}

function Get-MatrixTables([string]$Path) {
    Get-Content -LiteralPath $Path |
        Where-Object { $_ -match '^\| `[^`]+` \|' } |
        ForEach-Object {
            if ($_ -match '^\| `([^`]+)` \|') { $Matches[1] }
        }
}

$inventory = @(Get-InventoryTables $InventoryPath)
$matrix = @(Get-MatrixTables $MatrixPath)
$duplicateMatrix = @($matrix | Group-Object | Where-Object Count -gt 1)
$missing = @($inventory | Where-Object { $_ -notin $matrix })
$unexpected = @($matrix | Where-Object { $_ -notin $inventory })

Write-Output "Inventory tables: $($inventory.Count)"
Write-Output "Matrix rows: $($matrix.Count)"

if ($inventory.Count -ne 113) {
    throw "Expected exactly 113 inventory tables, found $($inventory.Count)."
}
if ($matrix.Count -ne $inventory.Count) {
    throw "Coverage matrix row count does not match inventory count."
}
if ($duplicateMatrix.Count -gt 0) {
    throw "Duplicate matrix tables: $($duplicateMatrix.Name -join ', ')"
}
if ($missing.Count -gt 0) {
    throw "Missing matrix tables: $($missing -join ', ')"
}
if ($unexpected.Count -gt 0) {
    throw "Unexpected matrix tables: $($unexpected -join ', ')"
}

Write-Output 'Legacy table coverage: PASS (113 tables classified exactly once).'
