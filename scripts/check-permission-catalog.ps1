[CmdletBinding()]
param(
    [string]$CatalogPath,
    [string]$RolesPath,
    [string]$ReconciliationPath,
    [string[]]$RuntimeRoots
)

$ErrorActionPreference = 'Stop'
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($CatalogPath)) { $CatalogPath = Join-Path $scriptRoot '..\docs\modules\identity-access\03_AUTHORIZATION_AND_PERMISSION_CATALOG.md' }
if ([string]::IsNullOrWhiteSpace($RolesPath)) { $RolesPath = Join-Path $scriptRoot '..\docs\modules\identity-access\04_ROLES_AND_SCOPE.md' }
if ([string]::IsNullOrWhiteSpace($ReconciliationPath)) { $ReconciliationPath = Join-Path $scriptRoot '..\docs\modules\identity-access\12_PERMISSION_REFERENCE_RECONCILIATION.md' }
if ($null -eq $RuntimeRoots -or $RuntimeRoots.Count -eq 0) {
    $RuntimeRoots = @(
        (Join-Path $scriptRoot '..\backend\src'),
        (Join-Path $scriptRoot '..\backend\tests'),
        (Join-Path $scriptRoot '..\frontend\src')
    )
}
$catalogFile = (Resolve-Path -LiteralPath $CatalogPath).Path
$rolesFile = (Resolve-Path -LiteralPath $RolesPath).Path
$reconciliationFile = (Resolve-Path -LiteralPath $ReconciliationPath).Path
$codeRowPattern = '^\|\s*`([a-z][a-z0-9_-]*(?:\.[a-z0-9_-]+){1,3})`\s*\|'
# Permission references are quoted dotted string literals. Restricting the scan
# to literals avoids treating ordinary property access (for example, `rows.map`
# or `query.error`) as an undeclared permission.
$permissionLikePattern = '["'']([a-z][a-z0-9_-]*(?:\.[a-z0-9_-]+){1,3})["'']'

function Read-CatalogRows {
    param([string]$Path)

    $rows = [System.Collections.Generic.List[object]]::new()
    $insideCatalog = $false
    $section = ''
    foreach ($line in Get-Content -LiteralPath $Path) {
        if ($line -eq '## 4. Permission Catalog') {
            $insideCatalog = $true
            continue
        }
        if ($insideCatalog -and $line -match '^## 5\.') {
            break
        }
        if ($insideCatalog -and $line -match '^### 4\.\d+\s+(.+)$') {
            $section = $Matches[1].Trim()
            continue
        }
        if ($insideCatalog -and $line -match $codeRowPattern) {
            $parts = $line.Trim('|').Split('|') | ForEach-Object { $_.Trim() }
            $rows.Add([pscustomobject]@{
                Code       = $Matches[1]
                Section    = $section
                Sensitivity = if ($parts.Count -ge 4) { $parts[3].Trim('`') } else { '' }
            })
        }
    }
    return $rows
}

function Get-UniqueCodesFromFile {
    param([string]$Path)
    $found = [System.Collections.Generic.List[string]]::new()
    foreach ($line in Get-Content -LiteralPath $Path) {
        if ($line -match $codeRowPattern) { $found.Add($Matches[1]) }
    }
    return $found
}

$rows = Read-CatalogRows -Path $catalogFile
if ($rows.Count -eq 0) { throw "No canonical permission rows found in $catalogFile" }

$duplicates = $rows | Group-Object Code | Where-Object Count -gt 1
if ($duplicates) {
    throw ('Duplicate canonical permission code(s): ' + (($duplicates | ForEach-Object Name) -join ', '))
}

$codes = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($row in $rows) { [void]$codes.Add($row.Code) }

$moduleCounts = @{}
foreach ($row in $rows) {
    $module = ($row.Code -split '\.')[0]
    if (-not $moduleCounts.ContainsKey($module)) { $moduleCounts[$module] = 0 }
    $moduleCounts[$module]++
}

$catalogLines = Get-Content -LiteralPath $catalogFile
$moduleTotalMismatches = [System.Collections.Generic.List[string]]::new()
$currentSection = ''
$currentSectionCount = 0
foreach ($line in $catalogLines) {
    if ($line -match '^### 4\.\d+\s+(.+)$') {
        $currentSection = $Matches[1].Trim()
        $currentSectionCount = 0
        continue
    }
    if ($currentSection -and $line -match $codeRowPattern) {
        $currentSectionCount++
        continue
    }
    if ($currentSection -and $line -match '^\*\*Module total:\s*(\d+)\*\*') {
        if ([int]$Matches[1] -ne $currentSectionCount) {
            $moduleTotalMismatches.Add("$currentSection expected $($Matches[1]) but contains $currentSectionCount")
        }
        $currentSection = ''
    }
}
if ($moduleTotalMismatches.Count -gt 0) { throw ('Module total mismatch: ' + ($moduleTotalMismatches -join '; ')) }

$summaryTotal = $null
foreach ($line in $catalogLines) {
    if ($line -match '^\|\s*\*\*TOTAL\*\*\s*\|\s*\*\*(\d+)\*\*\s*\|') {
        $summaryTotal = [int]$Matches[1]
        break
    }
}
if ($null -eq $summaryTotal -or $summaryTotal -ne $rows.Count) {
    throw "Catalog summary total does not equal derived row count. Summary=$summaryTotal Derived=$($rows.Count)"
}

$roles = Get-UniqueCodesFromFile -Path $rolesFile
$invalidRoleReferences = $roles | Where-Object { -not $codes.Contains($_) }
if ($invalidRoleReferences) {
    throw ('Role-permission reference(s) outside canonical catalog: ' + (($invalidRoleReferences | Sort-Object -Unique) -join ', '))
}

$reconciliationAliases = @(
    'cash.view', 'cash.close', 'reports.financial.export', 'employees.records.view',
    'identity.users.manage', 'identity.roles.manage', 'inventory.products.edit',
    'purchases.suppliers.view', 'sales.invoices.edit', 'settings.system.edit',
    'identity.accounts.suspend', 'identity.accounts.deactivate', 'module.resource.action',
    'pharmacore.bootstrap.seed_admin'
)
$reconciliationText = Get-Content -Raw -LiteralPath $reconciliationFile
foreach ($alias in $reconciliationAliases) {
    if ($reconciliationText -notmatch [regex]::Escape($alias)) {
        throw "Expected alias/non-permission reference is missing from reconciliation document: $alias"
    }
}

$catalogModules = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($row in $rows) { [void]$catalogModules.Add(($row.Code -split '\.')[0]) }

$runtimeFiles = foreach ($root in $RuntimeRoots) {
    if (Test-Path -LiteralPath $root) {
        Get-ChildItem -LiteralPath $root -Recurse -File -Include *.cs,*.ts,*.tsx,*.js,*.jsx |
            Where-Object {
                $_.Extension -in @('.cs', '.ts', '.tsx', '.js', '.jsx') -and
                $_.FullName -notmatch '[\\/](node_modules|bin|obj|dist|build|coverage)[\\/]'
            }
    }
}
$runtimeViolations = [System.Collections.Generic.List[string]]::new()
foreach ($file in $runtimeFiles) {
    $sourceText = Get-Content -Raw -LiteralPath $file.FullName
    if ($null -eq $sourceText) { $sourceText = '' }
    foreach ($match in [regex]::Matches($sourceText, $permissionLikePattern)) {
        $candidate = $match.Groups[1].Value
        $candidateModule = ($candidate -split '\.')[0]
        $isQueryProperty = $candidate -match '\.(data|refetch)(\.|$)'
        if ($catalogModules.Contains($candidateModule) -and -not $codes.Contains($candidate) -and -not $isQueryProperty -and $candidate -notin @('module.resource.action', 'platform.api', 'platform.types')) {
            $runtimeViolations.Add("$($file.FullName): $candidate")
        }
    }
}
if ($runtimeViolations.Count -gt 0) { throw ('Runtime permission reference(s) outside canonical catalog: ' + ($runtimeViolations -join '; ')) }

$compactCount = @($rows | Where-Object { (($_.Code -split '\.').Count) -eq 2 }).Count
$threePartCount = $rows.Count - $compactCount
Write-Output "PERMISSION_CATALOG_CHECK=PASS"
Write-Output "CANONICAL_ROWS=$($rows.Count)|UNIQUE=$($codes.Count)|THREE_PART=$threePartCount|COMPACT_TWO_PART=$compactCount"
Write-Output ('MODULE_COUNTS=' + (($moduleCounts.GetEnumerator() | Sort-Object Name | ForEach-Object { "$($_.Name):$($_.Value)" }) -join ','))
Write-Output "ROLE_REFERENCE_ROWS=$($roles.Count)|ROLE_REFERENCE_UNIQUE=$(@($roles | Sort-Object -Unique).Count)"
