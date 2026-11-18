/*
  PharmaCore legacy Inventory aggregate profiler.

  Safety contract:
  - Run only against the exact dated isolated LocalDB restore below.
  - Refuse a different database, non-LocalDB instance, or writable target.
  - Emit aggregate counts/distributions only; never select source records,
    product names, notes, contacts, credentials, or individual identifiers.
  - Results are migration evidence and do not decode legacy operation codes.
*/
USE [PharmaCoreLegacyAnalysis_20261117];
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'PharmaCoreLegacyAnalysis_20261117'
    THROW 51300, 'Refusing to profile the wrong database.', 1;

IF COALESCE(CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')), N'') NOT LIKE N'LOCALDB#%'
    THROW 51301, 'Refusing a non-LocalDB instance.', 1;

IF COALESCE(CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')), N'') <> N'READ_ONLY'
    THROW 51302, 'Refusing a writable analysis database.', 1;

SELECT N'provenance' AS diagnostic,
       DB_NAME() AS database_name,
       CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')) AS server_name,
       CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')) AS instance_name,
       CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')) AS updateability,
       CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Status')) AS database_status,
       compatibility_level,
       collation_name
FROM sys.databases
WHERE name = DB_NAME();

SELECT N'exact_source_count' AS diagnostic, N'Product_Amount' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Product_Amount
UNION ALL SELECT N'exact_source_count', N'Product_amount_Change', COUNT_BIG(*) FROM dbo.Product_amount_Change
UNION ALL SELECT N'exact_source_count', N'Product_amount_update', COUNT_BIG(*) FROM dbo.Product_amount_update
UNION ALL SELECT N'exact_source_count', N'Product_amount_reg_update', COUNT_BIG(*) FROM dbo.Product_amount_reg_update
UNION ALL SELECT N'exact_source_count', N'Shortcoming', COUNT_BIG(*) FROM dbo.Shortcoming
UNION ALL SELECT N'exact_source_count', N'Start_stock_header', COUNT_BIG(*) FROM dbo.Start_stock_header
UNION ALL SELECT N'exact_source_count', N'Start_stock_details', COUNT_BIG(*) FROM dbo.Start_stock_details
UNION ALL SELECT N'exact_source_count', N'Store_convert_header', COUNT_BIG(*) FROM dbo.Store_convert_header
UNION ALL SELECT N'exact_source_count', N'Store_convert_details', COUNT_BIG(*) FROM dbo.Store_convert_details
UNION ALL SELECT N'exact_source_count', N'Product_units', COUNT_BIG(*) FROM dbo.Product_units
UNION ALL SELECT N'exact_source_count', N'Stores', COUNT_BIG(*) FROM dbo.Stores;

SELECT N'snapshot_shape' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT pa.store_id) AS distinct_stores,
       COUNT_BIG(DISTINCT pa.product_id) AS distinct_products,
       COUNT_BIG(DISTINCT pa.counter_id) AS distinct_counters,
       SUM(CASE WHEN pa.amount < 0 THEN 1 ELSE 0 END) AS negative_rows,
       SUM(CASE WHEN pa.amount = 0 THEN 1 ELSE 0 END) AS zero_rows,
       SUM(CASE WHEN pa.amount > 0 THEN 1 ELSE 0 END) AS positive_rows,
       SUM(CASE WHEN pa.amount <> FLOOR(pa.amount) THEN 1 ELSE 0 END) AS fractional_rows,
       MIN(pa.amount) AS min_amount,
       MAX(pa.amount) AS max_amount,
       SUM(CONVERT(decimal(38,6), pa.amount)) AS sum_amount,
       SUM(CASE WHEN pa.exp_date IS NULL THEN 1 ELSE 0 END) AS expiry_null_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS product_matched_rows,
       SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END) AS store_matched_rows
FROM dbo.Product_Amount AS pa
LEFT JOIN dbo.Products AS p ON p.product_id = pa.product_id
LEFT JOIN dbo.Stores AS s ON s.store_id = pa.store_id;

SELECT N'quantity_transition_shape' AS diagnostic,
       N'Product_amount_Change' AS table_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN c.old_amount IS NULL OR c.new_amount IS NULL THEN 1 ELSE 0 END) AS null_pair_rows,
       SUM(CASE WHEN c.old_amount = c.new_amount THEN 1 ELSE 0 END) AS unchanged_rows,
       SUM(CASE WHEN c.old_amount < c.new_amount THEN 1 ELSE 0 END) AS increase_rows,
       SUM(CASE WHEN c.old_amount > c.new_amount THEN 1 ELSE 0 END) AS decrease_rows,
       SUM(CASE WHEN c.old_amount < 0 AND c.new_amount >= 0 THEN 1 ELSE 0 END) AS negative_to_nonnegative_rows,
       SUM(CASE WHEN c.old_amount = 0 AND c.new_amount <> 0 THEN 1 ELSE 0 END) AS zero_transition_rows,
       SUM(CASE WHEN c.old_amount < 0 OR c.new_amount < 0 THEN 1 ELSE 0 END) AS negative_endpoint_rows,
       SUM(CASE WHEN c.insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_null_rows,
       MIN(c.insert_date) AS first_insert_date,
       MAX(c.insert_date) AS last_insert_date
FROM dbo.Product_amount_Change AS c
UNION ALL
SELECT N'quantity_transition_shape', N'Product_amount_update', COUNT_BIG(*),
       SUM(CASE WHEN old_amount IS NULL OR new_amount IS NULL THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount = new_amount THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount < new_amount THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount > new_amount THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount < 0 AND new_amount >= 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount = 0 AND new_amount <> 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount < 0 OR new_amount < 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END), MIN(insert_date), MAX(insert_date)
FROM dbo.Product_amount_update
UNION ALL
SELECT N'quantity_transition_shape', N'Product_amount_reg_update', COUNT_BIG(*),
       SUM(CASE WHEN old_amount IS NULL OR new_amount IS NULL THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount = new_amount THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount < new_amount THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount > new_amount THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount < 0 AND new_amount >= 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount = 0 AND new_amount <> 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN old_amount < 0 OR new_amount < 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END), MIN(insert_date), MAX(insert_date)
FROM dbo.Product_amount_reg_update;

SELECT N'change_scope_shape' AS diagnostic,
       N'Product_amount_Change' AS table_name,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT c.product_id) AS distinct_products,
       COUNT_BIG(DISTINCT c.store_id) AS distinct_stores,
       COUNT_BIG(DISTINCT c.counter_id) AS distinct_counters,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS product_matched_rows,
       SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END) AS store_matched_rows
FROM dbo.Product_amount_Change AS c
LEFT JOIN dbo.Products AS p ON p.product_id = c.product_id
LEFT JOIN dbo.Stores AS s ON s.store_id = c.store_id
UNION ALL
SELECT N'change_scope_shape', N'Product_amount_update', COUNT_BIG(*), COUNT_BIG(DISTINCT c.product_id), COUNT_BIG(DISTINCT c.store_id), COUNT_BIG(DISTINCT c.counter_id),
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END)
FROM dbo.Product_amount_update AS c
LEFT JOIN dbo.Products AS p ON p.product_id = c.product_id
LEFT JOIN dbo.Stores AS s ON s.store_id = c.store_id
UNION ALL
SELECT N'change_scope_shape', N'Product_amount_reg_update', COUNT_BIG(*), COUNT_BIG(DISTINCT c.product_id), COUNT_BIG(DISTINCT c.store_id), COUNT_BIG(DISTINCT c.counter_id),
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END)
FROM dbo.Product_amount_reg_update AS c
LEFT JOIN dbo.Products AS p ON p.product_id = c.product_id
LEFT JOIN dbo.Stores AS s ON s.store_id = c.store_id;

SELECT N'expiry_shape' AS diagnostic,
       N'Product_Amount' AS table_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN pa.exp_date IS NULL THEN 1 ELSE 0 END) AS null_rows,
       SUM(CASE WHEN pa.exp_date IS NOT NULL AND CONVERT(time, pa.exp_date) <> '00:00:00' THEN 1 ELSE 0 END) AS non_midnight_rows,
       MIN(pa.exp_date) AS min_expiry,
       MAX(pa.exp_date) AS max_expiry
FROM dbo.Product_Amount AS pa
UNION ALL
SELECT N'expiry_shape', N'Product_amount_Change', COUNT_BIG(*), SUM(CASE WHEN c.exp_date IS NULL THEN 1 ELSE 0 END), SUM(CASE WHEN c.exp_date IS NOT NULL AND CONVERT(time, c.exp_date) <> '00:00:00' THEN 1 ELSE 0 END), MIN(c.exp_date), MAX(c.exp_date)
FROM dbo.Product_amount_Change AS c
UNION ALL
SELECT N'expiry_shape', N'Product_amount_update', COUNT_BIG(*), SUM(CASE WHEN c.new_exp_date IS NULL THEN 1 ELSE 0 END), SUM(CASE WHEN c.new_exp_date IS NOT NULL AND CONVERT(time, c.new_exp_date) <> '00:00:00' THEN 1 ELSE 0 END), MIN(c.new_exp_date), MAX(c.new_exp_date)
FROM dbo.Product_amount_update AS c
UNION ALL
SELECT N'expiry_shape', N'Product_amount_reg_update', COUNT_BIG(*), SUM(CASE WHEN c.new_exp_date IS NULL THEN 1 ELSE 0 END), SUM(CASE WHEN c.new_exp_date IS NOT NULL AND CONVERT(time, c.new_exp_date) <> '00:00:00' THEN 1 ELSE 0 END), MIN(c.new_exp_date), MAX(c.new_exp_date)
FROM dbo.Product_amount_reg_update AS c;

SELECT N'shortcoming_scope' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN sh.product_id IS NULL THEN 1 ELSE 0 END) AS null_product_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS product_matched_rows,
       SUM(CASE WHEN sh.vendor_id IS NULL THEN 1 ELSE 0 END) AS null_vendor_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS vendor_matched_rows,
       SUM(CASE WHEN sh.amount < 0 THEN 1 ELSE 0 END) AS negative_amount_rows,
       SUM(CASE WHEN sh.amount = 0 THEN 1 ELSE 0 END) AS zero_amount_rows
FROM dbo.Shortcoming AS sh
LEFT JOIN dbo.Products AS p ON p.product_id = sh.product_id
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = sh.vendor_id;

SELECT N'workflow_population' AS diagnostic,
       N'Start_stock_header' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Start_stock_header
UNION ALL SELECT N'workflow_population', N'Start_stock_details', COUNT_BIG(*) FROM dbo.Start_stock_details
UNION ALL SELECT N'workflow_population', N'Store_convert_header', COUNT_BIG(*) FROM dbo.Store_convert_header
UNION ALL SELECT N'workflow_population', N'Store_convert_details', COUNT_BIG(*) FROM dbo.Store_convert_details;

SELECT N'profile_completed' AS diagnostic,
       N'aggregate_only' AS output_mode,
       N'no_source_records_selected' AS privacy_boundary,
       N'operation_codes_not_decoded' AS interpretation_boundary;
