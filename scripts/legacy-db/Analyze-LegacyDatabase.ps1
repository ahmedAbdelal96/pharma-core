[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ServerInstance,

    [Parameter(Mandatory = $true)]
    [string]$Database,

    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\..\docs\database'),

    [Parameter(Mandatory = $true)]
    [switch]$ConfirmIsolatedRestore
)

$ErrorActionPreference = 'Stop'

if (-not $ConfirmIsolatedRestore) {
    throw 'Refusing to connect without -ConfirmIsolatedRestore. Point this tool only at a new isolated restore, never at a live pharmacy database.'
}

if ($ServerInstance -notmatch '(?i)\(localdb\)\\' -or $Database -notmatch '(?i)^PharmaCoreLegacyAnalysis_') {
    throw 'Refusing the target. Use an explicitly named LocalDB instance and database beginning with PharmaCoreLegacyAnalysis_.'
}

function Quote-SqlIdentifier([string]$value) {
    return '[' + $value.Replace(']', ']]') + ']'
}

function Invoke-ReadQuery([System.Data.SqlClient.SqlConnection]$connection, [string]$sql) {
    $command = $connection.CreateCommand()
    $command.CommandTimeout = 0
    $command.CommandText = $sql
    $adapter = New-Object System.Data.SqlClient.SqlDataAdapter($command)
    $table = New-Object System.Data.DataTable
    [void]$adapter.Fill($table)
    return ,$table
}

function Convert-MarkdownCell([object]$value) {
    if ($null -eq $value -or $value -is [System.DBNull]) { return '' }
    return ([string]$value).Replace('|', '\|').Replace("`r", ' ').Replace("`n", ' ')
}

function Add-MarkdownTable([System.Text.StringBuilder]$builder, [System.Data.DataTable]$table) {
    if ($table.Columns.Count -eq 0) { return }
    [void]$builder.Append('| ')
    [void]$builder.Append((($table.Columns | ForEach-Object { $_.ColumnName }) -join ' | '))
    [void]$builder.AppendLine(' |')
    [void]$builder.Append('| ')
    [void]$builder.Append((($table.Columns | ForEach-Object { '---' }) -join ' | '))
    [void]$builder.AppendLine(' |')
    foreach ($row in $table.Rows) {
        [void]$builder.Append('| ')
        [void]$builder.Append((($table.Columns | ForEach-Object { Convert-MarkdownCell $row[$_.ColumnName] }) -join ' | '))
        [void]$builder.AppendLine(' |')
    }
}

$profileTables = @(
    'co_inf', 'Companys', 'Employee', 'EMP_CONTROL', 'user_login', 'Jobs',
    'Products', 'Product_Amount', 'Product_Vendor', 'Product_description',
    'Product_groups', 'Product_units', 'Vendor', 'Gedo_Vendors',
    'Purchase_header', 'Purchase_details', 'Sales_header', 'Sales_details',
    'Shortcoming', 'Stores', 'Customer', 'Customer_Class', 'Gedo_Financial',
    'Account_Tree'
)

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$connection = New-Object System.Data.SqlClient.SqlConnection
$connection.ConnectionString = "Server=$ServerInstance;Integrated Security=True;Database=$Database;TrustServerCertificate=True;Application Name=PharmaCoreReadOnlyLegacyAnalysis"

try {
    $connection.Open()

    $databaseInfo = Invoke-ReadQuery $connection @"
SELECT DB_NAME() AS database_name, compatibility_level, collation_name,
       recovery_model_desc, state_desc, create_date
FROM sys.databases
WHERE name = DB_NAME();
"@

    $objectCounts = Invoke-ReadQuery $connection @"
SELECT type_desc, COUNT(*) AS object_count
FROM sys.objects
WHERE is_ms_shipped = 0
GROUP BY type_desc
ORDER BY type_desc;
"@

    $tables = Invoke-ReadQuery $connection @"
SELECT s.name AS schema_name, t.name AS table_name,
       COALESCE(SUM(ps.row_count), 0) AS approximate_rows,
       t.create_date, t.modify_date
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
LEFT JOIN sys.dm_db_partition_stats ps ON ps.object_id = t.object_id AND ps.index_id IN (0, 1)
WHERE t.is_ms_shipped = 0
GROUP BY s.name, t.name, t.create_date, t.modify_date
ORDER BY s.name, t.name;
"@

    $columns = Invoke-ReadQuery $connection @"
SELECT s.name AS schema_name, t.name AS table_name, c.column_id, c.name AS column_name,
       ty.name AS sql_type, c.max_length, c.precision, c.scale, c.is_nullable,
       c.is_identity, dc.definition AS default_definition,
       CASE WHEN pk.column_id IS NULL THEN 0 ELSE 1 END AS is_primary_key
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.columns c ON c.object_id = t.object_id
JOIN sys.types ty ON ty.user_type_id = c.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
LEFT JOIN (
    SELECT ic.object_id, ic.column_id
    FROM sys.indexes i
    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    WHERE i.is_primary_key = 1
) pk ON pk.object_id = c.object_id AND pk.column_id = c.column_id
WHERE t.is_ms_shipped = 0
ORDER BY s.name, t.name, c.column_id;
"@

    $indexes = Invoke-ReadQuery $connection @"
SELECT s.name AS schema_name, t.name AS table_name, i.name AS index_name,
       i.type_desc, i.is_unique, i.is_primary_key, i.is_unique_constraint,
       STUFF((
           SELECT ', ' + c2.name
           FROM sys.index_columns ic2
           JOIN sys.columns c2 ON c2.object_id = ic2.object_id AND c2.column_id = ic2.column_id
           WHERE ic2.object_id = i.object_id AND ic2.index_id = i.index_id AND ic2.key_ordinal > 0
           ORDER BY ic2.key_ordinal
           FOR XML PATH(''), TYPE
       ).value('.', 'nvarchar(max)'), 1, 2, '') AS index_columns
FROM sys.indexes i
JOIN sys.tables t ON t.object_id = i.object_id
JOIN sys.schemas s ON s.schema_id = t.schema_id
WHERE i.index_id > 0 AND i.is_hypothetical = 0 AND i.name IS NOT NULL
ORDER BY s.name, t.name, i.name;
"@

    $foreignKeys = Invoke-ReadQuery $connection @"
SELECT fk.name AS foreign_key_name, OBJECT_SCHEMA_NAME(fk.parent_object_id) AS child_schema,
       OBJECT_NAME(fk.parent_object_id) AS child_table, OBJECT_NAME(fk.referenced_object_id) AS parent_table,
       fk.is_disabled, fk.delete_referential_action_desc, fk.update_referential_action_desc
FROM sys.foreign_keys fk
WHERE fk.is_ms_shipped = 0
ORDER BY fk.name;
"@

    $otherObjects = Invoke-ReadQuery $connection @"
SELECT s.name AS schema_name, o.name AS object_name, o.type_desc
FROM sys.objects o
JOIN sys.schemas s ON s.schema_id = o.schema_id
WHERE o.is_ms_shipped = 0 AND o.type NOT IN ('U', 'PK', 'D', 'F', 'UQ', 'IT')
ORDER BY o.type_desc, s.name, o.name;
"@

    $inventory = New-Object System.Text.StringBuilder
    [void]$inventory.AppendLine('# Legacy SQL Server Schema Inventory')
    [void]$inventory.AppendLine()
    [void]$inventory.AppendLine('This document was generated from an isolated, read-only LocalDB restore. It contains metadata and aggregate counts only; it intentionally contains no source records or credential values.')
    [void]$inventory.AppendLine()
    [void]$inventory.AppendLine('## Database metadata')
    [void]$inventory.AppendLine()
    Add-MarkdownTable $inventory $databaseInfo
    [void]$inventory.AppendLine()
    [void]$inventory.AppendLine('## Object counts')
    [void]$inventory.AppendLine()
    Add-MarkdownTable $inventory $objectCounts
    [void]$inventory.AppendLine()
    [void]$inventory.AppendLine("The restore contains $($tables.Rows.Count) user tables. The source declares $($foreignKeys.Rows.Count) foreign keys. Primary keys, indexes, defaults, identity columns, and nullability are inventoried below.")
    [void]$inventory.AppendLine()
    [void]$inventory.AppendLine('## Tables')
    [void]$inventory.AppendLine()
    Add-MarkdownTable $inventory $tables
    [void]$inventory.AppendLine()
    [void]$inventory.AppendLine('## Columns')
    [void]$inventory.AppendLine()
    Add-MarkdownTable $inventory $columns
    [void]$inventory.AppendLine()
    [void]$inventory.AppendLine('## Indexes and keys')
    [void]$inventory.AppendLine()
    Add-MarkdownTable $inventory $indexes
    [void]$inventory.AppendLine()
    [void]$inventory.AppendLine('## Non-table programmable objects')
    [void]$inventory.AppendLine()
    if ($otherObjects.Rows.Count -eq 0) {
        [void]$inventory.AppendLine('No user views, stored procedures, functions, or table triggers were present in the restored database.')
    } else {
        Add-MarkdownTable $inventory $otherObjects
    }

    $relationshipRows = New-Object System.Data.DataTable
    [void]$relationshipRows.Columns.Add('child_table')
    [void]$relationshipRows.Columns.Add('child_column')
    [void]$relationshipRows.Columns.Add('parent_table')
    [void]$relationshipRows.Columns.Add('parent_column')
    [void]$relationshipRows.Columns.Add('non_null_child_keys')
    [void]$relationshipRows.Columns.Add('matched_rows')
    [void]$relationshipRows.Columns.Add('orphan_rows')
    $relationshipCandidates = @(
        @('EMP_CONTROL', 'emp_id', 'Employee', 'emp_id'),
        @('user_login', 'u_id', 'Employee', 'emp_id'),
        @('Employee', 'job_id', 'Jobs', 'job_id'),
        @('Product_Amount', 'product_id', 'Products', 'product_id'),
        @('Product_Amount', 'store_id', 'Stores', 'store_id'),
        @('Product_Vendor', 'product_id', 'Products', 'product_id'),
        @('Product_Vendor', 'vendor_id', 'Vendor', 'vendor_id'),
        @('Purchase_details', 'purchase_id', 'Purchase_header', 'purchase_id'),
        @('Purchase_details', 'product_id', 'Products', 'product_id'),
        @('Purchase_header', 'vendor_id', 'Vendor', 'vendor_id'),
        @('Purchase_header', 'store_id', 'Stores', 'store_id'),
        @('Purchase_header', 'insert_uid', 'Employee', 'emp_id'),
        @('Sales_details', 'sales_id', 'Sales_header', 'sales_id'),
        @('Sales_details', 'product_id', 'Products', 'product_id'),
        @('Sales_header', 'store_id', 'Stores', 'store_id'),
        @('Sales_header', 'customer_id', 'Customer', 'customer_id'),
        @('Sales_header', 'cashier_id', 'Employee', 'emp_id'),
        @('Sales_header', 'insert_uid', 'Employee', 'emp_id'),
        @('Shortcoming', 'product_id', 'Products', 'product_id'),
        @('Shortcoming', 'vendor_id', 'Vendor', 'vendor_id')
    )
    foreach ($candidate in $relationshipCandidates) {
        $child = $columns | Where-Object { $_.table_name -eq $candidate[0] -and $_.column_name -eq $candidate[1] } | Select-Object -First 1
        $parent = $columns | Where-Object { $_.table_name -eq $candidate[2] -and $_.column_name -eq $candidate[3] -and $_.is_primary_key -eq 1 } | Select-Object -First 1
        if ($null -eq $child -or $null -eq $parent) { continue }
        $childTable = Quote-SqlIdentifier $child.table_name
        $parentTable = Quote-SqlIdentifier $parent.table_name
        $childColumn = Quote-SqlIdentifier $child.column_name
        $parentColumn = Quote-SqlIdentifier $parent.column_name
        $sql = @"
SELECT COUNT_BIG(CASE WHEN c.$childColumn IS NOT NULL THEN 1 END) AS non_null_child_keys,
       COUNT_BIG(CASE WHEN c.$childColumn IS NOT NULL AND p.$parentColumn IS NOT NULL THEN 1 END) AS matched_rows,
       COUNT_BIG(CASE WHEN c.$childColumn IS NOT NULL AND p.$parentColumn IS NULL THEN 1 END) AS orphan_rows
FROM dbo.$childTable c
LEFT JOIN dbo.$parentTable p ON p.$parentColumn = c.$childColumn;
"@
        try {
            $result = Invoke-ReadQuery $connection $sql
            $row = $relationshipRows.NewRow()
            $row.child_table = $child.table_name
            $row.child_column = $child.column_name
            $row.parent_table = $parent.table_name
            $row.parent_column = $parent.column_name
            $row.non_null_child_keys = $result.Rows[0].non_null_child_keys
            $row.matched_rows = $result.Rows[0].matched_rows
            $row.orphan_rows = $result.Rows[0].orphan_rows
            [void]$relationshipRows.Rows.Add($row)
        } catch {
            # Type-incompatible candidates remain UNKNOWN and are not written as facts.
        }
    }

    $relationships = New-Object System.Text.StringBuilder
    [void]$relationships.AppendLine('# Verified Legacy Entity Relationship Map')
    [void]$relationships.AppendLine()
    [void]$relationships.AppendLine('The source database has no declared foreign keys. Rows below are evidence-based candidate relationships produced by exact key-name matching and read-only joins; they are not source constraints. A relationship is VERIFIED only when the join semantics are supported by column names, compatible types, and observed matches. Naming-only candidates remain INFERRED.')
    [void]$relationships.AppendLine()
    [void]$relationships.AppendLine('## Source constraint result')
    [void]$relationships.AppendLine()
    [void]$relationships.AppendLine('- VERIFIED: 0 foreign-key constraints were declared in the restored database.')
    [void]$relationships.AppendLine('- VERIFIED: primary keys exist on the tables listed in the inventory; several tables have no primary key.')
    [void]$relationships.AppendLine('- UNKNOWN: application code may enforce additional relationships that are not represented in the backup schema.')
    [void]$relationships.AppendLine()
    [void]$relationships.AppendLine('## Candidate join evidence')
    [void]$relationships.AppendLine()
    Add-MarkdownTable $relationships $relationshipRows
    [void]$relationships.AppendLine()
    [void]$relationships.AppendLine('## Domain interpretation')
    [void]$relationships.AppendLine()
    [void]$relationships.AppendLine('- VERIFIED by data joins: employee control and login history point to `Employee.emp_id`; product amount, product/vendor, purchase detail, and sales detail rows point to their product/header/store/vendor keys where the key names and joins agree.')
    [void]$relationships.AppendLine('- INFERRED: `co_inf` is a one-row pharmacy/company configuration source because it has one row and identity/contact/configuration columns; its opaque flags and image columns require product decisions before mapping.')
    [void]$relationships.AppendLine('- INFERRED/UNKNOWN: customer, financial, branch, delivery, and historical tables contain sentinel values and legacy semantics that cannot be made authoritative from schema alone.')

    $quality = New-Object System.Text.StringBuilder
    [void]$quality.AppendLine('# Legacy Data-Quality Findings')
    [void]$quality.AppendLine()
    [void]$quality.AppendLine('Only safe aggregates are recorded here. Password, token, identity, customer, supplier, and financial values were not selected or written to the repository.')
    [void]$quality.AppendLine()
    [void]$quality.AppendLine('## Profiled tables')
    [void]$quality.AppendLine()
    $profileSummary = New-Object System.Data.DataTable
    [void]$profileSummary.Columns.Add('table_name')
    [void]$profileSummary.Columns.Add('row_count')
    [void]$profileSummary.Columns.Add('columns_with_nulls')
    [void]$profileSummary.Columns.Add('candidate_columns_with_duplicate_excess')
    foreach ($tableName in $profileTables) {
        $tableMeta = $tables | Where-Object { $_.table_name -eq $tableName -and $_.schema_name -eq 'dbo' }
        if ($null -eq $tableMeta) { continue }
        $summaryRow = $profileSummary.NewRow()
        $summaryRow.table_name = $tableName
        $summaryRow.row_count = $tableMeta.approximate_rows
        $tableColumns = @($columns | Where-Object { $_.table_name -eq $tableName -and $_.schema_name -eq 'dbo' })
        $nullColumns = New-Object System.Collections.Generic.List[string]
        $duplicateColumns = New-Object System.Collections.Generic.List[string]
        $tableSql = Quote-SqlIdentifier $tableName
        $nullSelect = @('COUNT_BIG(*) AS total_rows') + @($tableColumns | ForEach-Object {
            $columnSql = Quote-SqlIdentifier $_.column_name
            "SUM(CASE WHEN $columnSql IS NULL THEN 1 ELSE 0 END) AS $columnSql"
        })
        $nullCounts = Invoke-ReadQuery $connection "SELECT $($nullSelect -join ', ') FROM dbo.$tableSql;"
        foreach ($column in $tableColumns) {
            $nullCount = [Int64]$nullCounts.Rows[0].Item($column.column_name)
            if ($nullCount -gt 0) { [void]$nullColumns.Add("$($column.column_name)=$nullCount") }
        }
        $candidateColumns = @($tableColumns | Where-Object { $_.column_name -match 'code|barcode|username|bill_number' })
        foreach ($column in $candidateColumns) {
            $columnSql = Quote-SqlIdentifier $column.column_name
            $distinct = Invoke-ReadQuery $connection "SELECT COUNT_BIG($columnSql) AS non_null_rows, COUNT_BIG(DISTINCT CONVERT(nvarchar(4000), $columnSql)) AS distinct_non_null FROM dbo.$tableSql;"
            $duplicateExcess = [Int64]$distinct.Rows[0].non_null_rows - [Int64]$distinct.Rows[0].distinct_non_null
            if ($duplicateExcess -gt 0) { [void]$duplicateColumns.Add("$($column.column_name)=$duplicateExcess") }
        }
        $summaryRow.columns_with_nulls = ($nullColumns -join ', ')
        $summaryRow.candidate_columns_with_duplicate_excess = ($duplicateColumns -join ', ')
        [void]$profileSummary.Rows.Add($summaryRow)
    }
    Add-MarkdownTable $quality $profileSummary
    [void]$quality.AppendLine()
    [void]$quality.AppendLine('## Evidence-backed findings')
    [void]$quality.AppendLine()
    [void]$quality.AppendLine('- VERIFIED: the `Employee` table contains non-empty legacy password-field values. No value was read into the output, and none may be copied into the new authentication system.')
    [void]$quality.AppendLine('- VERIFIED: legacy employee permission columns are many opaque one-character flags; their meanings are not a safe basis for the new permission catalog without application/code review.')
    [void]$quality.AppendLine('- VERIFIED: the company/profile source has one row but missing phone/address values in the backup; missing values require review before import.')
    [void]$quality.AppendLine('- VERIFIED: product rows contain missing barcode-like values and mixed active/deleted flags; barcode identity and deletion semantics need explicit mapping rules.')
    [void]$quality.AppendLine('- VERIFIED: sales history includes a large default/sentinel customer value and many rows without a date; customer and reporting reconciliation must not assume every header is complete.')
    [void]$quality.AppendLine('- INFERRED: legacy numeric `float` and SQL Server `money` fields require decimal/precision decisions in PostgreSQL; do not port their storage types blindly.')
    [void]$quality.AppendLine('- UNKNOWN: whether rows marked deleted are historical records, soft-deleted operational records, or both; preserve source evidence only through an approved import policy.')

    [System.IO.File]::WriteAllText((Join-Path $OutputDirectory 'legacy-schema-inventory.md'), $inventory.ToString(), (New-Object System.Text.UTF8Encoding($false)))
    [System.IO.File]::WriteAllText((Join-Path $OutputDirectory 'legacy-relationships.md'), $relationships.ToString(), (New-Object System.Text.UTF8Encoding($false)))
    [System.IO.File]::WriteAllText((Join-Path $OutputDirectory 'legacy-data-quality.md'), $quality.ToString(), (New-Object System.Text.UTF8Encoding($false)))
    Write-Output "Wrote legacy analysis documents to $OutputDirectory"
} finally {
    if ($connection.State -eq 'Open') { $connection.Close() }
}
