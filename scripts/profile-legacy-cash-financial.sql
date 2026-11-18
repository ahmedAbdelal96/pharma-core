/*
  PharmaCore legacy CashFinancial aggregate profiler.

  Safety contract:
  - Run only against the dated, isolated LocalDB restore named below.
  - Refuse a different database, SQL Server instance, or writable target.
  - Select aggregate distributions and reconciliation diagnostics only.
  - Never select source names, notes, account numbers, cheque numbers,
    customer/supplier contacts, credentials, or individual financial rows.
  - The output is evidence, not an accounting codebook or posting approval.
*/
USE [PharmaCoreLegacyAnalysis_20261117];
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF DB_NAME() <> N'PharmaCoreLegacyAnalysis_20261117'
    THROW 51000, 'Refusing to profile the wrong database.', 1;

IF COALESCE(CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')), N'') NOT LIKE N'LOCALDB#%'
    THROW 51001, 'Refusing a non-LocalDB instance.', 1;

IF COALESCE(CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')), N'') <> N'READ_ONLY'
    THROW 51002, 'Refusing a writable analysis database.', 1;

/* 01. Provenance and exact source counts */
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

SELECT N'exact_source_count' AS diagnostic, N'Gedo_Financial' AS table_name, COUNT_BIG(*) AS exact_rows FROM dbo.Gedo_Financial
UNION ALL SELECT N'exact_source_count', N'Gedo_customers', COUNT_BIG(*) FROM dbo.Gedo_customers
UNION ALL SELECT N'exact_source_count', N'Gedo_Vendors', COUNT_BIG(*) FROM dbo.Gedo_Vendors
UNION ALL SELECT N'exact_source_count', N'Account_Tree', COUNT_BIG(*) FROM dbo.Account_Tree
UNION ALL SELECT N'exact_source_count', N'Cash_depots', COUNT_BIG(*) FROM dbo.Cash_depots
UNION ALL SELECT N'exact_source_count', N'Cash_disk_close', COUNT_BIG(*) FROM dbo.Cash_disk_close
UNION ALL SELECT N'exact_source_count', N'Co_bank', COUNT_BIG(*) FROM dbo.Co_bank
UNION ALL SELECT N'exact_source_count', N'Checks', COUNT_BIG(*) FROM dbo.Checks
UNION ALL SELECT N'exact_source_count', N'Tuning_accounts', COUNT_BIG(*) FROM dbo.Tuning_accounts
UNION ALL SELECT N'exact_source_count', N'Tuning_accounts_reason', COUNT_BIG(*) FROM dbo.Tuning_accounts_reason
UNION ALL SELECT N'exact_source_count', N'Gedo_employee', COUNT_BIG(*) FROM dbo.Gedo_employee
UNION ALL SELECT N'exact_source_count', N'Gedo_installment', COUNT_BIG(*) FROM dbo.Gedo_installment
UNION ALL SELECT N'exact_source_count', N'installment', COUNT_BIG(*) FROM dbo.installment
UNION ALL SELECT N'exact_source_count', N'installment_state', COUNT_BIG(*) FROM dbo.installment_state
UNION ALL SELECT N'exact_source_count', N'Employee_cash_advance', COUNT_BIG(*) FROM dbo.Employee_cash_advance
UNION ALL SELECT N'exact_source_count', N'Sales_header', COUNT_BIG(*) FROM dbo.Sales_header
UNION ALL SELECT N'exact_source_count', N'Sales_details', COUNT_BIG(*) FROM dbo.Sales_details
UNION ALL SELECT N'exact_source_count', N'Back_sales_header', COUNT_BIG(*) FROM dbo.Back_sales_header
UNION ALL SELECT N'exact_source_count', N'Back_Sales_details', COUNT_BIG(*) FROM dbo.Back_Sales_details
UNION ALL SELECT N'exact_source_count', N'Purchase_header', COUNT_BIG(*) FROM dbo.Purchase_header
UNION ALL SELECT N'exact_source_count', N'Purchase_details', COUNT_BIG(*) FROM dbo.Purchase_details
UNION ALL SELECT N'exact_source_count', N'Back_purchase_header', COUNT_BIG(*) FROM dbo.Back_purchase_header
UNION ALL SELECT N'exact_source_count', N'Back_purchase_details', COUNT_BIG(*) FROM dbo.Back_purchase_details
UNION ALL SELECT N'exact_source_count', N'Customer', COUNT_BIG(*) FROM dbo.Customer
UNION ALL SELECT N'exact_source_count', N'Vendor', COUNT_BIG(*) FROM dbo.Vendor;

SELECT N'constraint_inventory' AS diagnostic,
       COUNT_BIG(*) AS declared_foreign_keys
FROM sys.foreign_keys
WHERE is_ms_shipped = 0;

/* 02. Gedo_Financial identity, completeness, chronology, and money shape */
SELECT N'gedo_financial_identity' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(gf_id) AS non_null_gf_id,
       COUNT_BIG(DISTINCT gf_id) AS distinct_gf_id,
       COUNT_BIG(gf_code) AS non_null_gf_code,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(gf_code)), N'')) AS distinct_nonblank_gf_code,
       COUNT_BIG(insert_date) AS insert_date_present,
       COUNT_BIG(update_date) AS update_date_present,
       COUNT_BIG(gf_actual_cashier) AS actual_cashier_present,
       COUNT_BIG(gf_computer) AS computer_present,
       COUNT_BIG(gf_notes) AS notes_present
FROM dbo.Gedo_Financial;

SELECT N'gedo_financial_field_nulls' AS diagnostic,
       SUM(CASE WHEN gf_code IS NULL THEN 1 ELSE 0 END) AS gf_code_null,
       SUM(CASE WHEN gf_gedo_type IS NULL THEN 1 ELSE 0 END) AS gf_gedo_type_null,
       SUM(CASE WHEN gf_value IS NULL THEN 1 ELSE 0 END) AS gf_value_null,
       SUM(CASE WHEN gf_from_type IS NULL THEN 1 ELSE 0 END) AS gf_from_type_null,
       SUM(CASE WHEN gf_from_id IS NULL THEN 1 ELSE 0 END) AS gf_from_id_null,
       SUM(CASE WHEN gf_to_type IS NULL THEN 1 ELSE 0 END) AS gf_to_type_null,
       SUM(CASE WHEN gf_to_id IS NULL THEN 1 ELSE 0 END) AS gf_to_id_null,
       SUM(CASE WHEN gf_form_type IS NULL THEN 1 ELSE 0 END) AS gf_form_type_null,
       SUM(CASE WHEN insert_uid IS NULL THEN 1 ELSE 0 END) AS insert_uid_null,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_null
FROM dbo.Gedo_Financial;

SELECT N'gedo_financial_value_shape' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN gf_value = 0 THEN 1 ELSE 0 END) AS zero_value_rows,
       SUM(CASE WHEN gf_value > 0 THEN 1 ELSE 0 END) AS positive_value_rows,
       SUM(CASE WHEN gf_value < 0 THEN 1 ELSE 0 END) AS negative_value_rows,
       SUM(CASE WHEN gf_value <> ROUND(gf_value, 2) THEN 1 ELSE 0 END) AS more_than_two_decimal_places,
       MIN(gf_value) AS min_value,
       MAX(gf_value) AS max_value,
       SUM(CONVERT(decimal(38, 4), gf_value)) AS aggregate_value,
       MIN(insert_date) AS first_insert_date,
       MAX(insert_date) AS last_insert_date
FROM dbo.Gedo_Financial;

SELECT N'gedo_financial_duplicate_candidates' AS diagnostic,
       N'gf_code' AS candidate_field,
       COUNT_BIG(*) AS duplicate_groups,
       COALESCE(SUM(group_count - 1), 0) AS duplicate_excess,
       MAX(group_count) AS largest_group
FROM (
    SELECT NULLIF(LTRIM(RTRIM(gf_code)), N'') AS candidate_value, COUNT_BIG(*) AS group_count
    FROM dbo.Gedo_Financial
    WHERE NULLIF(LTRIM(RTRIM(gf_code)), N'') IS NOT NULL
    GROUP BY NULLIF(LTRIM(RTRIM(gf_code)), N'')
    HAVING COUNT_BIG(*) > 1
) AS duplicate_codes;

SELECT N'gedo_financial_date_coverage' AS diagnostic,
       CONVERT(char(7), insert_date, 120) AS year_month,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN gf_value > 0 THEN 1 ELSE 0 END) AS positive_rows,
       SUM(CASE WHEN gf_value < 0 THEN 1 ELSE 0 END) AS negative_rows,
       SUM(CASE WHEN gf_value = 0 THEN 1 ELSE 0 END) AS zero_rows
FROM dbo.Gedo_Financial
GROUP BY CONVERT(char(7), insert_date, 120)
ORDER BY year_month;

/* 03. Raw financial type buckets and combinations. These are not decoded meanings. */
SELECT N'gedo_financial_type_bucket' AS diagnostic,
       N'gf_gedo_type' AS field_name,
       COALESCE(CONVERT(varchar(40), gf_gedo_type), '<NULL>') AS raw_bucket,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN gf_value > 0 THEN 1 ELSE 0 END) AS positive_rows,
       SUM(CASE WHEN gf_value < 0 THEN 1 ELSE 0 END) AS negative_rows,
       SUM(CASE WHEN gf_value = 0 THEN 1 ELSE 0 END) AS zero_rows
FROM dbo.Gedo_Financial
GROUP BY gf_gedo_type;

SELECT N'gedo_financial_type_bucket' AS diagnostic,
       N'gf_from_type' AS field_name,
       COALESCE(CONVERT(varchar(40), gf_from_type), '<NULL>') AS raw_bucket,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(gf_from_id) AS from_id_present
FROM dbo.Gedo_Financial
GROUP BY gf_from_type;

SELECT N'gedo_financial_type_bucket' AS diagnostic,
       N'gf_to_type' AS field_name,
       COALESCE(CONVERT(varchar(40), gf_to_type), '<NULL>') AS raw_bucket,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(gf_to_id) AS to_id_present
FROM dbo.Gedo_Financial
GROUP BY gf_to_type;

SELECT N'gedo_financial_type_bucket' AS diagnostic,
       N'gf_form_type' AS field_name,
       COALESCE(CONVERT(varchar(40), gf_form_type), '<NULL>') AS raw_bucket,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN gf_value > 0 THEN 1 ELSE 0 END) AS positive_rows,
       SUM(CASE WHEN gf_value < 0 THEN 1 ELSE 0 END) AS negative_rows
FROM dbo.Gedo_Financial
GROUP BY gf_form_type;

SELECT N'gedo_financial_type_combination' AS diagnostic,
       COALESCE(CONVERT(varchar(40), gf_gedo_type), '<NULL>') AS gedo_type_bucket,
       COALESCE(CONVERT(varchar(40), gf_from_type), '<NULL>') AS from_type_bucket,
       COALESCE(CONVERT(varchar(40), gf_to_type), '<NULL>') AS to_type_bucket,
       COALESCE(CONVERT(varchar(40), gf_form_type), '<NULL>') AS form_type_bucket,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN gf_value > 0 THEN 1 ELSE 0 END) AS positive_rows,
       SUM(CASE WHEN gf_value < 0 THEN 1 ELSE 0 END) AS negative_rows,
       SUM(CASE WHEN gf_value = 0 THEN 1 ELSE 0 END) AS zero_rows,
       MIN(insert_date) AS first_insert_date,
       MAX(insert_date) AS last_insert_date
FROM dbo.Gedo_Financial
GROUP BY gf_gedo_type, gf_from_type, gf_to_type, gf_form_type
ORDER BY row_count DESC;

SELECT N'gedo_financial_internal_reference_candidates' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN gf_from_type = gf_to_type THEN 1 ELSE 0 END) AS same_from_to_type_rows,
       SUM(CASE WHEN gf_from_id IS NOT NULL AND gf_to_id IS NOT NULL AND gf_from_id = gf_to_id THEN 1 ELSE 0 END) AS same_from_to_id_rows,
       SUM(CASE WHEN gf_from_id IS NOT NULL AND gf_to_id IS NOT NULL AND gf_from_id <> gf_to_id THEN 1 ELSE 0 END) AS different_from_to_id_rows
FROM dbo.Gedo_Financial;

/* 04. Candidate endpoint overlaps. Numeric overlap is explicitly labelled candidate only. */
SELECT N'gedo_financial_endpoint_customer_overlap' AS diagnostic,
       N'gf_from_id' AS endpoint,
       COUNT_BIG(*) AS non_null_endpoint_rows,
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS customer_overlap_rows,
       COUNT_BIG(DISTINCT CASE WHEN c.customer_id IS NOT NULL THEN gf.gf_from_id END) AS distinct_customer_ids,
       SUM(CASE WHEN c.customer_id IS NULL THEN 1 ELSE 0 END) AS no_customer_overlap_rows
FROM dbo.Gedo_Financial AS gf
LEFT JOIN dbo.Customer AS c ON c.customer_id = gf.gf_from_id
WHERE gf.gf_from_id IS NOT NULL
UNION ALL
SELECT N'gedo_financial_endpoint_customer_overlap', N'gf_to_id', COUNT_BIG(*),
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END),
       COUNT_BIG(DISTINCT CASE WHEN c.customer_id IS NOT NULL THEN gf.gf_to_id END),
       SUM(CASE WHEN c.customer_id IS NULL THEN 1 ELSE 0 END)
FROM dbo.Gedo_Financial AS gf
LEFT JOIN dbo.Customer AS c ON c.customer_id = gf.gf_to_id
WHERE gf.gf_to_id IS NOT NULL;

SELECT N'gedo_financial_endpoint_vendor_overlap' AS diagnostic,
       N'gf_from_id' AS endpoint,
       COUNT_BIG(*) AS non_null_endpoint_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS vendor_overlap_rows,
       COUNT_BIG(DISTINCT CASE WHEN v.vendor_id IS NOT NULL THEN gf.gf_from_id END) AS distinct_vendor_ids,
       SUM(CASE WHEN v.vendor_id IS NULL THEN 1 ELSE 0 END) AS no_vendor_overlap_rows
FROM dbo.Gedo_Financial AS gf
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = gf.gf_from_id
WHERE gf.gf_from_id IS NOT NULL
UNION ALL
SELECT N'gedo_financial_endpoint_vendor_overlap', N'gf_to_id', COUNT_BIG(*),
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END),
       COUNT_BIG(DISTINCT CASE WHEN v.vendor_id IS NOT NULL THEN gf.gf_to_id END),
       SUM(CASE WHEN v.vendor_id IS NULL THEN 1 ELSE 0 END)
FROM dbo.Gedo_Financial AS gf
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = gf.gf_to_id
WHERE gf.gf_to_id IS NOT NULL;

/* 05. Customer/vendor financial history and hypothetical formula diagnostics. */
SELECT N'gedo_customers_shape' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(gc_id) AS non_null_gc_id,
       COUNT_BIG(DISTINCT gc_id) AS distinct_gc_id,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(gf_id)), N'') IS NULL THEN 1 ELSE 0 END) AS blank_gf_id,
       SUM(CASE WHEN customer_id IS NULL THEN 1 ELSE 0 END) AS null_customer_id,
       SUM(CASE WHEN gc_for_him > 0 THEN 1 ELSE 0 END) AS for_him_positive,
       SUM(CASE WHEN gc_for_him < 0 THEN 1 ELSE 0 END) AS for_him_negative,
       SUM(CASE WHEN gc_for_him = 0 THEN 1 ELSE 0 END) AS for_him_zero,
       SUM(CASE WHEN gc_for_me > 0 THEN 1 ELSE 0 END) AS for_me_positive,
       SUM(CASE WHEN gc_for_me < 0 THEN 1 ELSE 0 END) AS for_me_negative,
       SUM(CASE WHEN gc_for_me = 0 THEN 1 ELSE 0 END) AS for_me_zero,
       SUM(CASE WHEN total > 0 THEN 1 ELSE 0 END) AS total_positive,
       SUM(CASE WHEN total < 0 THEN 1 ELSE 0 END) AS total_negative,
       SUM(CASE WHEN total = 0 THEN 1 ELSE 0 END) AS total_zero
FROM dbo.Gedo_customers;

SELECT N'gedo_customers_financial_reference' AS diagnostic,
       COUNT_BIG(*) AS customer_history_rows,
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS customer_id_matched,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS gf_text_matched,
       SUM(CASE WHEN c.customer_id IS NOT NULL AND gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS both_matched,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS gf_unmatched
FROM dbo.Gedo_customers AS gc
LEFT JOIN dbo.Customer AS c ON c.customer_id = gc.customer_id
LEFT JOIN dbo.Gedo_Financial AS gf ON CONVERT(varchar(50), gf.gf_id) = LTRIM(RTRIM(gc.gf_id));

SELECT N'gedo_customers_hypothetical_formula' AS diagnostic,
       COUNT_BIG(*) AS matched_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - CONVERT(decimal(38,4),gc.total)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_total,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - ABS(CONVERT(decimal(38,4),gc.total))) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_abs_total,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - CONVERT(decimal(38,4),gc.gc_for_him)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_for_him,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - ABS(CONVERT(decimal(38,4),gc.gc_for_him))) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_abs_for_him,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - CONVERT(decimal(38,4),gc.gc_for_me)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_for_me,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - ABS(CONVERT(decimal(38,4),gc.gc_for_me))) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_abs_for_me
FROM dbo.Gedo_customers AS gc
JOIN dbo.Gedo_Financial AS gf ON CONVERT(varchar(50), gf.gf_id) = LTRIM(RTRIM(gc.gf_id));

SELECT N'gedo_customers_type_formula_cross_tab' AS diagnostic,
       COALESCE(CONVERT(varchar(40), gc.gc_type), '<NULL>') AS customer_type_bucket,
       COALESCE(CONVERT(varchar(40), gc.Flag), '<NULL>') AS flag_bucket,
       COALESCE(CONVERT(varchar(40), gf.gf_gedo_type), '<NULL>') AS financial_type_bucket,
       COUNT_BIG(*) AS matched_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - CONVERT(decimal(38,4),gc.total)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_total
FROM dbo.Gedo_customers AS gc
JOIN dbo.Gedo_Financial AS gf ON CONVERT(varchar(50), gf.gf_id) = LTRIM(RTRIM(gc.gf_id))
GROUP BY gc.gc_type, gc.Flag, gf.gf_gedo_type;

SELECT N'gedo_vendors_shape' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(gv_id) AS non_null_gv_id,
       COUNT_BIG(DISTINCT gv_id) AS distinct_gv_id,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(gf_id)), N'') IS NULL THEN 1 ELSE 0 END) AS blank_gf_id,
       SUM(CASE WHEN vendor_id IS NULL THEN 1 ELSE 0 END) AS null_vendor_id,
       SUM(CASE WHEN gv_for_him > 0 THEN 1 ELSE 0 END) AS for_him_positive,
       SUM(CASE WHEN gv_for_him < 0 THEN 1 ELSE 0 END) AS for_him_negative,
       SUM(CASE WHEN gv_for_him = 0 THEN 1 ELSE 0 END) AS for_him_zero,
       SUM(CASE WHEN gv_for_me > 0 THEN 1 ELSE 0 END) AS for_me_positive,
       SUM(CASE WHEN gv_for_me < 0 THEN 1 ELSE 0 END) AS for_me_negative,
       SUM(CASE WHEN gv_for_me = 0 THEN 1 ELSE 0 END) AS for_me_zero,
       SUM(CASE WHEN total > 0 THEN 1 ELSE 0 END) AS total_positive,
       SUM(CASE WHEN total < 0 THEN 1 ELSE 0 END) AS total_negative,
       SUM(CASE WHEN total = 0 THEN 1 ELSE 0 END) AS total_zero
FROM dbo.Gedo_Vendors;

SELECT N'gedo_vendors_financial_reference' AS diagnostic,
       COUNT_BIG(*) AS vendor_history_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS vendor_id_matched,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS gf_text_matched,
       SUM(CASE WHEN v.vendor_id IS NOT NULL AND gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS both_matched,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS gf_unmatched
FROM dbo.Gedo_Vendors AS gv
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = gv.vendor_id
LEFT JOIN dbo.Gedo_Financial AS gf ON CONVERT(varchar(50), gf.gf_id) = LTRIM(RTRIM(gv.gf_id));

SELECT N'gedo_vendors_hypothetical_formula' AS diagnostic,
       COUNT_BIG(*) AS matched_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - CONVERT(decimal(38,4),gv.total)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_total,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - ABS(CONVERT(decimal(38,4),gv.total))) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_abs_total,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - CONVERT(decimal(38,4),gv.gv_for_him)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_for_him,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - ABS(CONVERT(decimal(38,4),gv.gv_for_him))) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_abs_for_him,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - CONVERT(decimal(38,4),gv.gv_for_me)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_for_me,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - ABS(CONVERT(decimal(38,4),gv.gv_for_me))) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_abs_for_me
FROM dbo.Gedo_Vendors AS gv
JOIN dbo.Gedo_Financial AS gf ON CONVERT(varchar(50), gf.gf_id) = LTRIM(RTRIM(gv.gf_id));

SELECT N'gedo_vendors_type_formula_cross_tab' AS diagnostic,
       COALESCE(CONVERT(varchar(40), gv.gv_type), '<NULL>') AS vendor_type_bucket,
       COALESCE(CONVERT(varchar(40), gv.Flag), '<NULL>') AS flag_bucket,
       COALESCE(CONVERT(varchar(40), gf.gf_gedo_type), '<NULL>') AS financial_type_bucket,
       COUNT_BIG(*) AS matched_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf.gf_value) - CONVERT(decimal(38,4),gv.total)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_total
FROM dbo.Gedo_Vendors AS gv
JOIN dbo.Gedo_Financial AS gf ON CONVERT(varchar(50), gf.gf_id) = LTRIM(RTRIM(gv.gf_id))
GROUP BY gv.gv_type, gv.Flag, gf.gf_gedo_type;

SELECT N'customer_vendor_snapshot_shape' AS diagnostic,
       N'Customer' AS source_table,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN customer_current_money > 0 THEN 1 ELSE 0 END) AS current_positive,
       SUM(CASE WHEN customer_current_money < 0 THEN 1 ELSE 0 END) AS current_negative,
       SUM(CASE WHEN customer_current_money = 0 THEN 1 ELSE 0 END) AS current_zero,
       MIN(customer_current_money) AS current_min,
       MAX(customer_current_money) AS current_max,
       SUM(CONVERT(decimal(38,4), customer_current_money)) AS current_aggregate,
       SUM(CASE WHEN customer_start_money <> 0 THEN 1 ELSE 0 END) AS nonzero_start,
       SUM(CASE WHEN customer_max_money <> 0 THEN 1 ELSE 0 END) AS nonzero_max
FROM dbo.Customer
UNION ALL
SELECT N'customer_vendor_snapshot_shape', N'Vendor', COUNT_BIG(*),
       SUM(CASE WHEN vendor_current_money > 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN vendor_current_money < 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN vendor_current_money = 0 THEN 1 ELSE 0 END),
       MIN(vendor_current_money), MAX(vendor_current_money),
       SUM(CONVERT(decimal(38,4), vendor_current_money)),
       SUM(CASE WHEN vendor_start_money <> 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN vendor_max_money <> 0 THEN 1 ELSE 0 END)
FROM dbo.Vendor;

/* 06. Account tree, cash depots, banks, and auxiliary financial structures */
SELECT N'account_tree_shape' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(account_id) AS non_null_account_id,
       COUNT_BIG(DISTINCT account_id) AS distinct_account_id,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(account_code)), N'')) AS distinct_nonblank_codes,
       SUM(CASE WHEN account_major IS NULL THEN 1 ELSE 0 END) AS null_major,
       SUM(CASE WHEN account_major = 0 THEN 1 ELSE 0 END) AS zero_major,
       SUM(CASE WHEN account_major IS NOT NULL AND account_major <> 0 THEN 1 ELSE 0 END) AS nonzero_major,
       SUM(CASE WHEN account_start_money = 0 THEN 1 ELSE 0 END) AS zero_start_money,
       SUM(CASE WHEN account_start_money <> 0 THEN 1 ELSE 0 END) AS nonzero_start_money
FROM dbo.Account_Tree;

SELECT N'account_tree_parent_candidate' AS diagnostic,
       COUNT_BIG(*) AS nonzero_major_rows,
       SUM(CASE WHEN parent.account_id IS NOT NULL THEN 1 ELSE 0 END) AS major_matches_account_id,
       SUM(CASE WHEN parent.account_id IS NULL THEN 1 ELSE 0 END) AS unmatched_major_candidates,
       SUM(CASE WHEN parent.account_id = child.account_id THEN 1 ELSE 0 END) AS self_parent_candidates
FROM dbo.Account_Tree AS child
LEFT JOIN dbo.Account_Tree AS parent ON parent.account_id = child.account_major
WHERE child.account_major IS NOT NULL AND child.account_major <> 0;

SELECT N'cash_depots_shape' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(cash_depot_id) AS non_null_ids,
       COUNT_BIG(DISTINCT cash_depot_id) AS distinct_ids,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(cash_depot_code)), N'')) AS distinct_nonblank_codes,
       SUM(CASE WHEN cash_depot_class IS NULL THEN 1 ELSE 0 END) AS class_null,
       SUM(CASE WHEN cash_depot_current_money > 0 THEN 1 ELSE 0 END) AS current_positive,
       SUM(CASE WHEN cash_depot_current_money < 0 THEN 1 ELSE 0 END) AS current_negative,
       SUM(CASE WHEN cash_depot_current_money = 0 THEN 1 ELSE 0 END) AS current_zero,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(account_number)), N'') IS NULL THEN 1 ELSE 0 END) AS blank_account_number,
       SUM(CASE WHEN cd.bank_id IS NULL OR cd.bank_id = 0 THEN 1 ELSE 0 END) AS no_bank_reference,
       SUM(CASE WHEN b.bank_id IS NOT NULL THEN 1 ELSE 0 END) AS bank_reference_matched
FROM dbo.Cash_depots AS cd
LEFT JOIN dbo.Co_bank AS b ON b.bank_id = cd.bank_id;

SELECT N'bank_shape' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       COUNT_BIG(bank_id) AS non_null_ids,
       COUNT_BIG(DISTINCT bank_id) AS distinct_ids,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(bank_code)), N'')) AS distinct_nonblank_codes
FROM dbo.Co_bank;

SELECT N'auxiliary_financial_structures' AS diagnostic,
       N'Cash_disk_close' AS table_name, COUNT_BIG(*) AS exact_rows FROM dbo.Cash_disk_close
UNION ALL SELECT N'auxiliary_financial_structures', N'Branches_Cash_disk_close', COUNT_BIG(*) FROM dbo.Branches_Cash_disk_close
UNION ALL SELECT N'auxiliary_financial_structures', N'Checks', COUNT_BIG(*) FROM dbo.Checks
UNION ALL SELECT N'auxiliary_financial_structures', N'Tuning_accounts', COUNT_BIG(*) FROM dbo.Tuning_accounts
UNION ALL SELECT N'auxiliary_financial_structures', N'Tuning_accounts_reason', COUNT_BIG(*) FROM dbo.Tuning_accounts_reason
UNION ALL SELECT N'auxiliary_financial_structures', N'Employee_cash_advance', COUNT_BIG(*) FROM dbo.Employee_cash_advance
UNION ALL SELECT N'auxiliary_financial_structures', N'Gedo_employee', COUNT_BIG(*) FROM dbo.Gedo_employee
UNION ALL SELECT N'auxiliary_financial_structures', N'Gedo_installment', COUNT_BIG(*) FROM dbo.Gedo_installment
UNION ALL SELECT N'auxiliary_financial_structures', N'installment', COUNT_BIG(*) FROM dbo.installment
UNION ALL SELECT N'auxiliary_financial_structures', N'installment_state', COUNT_BIG(*) FROM dbo.installment_state;

/* 07. Sales and purchase financial reference coverage and cardinality */
SELECT N'financial_reference_coverage' AS diagnostic,
       N'Sales_header.gf_id' AS source_field,
       COUNT_BIG(*) AS source_rows,
       SUM(CASE WHEN h.gf_id IS NULL OR h.gf_id = 0 THEN 1 ELSE 0 END) AS null_or_zero_reference,
       SUM(CASE WHEN h.gf_id IS NOT NULL AND h.gf_id <> 0 AND gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_financial_reference,
       SUM(CASE WHEN h.gf_id IS NOT NULL AND h.gf_id <> 0 AND gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_nonzero_reference
FROM dbo.Sales_header AS h LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
UNION ALL
SELECT N'financial_reference_coverage', N'Back_sales_header.gf_id', COUNT_BIG(*),
       SUM(CASE WHEN h.gf_id IS NULL OR h.gf_id = 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN h.gf_id IS NOT NULL AND h.gf_id <> 0 AND gf.gf_id IS NOT NULL THEN 1 ELSE 0 END),
       SUM(CASE WHEN h.gf_id IS NOT NULL AND h.gf_id <> 0 AND gf.gf_id IS NULL THEN 1 ELSE 0 END)
FROM dbo.Back_sales_header AS h LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
UNION ALL
SELECT N'financial_reference_coverage', N'Purchase_header.gf_id', COUNT_BIG(*),
       SUM(CASE WHEN h.gf_id IS NULL OR h.gf_id = 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN h.gf_id IS NOT NULL AND h.gf_id <> 0 AND gf.gf_id IS NOT NULL THEN 1 ELSE 0 END),
       SUM(CASE WHEN h.gf_id IS NOT NULL AND h.gf_id <> 0 AND gf.gf_id IS NULL THEN 1 ELSE 0 END)
FROM dbo.Purchase_header AS h LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
UNION ALL
SELECT N'financial_reference_coverage', N'Back_purchase_header.gf_id', COUNT_BIG(*),
       SUM(CASE WHEN h.gf_id IS NULL OR h.gf_id = 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN h.gf_id IS NOT NULL AND h.gf_id <> 0 AND gf.gf_id IS NOT NULL THEN 1 ELSE 0 END),
       SUM(CASE WHEN h.gf_id IS NOT NULL AND h.gf_id <> 0 AND gf.gf_id IS NULL THEN 1 ELSE 0 END)
FROM dbo.Back_purchase_header AS h LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
UNION ALL
SELECT N'financial_reference_coverage', N'Sales_details.back_gf_id', COUNT_BIG(*),
       SUM(CASE WHEN d.back_gf_id IS NULL OR d.back_gf_id = 0 THEN 1 ELSE 0 END),
       SUM(CASE WHEN d.back_gf_id IS NOT NULL AND d.back_gf_id <> 0 AND gf.gf_id IS NOT NULL THEN 1 ELSE 0 END),
       SUM(CASE WHEN d.back_gf_id IS NOT NULL AND d.back_gf_id <> 0 AND gf.gf_id IS NULL THEN 1 ELSE 0 END)
FROM dbo.Sales_details AS d LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = d.back_gf_id;

SELECT N'financial_reference_cardinality' AS diagnostic,
       N'Sales_header.gf_id' AS source_field,
       COUNT_BIG(*) AS referenced_financial_ids,
       COALESCE(SUM(reference_count - 1), 0) AS duplicate_reference_excess,
       MAX(reference_count) AS max_source_rows_per_financial_id,
       SUM(CASE WHEN reference_count > 1 THEN 1 ELSE 0 END) AS ids_referenced_by_multiple_rows
FROM (
    SELECT gf_id, COUNT_BIG(*) AS reference_count
    FROM dbo.Sales_header
    WHERE gf_id IS NOT NULL AND gf_id <> 0
    GROUP BY gf_id
) AS sales_refs
UNION ALL
SELECT N'financial_reference_cardinality', N'Purchase_header.gf_id', COUNT_BIG(*),
       COALESCE(SUM(reference_count - 1), 0), MAX(reference_count),
       SUM(CASE WHEN reference_count > 1 THEN 1 ELSE 0 END)
FROM (
    SELECT gf_id, COUNT_BIG(*) AS reference_count
    FROM dbo.Purchase_header
    WHERE gf_id IS NOT NULL AND gf_id <> 0
    GROUP BY gf_id
) AS purchase_refs
UNION ALL
SELECT N'financial_reference_cardinality', N'Gedo_Vendors.gf_id', COUNT_BIG(*),
       COALESCE(SUM(reference_count - 1), 0), MAX(reference_count),
       SUM(CASE WHEN reference_count > 1 THEN 1 ELSE 0 END)
FROM (
    SELECT NULLIF(LTRIM(RTRIM(gf_id)), N'') AS gf_id, COUNT_BIG(*) AS reference_count
    FROM dbo.Gedo_Vendors
    WHERE NULLIF(LTRIM(RTRIM(gf_id)), N'') IS NOT NULL
    GROUP BY NULLIF(LTRIM(RTRIM(gf_id)), N'')
) AS vendor_refs;

/* 08. Candidate amount/date reconciliation; a match is not an accounting proof. */
WITH sale_matches AS (
    SELECT h.sales_id, h.gf_id, h.bill_date, h.total_bill, h.total_after_disc, h.total_bill_net, h.bill_cash,
           h.network_money, h.money_change, gf.gf_value, gf.insert_date AS financial_date,
           CASE WHEN refs.reference_count > 1 THEN 1 ELSE 0 END AS ambiguous_reference
    FROM dbo.Sales_header AS h
    JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
    JOIN (SELECT gf_id, COUNT_BIG(*) AS reference_count FROM dbo.Sales_header WHERE gf_id IS NOT NULL AND gf_id <> 0 GROUP BY gf_id) AS refs
      ON refs.gf_id = h.gf_id
    WHERE h.gf_id IS NOT NULL AND h.gf_id <> 0
)
SELECT N'sales_financial_amount_date_candidate' AS diagnostic,
       COUNT_BIG(*) AS matched_document_rows,
       SUM(CASE WHEN ambiguous_reference = 0 THEN 1 ELSE 0 END) AS unambiguous_document_rows,
       SUM(CASE WHEN ambiguous_reference = 1 THEN 1 ELSE 0 END) AS ambiguous_document_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),total_bill)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_total_bill,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),total_after_disc)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_after_discount,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),total_bill_net)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_net_total,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),bill_cash)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_bill_cash,
       SUM(CASE WHEN DATEDIFF(day, financial_date, bill_date) = 0 THEN 1 ELSE 0 END) AS same_day,
       MIN(DATEDIFF(day, financial_date, bill_date)) AS min_financial_to_document_days,
       MAX(DATEDIFF(day, financial_date, bill_date)) AS max_financial_to_document_days,
       MAX(ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),total_bill))) AS max_total_difference
FROM sale_matches;

WITH purchase_matches AS (
    SELECT h.purchase_id, h.gf_id, h.bill_date, h.total_bill, gf.gf_value, gf.insert_date AS financial_date,
           CASE WHEN refs.reference_count > 1 THEN 1 ELSE 0 END AS ambiguous_reference
    FROM dbo.Purchase_header AS h
    JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
    JOIN (SELECT gf_id, COUNT_BIG(*) AS reference_count FROM dbo.Purchase_header WHERE gf_id IS NOT NULL AND gf_id <> 0 GROUP BY gf_id) AS refs
      ON refs.gf_id = h.gf_id
    WHERE h.gf_id IS NOT NULL AND h.gf_id <> 0
)
SELECT N'purchase_financial_amount_date_candidate' AS diagnostic,
       COUNT_BIG(*) AS matched_document_rows,
       SUM(CASE WHEN ambiguous_reference = 0 THEN 1 ELSE 0 END) AS unambiguous_document_rows,
       SUM(CASE WHEN ambiguous_reference = 1 THEN 1 ELSE 0 END) AS ambiguous_document_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),total_bill)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_total_bill,
       SUM(CASE WHEN DATEDIFF(day, financial_date, bill_date) = 0 THEN 1 ELSE 0 END) AS same_day,
       MIN(DATEDIFF(day, financial_date, bill_date)) AS min_financial_to_document_days,
       MAX(DATEDIFF(day, financial_date, bill_date)) AS max_financial_to_document_days,
       MAX(ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),total_bill))) AS max_total_difference
FROM purchase_matches;

WITH return_matches AS (
    SELECT h.back_sales_id, h.gf_id, h.insert_date AS document_date, h.total_bill_net, h.bill_cash,
           h.network_money, h.money_change, gf.gf_value, gf.insert_date AS financial_date
    FROM dbo.Back_sales_header AS h
    JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
    WHERE h.gf_id IS NOT NULL AND h.gf_id <> 0
)
SELECT N'sales_return_financial_amount_date_candidate' AS diagnostic,
       COUNT_BIG(*) AS matched_return_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),total_bill_net)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_net_total,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),bill_cash)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_bill_cash,
       SUM(CASE WHEN DATEDIFF(day, financial_date, document_date) = 0 THEN 1 ELSE 0 END) AS same_day,
       MIN(DATEDIFF(day, financial_date, document_date)) AS min_financial_to_document_days,
       MAX(DATEDIFF(day, financial_date, document_date)) AS max_financial_to_document_days
FROM return_matches;

WITH purchase_return_matches AS (
    SELECT h.back_purchase_id, h.gf_id, h.insert_date AS document_date, h.total, gf.gf_value, gf.insert_date AS financial_date
    FROM dbo.Back_purchase_header AS h
    JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
    WHERE h.gf_id IS NOT NULL AND h.gf_id <> 0
)
SELECT N'purchase_return_financial_amount_date_candidate' AS diagnostic,
       COUNT_BIG(*) AS matched_return_rows,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4),gf_value) - CONVERT(decimal(38,4),total)) <= 0.01 THEN 1 ELSE 0 END) AS gf_equals_total,
       SUM(CASE WHEN DATEDIFF(day, financial_date, document_date) = 0 THEN 1 ELSE 0 END) AS same_day,
       MIN(DATEDIFF(day, financial_date, document_date)) AS min_financial_to_document_days,
       MAX(DATEDIFF(day, financial_date, document_date)) AS max_financial_to_document_days
FROM purchase_return_matches;

/* 09. Sales/POS payment-shaped fields, without assigning tender meaning. */
SELECT N'sales_payment_shaped_fields' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN bill_cash > 0 THEN 1 ELSE 0 END) AS bill_cash_positive,
       SUM(CASE WHEN bill_cash < 0 THEN 1 ELSE 0 END) AS bill_cash_negative,
       SUM(CASE WHEN bill_cash = 0 THEN 1 ELSE 0 END) AS bill_cash_zero,
       MIN(bill_cash) AS bill_cash_min,
       MAX(bill_cash) AS bill_cash_max,
       SUM(CASE WHEN network_money > 0 THEN 1 ELSE 0 END) AS network_money_positive,
       SUM(CASE WHEN network_money < 0 THEN 1 ELSE 0 END) AS network_money_negative,
       SUM(CASE WHEN network_money = 0 THEN 1 ELSE 0 END) AS network_money_zero,
       SUM(CASE WHEN money_change > 0 THEN 1 ELSE 0 END) AS money_change_positive,
       SUM(CASE WHEN money_change < 0 THEN 1 ELSE 0 END) AS money_change_negative,
       SUM(CASE WHEN money_change = 0 THEN 1 ELSE 0 END) AS money_change_zero,
       MIN(money_change) AS money_change_min,
       MAX(money_change) AS money_change_max,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4), bill_cash) - CONVERT(decimal(38,4), total_bill)) <= 0.01 THEN 1 ELSE 0 END) AS bill_cash_equals_total_bill,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4), bill_cash) - CONVERT(decimal(38,4), total_bill_net)) <= 0.01 THEN 1 ELSE 0 END) AS bill_cash_equals_net_total
FROM dbo.Sales_header;

SELECT N'sales_payment_type_cross_tab' AS diagnostic,
       COALESCE(CONVERT(varchar(40), sale_class), '<NULL>') AS sale_class_bucket,
       COALESCE(CONVERT(varchar(40), class), '<NULL>') AS class_bucket,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN network_money = 0 THEN 1 ELSE 0 END) AS network_zero,
       SUM(CASE WHEN bill_cash < 0 THEN 1 ELSE 0 END) AS bill_cash_negative,
       SUM(CASE WHEN money_change < 0 THEN 1 ELSE 0 END) AS change_negative,
       SUM(CASE WHEN money_change > 0 THEN 1 ELSE 0 END) AS change_positive
FROM dbo.Sales_header
GROUP BY sale_class, class;

SELECT N'sales_candidate_change_formula' AS diagnostic,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4), bill_cash) - CONVERT(decimal(38,4), total_bill) - CONVERT(decimal(38,4), money_change)) <= 0.01 THEN 1 ELSE 0 END) AS bill_cash_minus_total_equals_change,
       SUM(CASE WHEN ABS(CONVERT(decimal(38,4), bill_cash) - CONVERT(decimal(38,4), total_bill_net) - CONVERT(decimal(38,4), money_change)) <= 0.01 THEN 1 ELSE 0 END) AS bill_cash_minus_net_equals_change,
       MAX(ABS(CONVERT(decimal(38,4), bill_cash) - CONVERT(decimal(38,4), total_bill) - CONVERT(decimal(38,4), money_change))) AS max_first_formula_difference
FROM dbo.Sales_header;

/* 10. Source chronology and actor coverage relevant to posting/reconciliation. */
SELECT N'source_date_coverage' AS diagnostic,
       N'Gedo_Financial.insert_date' AS source_field,
       MIN(insert_date) AS first_date,
       MAX(insert_date) AS last_date,
       COUNT_BIG(insert_date) AS present_rows
FROM dbo.Gedo_Financial
UNION ALL SELECT N'source_date_coverage', N'Sales_header.bill_date', MIN(bill_date), MAX(bill_date), COUNT_BIG(bill_date) FROM dbo.Sales_header
UNION ALL SELECT N'source_date_coverage', N'Sales_header.insert_date', MIN(insert_date), MAX(insert_date), COUNT_BIG(insert_date) FROM dbo.Sales_header
UNION ALL SELECT N'source_date_coverage', N'Purchase_header.bill_date', MIN(bill_date), MAX(bill_date), COUNT_BIG(bill_date) FROM dbo.Purchase_header
UNION ALL SELECT N'source_date_coverage', N'Purchase_header.insert_date', MIN(insert_date), MAX(insert_date), COUNT_BIG(insert_date) FROM dbo.Purchase_header;

SELECT N'financial_actor_coverage' AS diagnostic,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(insert_uid)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS insert_uid_nonblank,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(update_uid)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS update_uid_nonblank,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(gf_actual_cashier)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS actual_cashier_nonblank,
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(gf_computer)), N'') IS NOT NULL THEN 1 ELSE 0 END) AS computer_nonblank,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(insert_uid)), N'')) AS distinct_insert_uids,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(gf_actual_cashier)), N'')) AS distinct_actual_cashiers,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(gf_computer)), N'')) AS distinct_computers
FROM dbo.Gedo_Financial;

SELECT N'document_actor_coverage' AS diagnostic,
       N'Sales_header' AS source_table,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN cashier_id IS NOT NULL AND cashier_id <> 0 THEN 1 ELSE 0 END) AS cashier_present,
       SUM(CASE WHEN insert_uid IS NOT NULL AND insert_uid <> 0 THEN 1 ELSE 0 END) AS insert_actor_present,
       SUM(CASE WHEN update_uid IS NOT NULL AND update_uid <> 0 THEN 1 ELSE 0 END) AS update_actor_present
FROM dbo.Sales_header
UNION ALL
SELECT N'document_actor_coverage', N'Purchase_header', COUNT_BIG(*),
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(cashier_id)), N'') IS NOT NULL THEN 1 ELSE 0 END),
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(insert_uid)), N'') IS NOT NULL THEN 1 ELSE 0 END),
       SUM(CASE WHEN NULLIF(LTRIM(RTRIM(update_uid)), N'') IS NOT NULL THEN 1 ELSE 0 END)
FROM dbo.Purchase_header;

/* 11. Safe final marker for automated execution evidence. */
SELECT N'profile_completed' AS diagnostic,
       N'aggregate_only' AS output_mode,
       N'no_source_records_selected' AS privacy_boundary,
       N'accounting_meanings_not_decoded' AS interpretation_boundary;
