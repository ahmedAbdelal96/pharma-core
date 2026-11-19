[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$required = @(
    'docs/architecture/FINAL_ARCHITECTURE_REVIEW.md',
    'docs/architecture/CROSS_MODULE_CONTRACT_MATRIX.md',
    'docs/product/OWNER_DECISION_PACK.md',
    'docs/product/MVP_AND_IMPLEMENTATION_PLAN.md',
    'docs/database/MIGRATION_CUTOVER_READINESS_MATRIX.md',
    'docs/database/LEGACY_OWNERSHIP_ACCOUNTABILITY.md'
)
foreach ($relative in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $repoRoot $relative))) { throw "Required final review document is missing: $relative" }
}

$decisionText = Get-Content -Raw -LiteralPath (Join-Path $repoRoot 'docs/decisions/DECISION_REGISTER.md')
$decisionIds = [regex]::Matches($decisionText, '(?m)^\|\s*(D-\d+)\s*\|') | ForEach-Object { $_.Groups[1].Value }
$duplicates = @($decisionIds | Group-Object | Where-Object Count -gt 1)
if ($duplicates.Count -gt 0) { throw "Duplicate decision IDs: $($duplicates.Name -join ', ')" }
if ($decisionIds.Count -ne 116) { throw "Expected 116 decision rows, found $($decisionIds.Count)." }
if ('D-100' -notin $decisionIds -or 'D-116' -notin $decisionIds) { throw 'Final review decision range D-100..D-116 is incomplete.' }

$docsToCheck = $required + @('docs/README.md', 'docs/product/DISCOVERY_AND_DELIVERY_ROADMAP.md', 'docs/decisions/DECISION_REGISTER.md')
$missingLinks = [System.Collections.Generic.List[string]]::new()
foreach ($relative in $docsToCheck) {
    $file = Join-Path $repoRoot $relative
    $directory = Split-Path -Parent $file
    $text = Get-Content -Raw -LiteralPath $file
    foreach ($match in [regex]::Matches($text, '\]\(([^)]+)\)')) {
        $target = $match.Groups[1].Value.Trim('<>')
        if ([string]::IsNullOrWhiteSpace($target) -or $target.StartsWith('#') -or $target -match '^(https?|mailto):') { continue }
        $target = $target.Split('#')[0]
        if ([string]::IsNullOrWhiteSpace($target)) { continue }
        $resolved = [System.IO.Path]::GetFullPath((Join-Path $directory $target))
        if (-not (Test-Path -LiteralPath $resolved)) { [void]$missingLinks.Add("$relative -> $target") }
    }
}
if ($missingLinks.Count -gt 0) { throw ('Broken final-review documentation link(s): ' + ($missingLinks -join '; ')) }

Write-Output 'FINAL_REVIEW_CHECK=PASS'
Write-Output "DECISION_ROWS=$($decisionIds.Count)|UNIQUE=$(@($decisionIds | Sort-Object -Unique).Count)"
Write-Output "REQUIRED_DOCS=$($required.Count)|LINK_SCAN=PASS"
