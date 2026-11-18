/*
  PharmaCore legacy Reports/Analytics aggregate profiler.

  Safety contract:
  - Run only against the dated isolated LocalDB restore named below.
  - Refuse a different database, non-LocalDB instance, or writable target.
  - Emit counts, distributions, date coverage, and candidate reconciliation
    evidence only. No source names, contacts, notes, invoice contents,
    account numbers, credentials, or individual identifiers are selected.
  - Results describe historical evidence; they do not approve future KPI
    formulas or make Reports a source of truth.
*/
USE [PharmaCoreLegacyAnalysis_20261117];
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'PharmaCoreLegacyAnalysis_20261117'
    THROW 51100, 'Refusing to profile the wrong database.', 1;

IF COALESCE(CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')), N'') NOT LIKE N'LOCALDB#%'
    THROW 51101, 'Refusing a non-LocalDB instance.', 1;

IF COALESCE(CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')), N'') <> N'READ_ONLY'
    THROW 51102, 'Refusing a writable analysis database.', 1;

/* 01. Provenance and exact populations */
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

SELECT N'exact_source_count' AS diagnostic, N'Products' AS table_name, COUNT_BIG(*) AS exact_rows FROM dbo.Products
UNION ALL SELECT N'exact_source_count', N'Product_Amount', COUNT_BIG(*) FROM dbo.Product_Amount
UNION ALL SELECT N'exact_source_count', N'Product_amount_Change', COUNT_BIG(*) FROM dbo.Product_amount_Change
UNION ALL SELECT N'exact_source_count', N'Product_amount_update', COUNT_BIG(*) FROM dbo.Product_amount_update
UNION ALL SELECT N'exact_source_count', N'Product_amount_reg_update', COUNT_BIG(*) FROM dbo.Product_amount_reg_update
UNION ALL SELECT N'exact_source_count', N'Shortcoming', COUNT_BIG(*) FROM dbo.Shortcoming
UNION ALL SELECT N'exact_source_count', N'Start_stock_header', COUNT_BIG(*) FROM dbo.Start_stock_header
UNION ALL SELECT N'exact_source_count', N'Start_stock_details', COUNT_BIG(*) FROM dbo.Start_stock_details
UNION ALL SELECT N'exact_source_count', N'Store_convert_header', COUNT_BIG(*) FROM dbo.Store_convert_header
UNION ALL SELECT N'exact_source_count', N'Store_convert_details', COUNT_BIG(*) FROM dbo.Store_convert_details
UNION ALL SELECT N'exact_source_count', N'Stores', COUNT_BIG(*) FROM dbo.Stores
UNION ALL SELECT N'exact_source_count', N'Employee', COUNT_BIG(*) FROM dbo.Employee
UNION ALL SELECT N'exact_source_count', N'Vendor', COUNT_BIG(*) FROM dbo.Vendor
UNION ALL SELECT N'exact_source_count', N'Companys', COUNT_BIG(*) FROM dbo.Companys
UNION ALL SELECT N'exact_source_count', N'Product_Vendor', COUNT_BIG(*) FROM dbo.Product_Vendor
UNION ALL SELECT N'exact_source_count', N'Sales_header', COUNT_BIG(*) FROM dbo.Sales_header
UNION ALL SELECT N'exact_source_count', N'Sales_details', COUNT_BIG(*) FROM dbo.Sales_details
UNION ALL SELECT N'exact_source_count', N'Back_sales_header', COUNT_BIG(*) FROM dbo.Back_sales_header
UNION ALL SELECT N'exact_source_count', N'Back_Sales_details', COUNT_BIG(*) FROM dbo.Back_Sales_details
UNION ALL SELECT N'exact_source_count', N'Purchase_header', COUNT_BIG(*) FROM dbo.Purchase_header
UNION ALL SELECT N'exact_source_count', N'Purchase_details', COUNT_BIG(*) FROM dbo.Purchase_details
UNION ALL SELECT N'exact_source_count', N'Back_purchase_header', COUNT_BIG(*) FROM dbo.Back_purchase_header
UNION ALL SELECT N'exact_source_count', N'Back_purchase_details', COUNT_BIG(*) FROM dbo.Back_purchase_details
UNION ALL SELECT N'exact_source_count', N'Customer', COUNT_BIG(*) FROM dbo.Customer
UNION ALL SELECT N'exact_source_count', N'Gedo_Financial', COUNT_BIG(*) FROM dbo.Gedo_Financial
UNION ALL SELECT N'exact_source_count', N'Gedo_customers', COUNT_BIG(*) FROM dbo.Gedo_customers
UNION ALL SELECT N'exact_source_count', N'Gedo_Vendors', COUNT_BIG(*) FROM dbo.Gedo_Vendors
UNION ALL SELECT N'exact_source_count', N'Cash_depots', COUNT_BIG(*) FROM dbo.Cash_depots
UNION ALL SELECT N'exact_source_count', N'Co_bank', COUNT_BIG(*) FROM dbo.Co_bank;

/* 02. Sales reportable evidence */
SELECT N'sales_date_basis' AS diagnostic,
       COUNT_BIG(*) AS header_rows,
       SUM(CASE WHEN bill_date IS NULL THEN 1 ELSE 0 END) AS bill_date_null,
       SUM(CASE WHEN bill_number IS NULL OR LTRIM(RTRIM(bill_number)) = N'' THEN 1 ELSE 0 END) AS bill_number_missing,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_null,
       MIN(insert_date) AS first_insert_date,
       MAX(insert_date) AS last_insert_date,
       COUNT_BIG(DISTINCT CONVERT(char(7), insert_date, 120)) AS insert_months
FROM dbo.Sales_header;

SELECT N'sales_by_insert_month' AS diagnostic,
       CONVERT(char(7), insert_date, 120) AS insert_year_month,
       COUNT_BIG(*) AS header_rows,
       SUM(CASE WHEN customer_id = 0 THEN 1 ELSE 0 END) AS walk_in_sentinel_rows,
       SUM(CASE WHEN customer_id IS NOT NULL AND customer_id <> 0 THEN 1 ELSE 0 END) AS nonzero_customer_rows
FROM dbo.Sales_header
GROUP BY CONVERT(char(7), insert_date, 120)
ORDER BY insert_year_month;

SELECT N'sales_scope_shape' AS diagnostic,
       COUNT_BIG(*) AS header_rows,
       COUNT_BIG(DISTINCT store_id) AS distinct_store_candidates,
       COUNT_BIG(DISTINCT cashier_id) AS distinct_cashier_candidates,
       COUNT_BIG(DISTINCT h.customer_id) AS distinct_customer_source_values,
       SUM(CASE WHEN h.customer_id = 0 THEN 1 ELSE 0 END) AS walk_in_sentinel_rows,
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS registered_customer_rows,
       SUM(CASE WHEN c.customer_id IS NULL AND h.customer_id <> 0 THEN 1 ELSE 0 END) AS nonzero_unmatched_customer_rows,
       COUNT_BIG(DISTINCT h.gf_id) AS distinct_financial_reference_values
FROM dbo.Sales_header AS h
LEFT JOIN dbo.Customer AS c ON c.customer_id = h.customer_id;

SELECT N'sales_detail_shape' AS diagnostic,
       COUNT_BIG(*) AS detail_rows,
       COUNT_BIG(DISTINCT d.sales_id) AS distinct_sale_headers,
       COUNT_BIG(DISTINCT d.product_id) AS distinct_product_candidates,
       COUNT_BIG(DISTINCT d.counter_id) AS distinct_counter_candidates,
       SUM(CASE WHEN d.amount < 0 THEN 1 ELSE 0 END) AS negative_amount_rows,
       SUM(CASE WHEN d.amount = FLOOR(d.amount) THEN 1 ELSE 0 END) AS whole_amount_rows,
       SUM(CASE WHEN d.amount <> FLOOR(d.amount) THEN 1 ELSE 0 END) AS fractional_amount_rows,
       SUM(CASE WHEN d.exp_date IS NULL THEN 1 ELSE 0 END) AS expiry_null_rows,
       SUM(CASE WHEN h.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS header_matched_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS product_matched_rows
FROM dbo.Sales_details AS d
LEFT JOIN dbo.Sales_header AS h ON h.sales_id = d.sales_id
LEFT JOIN dbo.Products AS p ON p.product_id = d.product_id;

SELECT N'sales_store_actor_scope' AS diagnostic,
       COUNT_BIG(*) AS header_rows,
       COUNT_BIG(DISTINCT h.store_id) AS distinct_store_candidates,
       SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END) AS store_matched_rows,
       COUNT_BIG(DISTINCT h.cashier_id) AS distinct_cashier_candidates,
       SUM(CASE WHEN e1.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS cashier_matched_rows,
       SUM(CASE WHEN e2.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS insert_actor_matched_rows
FROM dbo.Sales_header AS h
LEFT JOIN dbo.Stores AS s ON s.store_id = h.store_id
LEFT JOIN dbo.Employee AS e1 ON e1.emp_id = h.cashier_id
LEFT JOIN dbo.Employee AS e2 ON e2.emp_id = h.insert_uid;

WITH return_detail_scope AS (
    SELECT d.back_sales_id, MIN(d.sales_id) AS distinct_original_sale_id
    FROM dbo.Back_Sales_details AS d
    GROUP BY d.back_sales_id
)
SELECT N'sales_return_scope' AS diagnostic,
       COUNT_BIG(*) AS return_header_rows,
       COUNT_BIG(DISTINCT h.sales_id) AS distinct_original_sale_candidates,
       SUM(CASE WHEN h.customer_id = 0 THEN 1 ELSE 0 END) AS walk_in_sentinel_rows,
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS registered_customer_rows,
       SUM(CASE WHEN detail_counts.back_sales_id IS NOT NULL THEN 1 ELSE 0 END) AS return_header_with_detail_rows,
       COUNT_BIG(DISTINCT detail_counts.distinct_original_sale_id) AS distinct_detail_original_sale_candidates
FROM dbo.Back_sales_header AS h
LEFT JOIN dbo.Customer AS c ON c.customer_id = h.customer_id
LEFT JOIN return_detail_scope AS detail_counts ON detail_counts.back_sales_id = h.back_sales_id;

SELECT N'sales_return_line_linkage' AS diagnostic,
       COUNT_BIG(*) AS return_detail_rows,
       SUM(CASE WHEN h.back_sales_id IS NOT NULL THEN 1 ELSE 0 END) AS return_header_matched_rows,
       SUM(CASE WHEN s.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS original_sale_header_matched_rows,
       SUM(CASE WHEN sd.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS original_sale_line_pair_matched_rows
FROM dbo.Back_Sales_details AS d
LEFT JOIN dbo.Back_sales_header AS h ON h.back_sales_id = d.back_sales_id
LEFT JOIN dbo.Sales_header AS s ON s.sales_id = d.sales_id
LEFT JOIN dbo.Sales_details AS sd ON sd.sales_id = d.sales_id AND sd.details_id = d.details_id
;

SELECT N'sales_return_duplicate_pairs' AS diagnostic,
       COUNT_BIG(*) AS duplicate_pair_groups,
       COALESCE(SUM(pair_count - 1), 0) AS duplicate_pair_excess
FROM (
    SELECT COUNT_BIG(*) AS pair_count
    FROM dbo.Back_Sales_details
    GROUP BY sales_id, details_id
    HAVING COUNT_BIG(*) > 1
) AS duplicate_pairs;

WITH return_detail_id_matches AS (
    SELECT d.back_sales_id, d.sales_id, d.details_id,
           COUNT_BIG(sd.details_id) AS match_count
    FROM dbo.Back_Sales_details AS d
    LEFT JOIN dbo.Sales_details AS sd ON sd.details_id = d.details_id
    GROUP BY d.back_sales_id, d.sales_id, d.details_id
)
SELECT N'sales_return_details_id_only_ambiguity' AS diagnostic,
       COUNT_BIG(*) AS return_detail_rows,
       SUM(CASE WHEN id_matches.match_count = 0 THEN 1 ELSE 0 END) AS no_match_rows,
       SUM(CASE WHEN id_matches.match_count = 1 THEN 1 ELSE 0 END) AS one_match_rows,
       SUM(CASE WHEN id_matches.match_count > 1 THEN 1 ELSE 0 END) AS ambiguous_rows
FROM return_detail_id_matches AS id_matches;

/* 03. Purchases and supplier reportable evidence */
SELECT N'purchase_date_basis' AS diagnostic,
       COUNT_BIG(*) AS header_rows,
       SUM(CASE WHEN bill_date IS NULL THEN 1 ELSE 0 END) AS bill_date_null,
       SUM(CASE WHEN bill_number IS NULL OR LTRIM(RTRIM(bill_number)) = N'' THEN 1 ELSE 0 END) AS bill_number_missing,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_null,
       MIN(bill_date) AS first_bill_date,
       MAX(bill_date) AS last_bill_date,
       MIN(insert_date) AS first_insert_date,
       MAX(insert_date) AS last_insert_date
FROM dbo.Purchase_header;

SELECT N'purchase_scope_shape' AS diagnostic,
       COUNT_BIG(*) AS header_rows,
       COUNT_BIG(DISTINCT h.vendor_id) AS distinct_vendor_candidates,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS vendor_matched_rows,
       COUNT_BIG(DISTINCT h.store_id) AS distinct_store_candidates,
       SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END) AS store_matched_rows,
       COUNT_BIG(DISTINCT h.gf_id) AS distinct_financial_reference_values,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS financial_reference_matched_rows
FROM dbo.Purchase_header AS h
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = h.vendor_id
LEFT JOIN dbo.Stores AS s ON s.store_id = h.store_id
LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id;

SELECT N'purchase_detail_shape' AS diagnostic,
       COUNT_BIG(*) AS detail_rows,
       COUNT_BIG(DISTINCT d.purchase_id) AS distinct_purchase_headers,
       COUNT_BIG(DISTINCT d.product_id) AS distinct_product_candidates,
       SUM(CASE WHEN d.amount < 0 THEN 1 ELSE 0 END) AS negative_amount_rows,
       SUM(CASE WHEN d.amount = FLOOR(d.amount) THEN 1 ELSE 0 END) AS whole_amount_rows,
       SUM(CASE WHEN d.amount <> FLOOR(d.amount) THEN 1 ELSE 0 END) AS fractional_amount_rows,
       SUM(CASE WHEN d.exp_date IS NULL THEN 1 ELSE 0 END) AS expiry_null_rows,
       SUM(CASE WHEN h.purchase_id IS NOT NULL THEN 1 ELSE 0 END) AS header_matched_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS product_matched_rows
FROM dbo.Purchase_details AS d
LEFT JOIN dbo.Purchase_header AS h ON h.purchase_id = d.purchase_id
LEFT JOIN dbo.Products AS p ON p.product_id = d.product_id;

WITH purchase_lines AS (
    SELECT purchase_id, SUM(CONVERT(decimal(38,6), ISNULL(amount,0)) * CONVERT(decimal(38,6), ISNULL(buy_price,0))) AS line_cost
    FROM dbo.Purchase_details GROUP BY purchase_id
)
SELECT N'purchase_total_diagnostic' AS diagnostic,
       COUNT_BIG(*) AS header_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,6), ISNULL(h.total_bill,0)) - ISNULL(l.line_cost,0)) <= 0.01 THEN 1 ELSE 0 END) AS within_0_01,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,6), ISNULL(h.total_bill,0)) - ISNULL(l.line_cost,0)) > 0.01 THEN 1 ELSE 0 END) AS outside_0_01,
       SUM(CASE WHEN ISNULL(h.bill_other_expenses,0) <> 0 THEN 1 ELSE 0 END) AS nonzero_other_expense_rows,
       MAX(ABS(CONVERT(decimal(38,6), ISNULL(h.total_bill,0)) - ISNULL(l.line_cost,0))) AS max_difference
FROM dbo.Purchase_header AS h
LEFT JOIN purchase_lines AS l ON l.purchase_id = h.purchase_id;

SELECT N'purchase_return_scope' AS diagnostic,
       COUNT_BIG(*) AS return_header_rows,
       COUNT_BIG(DISTINCT h.vendor_id) AS distinct_vendor_candidates,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS vendor_matched_rows,
       COUNT_BIG(DISTINCT h.gf_id) AS distinct_financial_reference_values,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS financial_reference_matched_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,6), ISNULL(h.total,0)) - CONVERT(decimal(38,6), ISNULL(gf.gf_value,0))) <= 0.01 THEN 1 ELSE 0 END) AS candidate_financial_total_matches
FROM dbo.Back_purchase_header AS h
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = h.vendor_id
LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id;

/* 04. Inventory and expiry evidence */
SELECT N'inventory_snapshot_shape' AS diagnostic,
       COUNT_BIG(*) AS snapshot_rows,
       COUNT_BIG(DISTINCT pa.store_id) AS distinct_store_candidates,
       COUNT_BIG(DISTINCT pa.product_id) AS distinct_product_candidates,
       COUNT_BIG(DISTINCT pa.counter_id) AS distinct_counter_candidates,
       SUM(CASE WHEN pa.amount < 0 THEN 1 ELSE 0 END) AS negative_amount_rows,
       SUM(CASE WHEN pa.amount = 0 THEN 1 ELSE 0 END) AS zero_amount_rows,
       SUM(CASE WHEN pa.exp_date IS NULL THEN 1 ELSE 0 END) AS expiry_null_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS product_matched_rows,
       SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END) AS store_matched_rows
FROM dbo.Product_Amount AS pa
LEFT JOIN dbo.Products AS p ON p.product_id = pa.product_id
LEFT JOIN dbo.Stores AS s ON s.store_id = pa.store_id;

SELECT N'inventory_change_sources' AS diagnostic,
       N'Product_amount_Change' AS table_name,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT product_id) AS distinct_product_candidates,
       COUNT_BIG(DISTINCT store_id) AS distinct_store_candidates,
       SUM(CASE WHEN old_amount IS NULL OR new_amount IS NULL THEN 1 ELSE 0 END) AS old_new_null_rows,
       MIN(insert_date) AS first_insert_date,
       MAX(insert_date) AS last_insert_date
FROM dbo.Product_amount_Change
UNION ALL
SELECT N'inventory_change_sources', N'Product_amount_update', COUNT_BIG(*), COUNT_BIG(DISTINCT product_id), COUNT_BIG(DISTINCT store_id), SUM(CASE WHEN old_amount IS NULL OR new_amount IS NULL THEN 1 ELSE 0 END), MIN(insert_date), MAX(insert_date)
FROM dbo.Product_amount_update
UNION ALL
SELECT N'inventory_change_sources', N'Product_amount_reg_update', COUNT_BIG(*), COUNT_BIG(DISTINCT product_id), COUNT_BIG(DISTINCT store_id), SUM(CASE WHEN old_amount IS NULL OR new_amount IS NULL THEN 1 ELSE 0 END), MIN(insert_date), MAX(insert_date)
FROM dbo.Product_amount_reg_update;

SELECT N'inventory_workflow_population' AS diagnostic,
       N'Start_stock_header' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Start_stock_header
UNION ALL SELECT N'inventory_workflow_population', N'Start_stock_details', COUNT_BIG(*) FROM dbo.Start_stock_details
UNION ALL SELECT N'inventory_workflow_population', N'Store_convert_header', COUNT_BIG(*) FROM dbo.Store_convert_header
UNION ALL SELECT N'inventory_workflow_population', N'Store_convert_details', COUNT_BIG(*) FROM dbo.Store_convert_details
UNION ALL SELECT N'inventory_workflow_population', N'Shortcoming', COUNT_BIG(*) FROM dbo.Shortcoming;

SELECT N'shortcoming_reference_coverage' AS diagnostic,
       COUNT_BIG(*) AS shortage_rows,
       SUM(CASE WHEN sh.product_id IS NOT NULL THEN 1 ELSE 0 END) AS product_id_present,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS product_matched_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS vendor_matched_rows,
       SUM(CASE WHEN sh.amount < 0 THEN 1 ELSE 0 END) AS negative_amount_rows,
       SUM(CASE WHEN sh.amount = 0 THEN 1 ELSE 0 END) AS zero_amount_rows
FROM dbo.Shortcoming AS sh
LEFT JOIN dbo.Products AS p ON p.product_id = sh.product_id
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = sh.vendor_id;

/* 05. Customer, actor, and financial-reporting boundaries */
SELECT N'customer_reporting_scope' AS diagnostic,
       COUNT_BIG(*) AS customer_rows,
       COUNT_BIG(DISTINCT customer_id) AS distinct_customer_ids,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(customer_name_ar)),N'') IS NOT NULL THEN 1 ELSE 0 END) AS arabic_name_present,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(mobile)),N'') IS NOT NULL THEN 1 ELSE 0 END) AS mobile_present,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(tel)),N'') IS NOT NULL THEN 1 ELSE 0 END) AS telephone_present
FROM dbo.Customer;

SELECT N'actor_reporting_scope' AS diagnostic,
       COUNT_BIG(*) AS employee_rows,
       COUNT_BIG(DISTINCT emp_id) AS distinct_employee_ids,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(emp_name_ar)),N'') IS NOT NULL THEN 1 ELSE 0 END) AS arabic_name_present
FROM dbo.Employee;

WITH financial_reference_flags AS (
    SELECT gf_all.gf_id,
           CASE WHEN EXISTS (
               SELECT 1 FROM dbo.Sales_header AS h
               WHERE h.gf_id = gf_all.gf_id AND h.gf_id <> 0
           ) THEN 1 ELSE 0 END AS sales_reference_matched,
           CASE WHEN EXISTS (
               SELECT 1 FROM dbo.Purchase_header AS ph
               WHERE ph.gf_id = gf_all.gf_id AND ph.gf_id <> 0
           ) THEN 1 ELSE 0 END AS purchase_reference_matched
    FROM dbo.Gedo_Financial AS gf_all
)
SELECT N'financial_reporting_boundary' AS diagnostic,
       COUNT_BIG(*) AS financial_source_rows,
       SUM(sales_reference_matched) AS sales_reference_matched,
       SUM(purchase_reference_matched) AS purchase_reference_matched,
       SUM(CASE WHEN gf_all.gf_value > 0 THEN 1 ELSE 0 END) AS positive_value_rows,
       SUM(CASE WHEN gf_all.gf_value < 0 THEN 1 ELSE 0 END) AS negative_value_rows,
       SUM(CASE WHEN gf_all.gf_value = 0 THEN 1 ELSE 0 END) AS zero_value_rows
FROM dbo.Gedo_Financial AS gf_all
INNER JOIN financial_reference_flags AS flags ON flags.gf_id = gf_all.gf_id;

/* 06. Safe completion marker */
SELECT N'profile_completed' AS diagnostic,
       N'aggregate_only' AS output_mode,
       N'no_source_records_selected' AS privacy_boundary,
       N'report_formulas_not_approved' AS interpretation_boundary;
