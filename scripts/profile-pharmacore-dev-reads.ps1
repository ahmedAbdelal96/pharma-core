[CmdletBinding()]
param([ValidateRange(5,100)][int]$Samples = 30,[switch]$Explain)

$ErrorActionPreference = 'Stop'
$settingsPath = Join-Path $PSScriptRoot '..\backend\src\PharmaCore.Api\appsettings.Development.json'
if (-not (Test-Path -LiteralPath $settingsPath)) { throw 'Local development settings are required.' }
$settings = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
$npgsqlAssembly = Get-ChildItem (Join-Path $PSScriptRoot '..\backend\src\PharmaCore.Api\bin\Debug') -Recurse -Filter Npgsql.dll | Select-Object -First 1
if (-not $npgsqlAssembly) { throw 'Build the API before running this read-only profile.' }
Add-Type -Path $npgsqlAssembly.FullName
$connection = [Npgsql.NpgsqlConnectionStringBuilder]::new([string]$settings.ConnectionStrings.PharmaCore)
if ($connection.Host -notin @('localhost','127.0.0.1','::1') -or $connection.Database -ne 'pharmacore_dev') {
    throw 'Refusing to profile a non-local or non-development database.'
}

$db = [Npgsql.NpgsqlConnection]::new($connection.ConnectionString)
$db.Open()
try {
    $tx = $db.BeginTransaction([System.Data.IsolationLevel]::ReadCommitted)
    $setup = $db.CreateCommand(); $setup.Transaction = $tx; $setup.CommandText = 'SET TRANSACTION READ ONLY;'; [void]$setup.ExecuteNonQuery()
    function Invoke-ReadScalar([string]$sql) {
        $command = $db.CreateCommand(); $command.Transaction = $tx; $command.CommandText = $sql
        return $command.ExecuteScalar()
    }
    $identifier = [string](Invoke-ReadScalar "select normalized_value from product_identifiers where review_state not in ('REJECTED','COLLISION') order by id limit 1")
    $arabic = [string](Invoke-ReadScalar "select substring(name_ar from 1 for 4) from catalog_products where lifecycle='Active' and char_length(name_ar) >= 6 order by id limit 1")
    $context = $db.CreateCommand(); $context.Transaction = $tx; $context.CommandText = 'select si.catalog_product_id,si.store_location_id from stock_identities si join stock_balances sb on sb.stock_identity_id=si.id order by si.id limit 1'
    $reader = $context.ExecuteReader(); if (-not $reader.Read()) { throw 'No stock row exists for the inventory read profile.' }; $productId=$reader.GetGuid(0);$storeId=$reader.GetGuid(1);$reader.Close()
    $customerId=[Guid](Invoke-ReadScalar 'select id from customers order by id limit 1'); $supplierId=[Guid](Invoke-ReadScalar 'select "Id" from suppliers order by "Id" limit 1'); $accountId=[Guid](Invoke-ReadScalar 'select id from financial_accounts order by id limit 1')

    $searchSql = @'
select count(*) from (
 select id from catalog_products where lifecycle='Active' and name_ar ilike '%'||@term||'%'
 union select id from catalog_products where lifecycle='Active' and name_en ilike '%'||@term||'%'
 union select id from catalog_products where lifecycle='Active' and scientific_name_candidate ilike '%'||@term||'%'
 union select id from catalog_products where lifecycle='Active' and legacy_source_id=@term
 union select catalog_product_id from product_identifiers where review_state not in ('REJECTED','COLLISION') and normalized_value=@normalized
 union select catalog_product_id from product_identifiers where review_state not in ('REJECTED','COLLISION') and raw_value ilike '%'||@term||'%'
) matches
'@
    $pageSql = @'
select id from catalog_products where lifecycle='Active' and id in (
 select id from catalog_products where name_ar ilike '%'||@term||'%'
 union select id from catalog_products where name_en ilike '%'||@term||'%'
 union select id from catalog_products where scientific_name_candidate ilike '%'||@term||'%'
 union select id from catalog_products where legacy_source_id=@term
 union select catalog_product_id from product_identifiers where review_state not in ('REJECTED','COLLISION') and normalized_value=@normalized
 union select catalog_product_id from product_identifiers where review_state not in ('REJECTED','COLLISION') and raw_value ilike '%'||@term||'%'
) order by name_ar,id offset 0 limit 50
'@
    $cases = @(
      @{Name='POS identifier exact';Sql="select count(*) from product_identifiers where normalized_value=@value and review_state not in ('REJECTED','COLLISION')";Params=@{value=$identifier}},
      @{Name='Catalog Arabic substring';Sql="select count(*) from catalog_products where lifecycle='Active' and name_ar ilike '%'||@term||'%'";Params=@{term=$arabic}},
      @{Name='POS search count (all branches)';Sql=$searchSql;Params=@{term=$arabic;normalized=$identifier}},
      @{Name='POS paged product IDs';Sql="select count(*) from ($pageSql) page";Params=@{term=$arabic;normalized=$identifier}},
      @{Name='Inventory availability by product/store';Sql='select count(*) from stock_identities si join stock_balances sb on sb.stock_identity_id=si.id where si.catalog_product_id=@product and si.store_location_id=@store';Params=@{product=$productId;store=$storeId}},
      @{Name='Purchase supplier picker';Sql='select count(*) from (select s."Id" from suppliers s join supplier_product_associations a on a."SupplierId"=s."Id" join catalog_products p on p.id=a."CatalogProductId" where s."Id"=@supplier order by p.name_ar,p.id limit 50) q';Params=@{supplier=$supplierId}},
      @{Name='Customer statement';Sql='select count(*) from customer_receivables where customer_id=@customer';Params=@{customer=$customerId}},
      @{Name='Supplier statement';Sql='select count(*) from supplier_payables where supplier_id=@supplier';Params=@{supplier=$supplierId}},
      @{Name='Financial account movements';Sql='select count(*) from account_movements where account_id=@account';Params=@{account=$accountId}},
      @{Name='Operational reports aggregate';Sql='select (select count(*) from sale_documents)+(select count(*) from purchase_documents)+(select count(*) from stock_balances)+(select count(*) from account_movements)';Params=@{}},
      @{Name='Legacy refresh status';Sql='select count(*) from legacy_unified_refresh_executions';Params=@{}}
    )

    foreach ($case in $cases) {
        $durations=[Collections.Generic.List[double]]::new()
        for($sample=0;$sample -lt $Samples;$sample++){
            $command=$db.CreateCommand();$command.Transaction=$tx;$command.CommandText=$case.Sql
            foreach($key in $case.Params.Keys){[void]$command.Parameters.AddWithValue($key,$case.Params[$key])}
            $watch=[Diagnostics.Stopwatch]::StartNew();[void]$command.ExecuteScalar();$watch.Stop();$durations.Add($watch.Elapsed.TotalMilliseconds);$command.Dispose()
        }
        $sorted=@($durations|Sort-Object);$p50=$sorted[[int][math]::Floor(($Samples-1)*0.50)];$p95=$sorted[[int][math]::Ceiling($Samples*0.95)-1];$max=$sorted[-1]
        Write-Output ("{0}|samples={1}|first_ms={2:N2}|p50_ms={3:N2}|p95_ms={4:N2}|max_ms={5:N2}" -f $case.Name,$Samples,$durations[0],$p50,$p95,$max)
        if ($Explain -and $case.Name -in @('POS identifier exact','POS search count (all branches)','Inventory availability by product/store')) {
            $planCommand=$db.CreateCommand();$planCommand.Transaction=$tx;$planCommand.CommandText='EXPLAIN (ANALYZE,BUFFERS,FORMAT JSON) '+$case.Sql
            foreach($key in $case.Params.Keys){[void]$planCommand.Parameters.AddWithValue($key,$case.Params[$key])}
            $planJson=[string]$planCommand.ExecuteScalar()|ConvertFrom-Json;$root=$planJson[0].Plan;$nodes=[Collections.Generic.List[string]]::new();$stack=[Collections.Generic.Stack[object]]::new();$stack.Push($root)
            while($stack.Count -gt 0){$node=$stack.Pop();$label=[string]$node.'Node Type';if($node.'Index Name'){$label+='/'+[string]$node.'Index Name'};$nodes.Add($label);foreach($child in $node.Plans){$stack.Push($child)}}
            Write-Output ("plan|{0}|execution_ms={1}|shared_hit_blocks={2}|shared_read_blocks={3}|nodes={4}" -f $case.Name,$planJson[0].'Execution Time',$root.'Shared Hit Blocks',$root.'Shared Read Blocks',($nodes -join ','))
        }
    }
    $tx.Rollback()
} finally { $db.Close(); $db.Dispose() }
