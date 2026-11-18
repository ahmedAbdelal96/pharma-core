/*
  PharmaCore safe aggregate profile for Sales/POS discovery.

  Execution contract:
  - Run only against PharmaCoreLegacyAnalysis_20261117 or another explicitly
    approved isolated, read-only restore of the approved backup.
  - Return counts, distributions, join coverage, and arithmetic diagnostics only.
  - Never select customer names, contacts, invoice text, notes, credentials,
    or individual financial transactions into a saved result.
  - Raw class/status/type/unit values are aggregate buckets only; their meaning
    remains UNKNOWN until confirmed by pharmacy owners/application evidence.
*/
SET NOCOUNT ON;
USE [PharmaCoreLegacyAnalysis_20261117];

/* 01. Scope, table counts, keys, and source constraint evidence */
SELECT N'profile_database' AS metric, DB_NAME() AS value_text;
SELECT t.name AS table_name, SUM(p.rows) AS metadata_row_count
FROM sys.tables AS t
JOIN sys.partitions AS p ON p.object_id=t.object_id AND p.index_id IN (0,1)
WHERE t.name IN (N'Sales_header',N'Sales_details',N'Back_sales_header',N'Back_Sales_details',
                 N'Sales_delivery_header',N'Sales_delivery_details',N'Sale_classes',
                 N'Customer',N'Customer_Class',N'Gedo_customers',N'Products',
                 N'Product_Amount',N'Stores',N'Employee',N'Cash_disk_close',
                 N'Gedo_Financial',N'Cash_depots',N'Checks',N'Account_Tree',N'user_login')
GROUP BY t.name ORDER BY t.name;
SELECT N'Sales_header' AS exact_table_name, COUNT_BIG(*) AS exact_row_count, CAST(24667 AS bigint) AS prior_metadata_count FROM dbo.Sales_header
UNION ALL SELECT N'Sales_details', COUNT_BIG(*), CAST(39768 AS bigint) FROM dbo.Sales_details
UNION ALL SELECT N'Back_sales_header', COUNT_BIG(*), CAST(1183 AS bigint) FROM dbo.Back_sales_header
UNION ALL SELECT N'Back_Sales_details', COUNT_BIG(*), CAST(1388 AS bigint) FROM dbo.Back_Sales_details;
SELECT name AS exact_table_name FROM sys.tables
WHERE name IN (N'Shift',N'Safe',N'Payments',N'CashierSessions',N'Sales_header_Temp',N'Sales_details_Temp')
ORDER BY name;
SELECT N'declared_foreign_keys' AS metric, COUNT_BIG(*) AS value_number FROM sys.foreign_keys;
SELECT t.name AS table_name, i.name AS primary_key_name, ic.key_ordinal, c.name AS primary_key_column
FROM sys.tables AS t
JOIN sys.indexes AS i ON i.object_id=t.object_id AND i.is_primary_key=1
JOIN sys.index_columns AS ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns AS c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE t.name IN (N'Sales_header',N'Sales_details',N'Back_sales_header',N'Back_Sales_details',N'Customer',N'Customer_Class',N'Gedo_customers')
ORDER BY t.name,ic.key_ordinal;

/* 02. Primary/candidate key quality and document number duplicates */
SELECT N'Sales_header.sales_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT sales_id) AS distinct_non_null_count,
       SUM(CASE WHEN sales_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Sales_header;
SELECT N'Sales_details.sales_details_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT sales_details_id) AS distinct_non_null_count,
       SUM(CASE WHEN sales_details_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Sales_details;
SELECT N'Sales_details.sales_id_details_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT CONVERT(varchar(40),sales_id)+N'|'+CONVERT(varchar(40),details_id)) AS distinct_composite_count
FROM dbo.Sales_details;
SELECT N'Back_sales_header.back_sales_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT back_sales_id) AS distinct_non_null_count,
       SUM(CASE WHEN back_sales_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Back_sales_header;
SELECT N'Back_Sales_details.back_sales_details_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT back_sales_details_id) AS distinct_non_null_count,
       SUM(CASE WHEN back_sales_details_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Back_Sales_details;
SELECT N'Back_Sales_details.back_sales_id_details_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT CONVERT(varchar(40),back_sales_id)+N'|'+CONVERT(varchar(40),details_id)) AS distinct_composite_count
FROM dbo.Back_Sales_details;
SELECT N'Sales_header.bill_number' AS identifier,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN bill_number IS NULL OR LTRIM(RTRIM(bill_number))=N'' THEN 1 ELSE 0 END) AS blank_or_null_count,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(bill_number)),N'')) AS distinct_non_blank_count
FROM dbo.Sales_header;
SELECT N'duplicate_non_blank_sales_bill_numbers' AS metric, COUNT_BIG(*) AS duplicate_group_count,
       COALESCE(SUM(group_count-1),0) AS duplicate_excess_rows
FROM (
    SELECT LTRIM(RTRIM(bill_number)) AS bill_number, COUNT_BIG(*) AS group_count
    FROM dbo.Sales_header
    WHERE bill_number IS NOT NULL AND LTRIM(RTRIM(bill_number))<>N''
    GROUP BY LTRIM(RTRIM(bill_number)) HAVING COUNT_BIG(*)>1
) AS d;

/* 03. Header/detail reconciliation and the exact prior candidate-set gap */
SELECT N'Sales_details_to_Sales_header' AS diagnostic,
       COUNT_BIG(*) AS source_detail_rows,
       SUM(CASE WHEN d.sales_id IS NULL THEN 1 ELSE 0 END) AS null_sales_id_rows,
       SUM(CASE WHEN h.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_header_rows,
       SUM(CASE WHEN h.sales_id IS NULL AND d.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS missing_header_rows,
       COUNT_BIG(*)-SUM(CASE WHEN h.sales_id IS NOT NULL THEN 1 ELSE 0 END)-SUM(CASE WHEN h.sales_id IS NULL AND d.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS other_rows
FROM dbo.Sales_details AS d
LEFT JOIN dbo.Sales_header AS h ON h.sales_id=d.sales_id;
SELECT N'Sales_details_join_cardinality' AS diagnostic,
       COUNT_BIG(*) AS join_rows,
       COUNT_BIG(DISTINCT d.sales_details_id) AS distinct_source_detail_rows,
       COUNT_BIG(*)-COUNT_BIG(DISTINCT d.sales_details_id) AS duplicate_join_rows
FROM dbo.Sales_details AS d
JOIN dbo.Sales_header AS h ON h.sales_id=d.sales_id;
SELECT N'Sales_details_product_reconciliation' AS diagnostic,
       COUNT_BIG(*) AS source_detail_rows,
       SUM(CASE WHEN d.product_id IS NULL THEN 1 ELSE 0 END) AS null_product_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_product_rows,
       SUM(CASE WHEN p.product_id IS NULL AND d.product_id IS NOT NULL THEN 1 ELSE 0 END) AS missing_product_rows,
       COUNT_BIG(*)-SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END)-SUM(CASE WHEN p.product_id IS NULL AND d.product_id IS NOT NULL THEN 1 ELSE 0 END) AS other_rows
FROM dbo.Sales_details AS d
LEFT JOIN dbo.Products AS p ON p.product_id=d.product_id;
SELECT N'Sales_details_exact_reconciliation' AS diagnostic,
       COUNT_BIG(*) AS total_source_rows,
       SUM(CASE WHEN h.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_39747_candidate_set,
       SUM(CASE WHEN h.sales_id IS NULL AND d.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS unmatched_21_candidate_set,
       SUM(CASE WHEN d.sales_id IS NULL THEN 1 ELSE 0 END) AS null_key_rows,
       COUNT_BIG(*)-SUM(CASE WHEN h.sales_id IS NOT NULL THEN 1 ELSE 0 END)-SUM(CASE WHEN h.sales_id IS NULL AND d.sales_id IS NOT NULL THEN 1 ELSE 0 END)-SUM(CASE WHEN d.sales_id IS NULL THEN 1 ELSE 0 END) AS excluded_other_rows
FROM dbo.Sales_details AS d
LEFT JOIN dbo.Sales_header AS h ON h.sales_id=d.sales_id;

/* 04. Sale header completeness, chronology, classes, and details presence */
SELECT N'Sales_header.completeness' AS diagnostic,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN bill_number IS NULL OR LTRIM(RTRIM(bill_number))=N'' THEN 1 ELSE 0 END) AS missing_bill_number,
       SUM(CASE WHEN bill_date IS NULL THEN 1 ELSE 0 END) AS missing_bill_date,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS missing_insert_date,
       SUM(CASE WHEN update_uid IS NULL THEN 1 ELSE 0 END) AS missing_update_uid,
       SUM(CASE WHEN update_date IS NULL THEN 1 ELSE 0 END) AS missing_update_date,
       MIN(bill_date) AS min_bill_date, MAX(bill_date) AS max_bill_date,
       MIN(insert_date) AS min_insert_date, MAX(insert_date) AS max_insert_date
FROM dbo.Sales_header;
SELECT N'Sales_header.date_order' AS diagnostic,
       SUM(CASE WHEN bill_date IS NULL OR insert_date IS NULL THEN 1 ELSE 0 END) AS missing_comparison_rows,
       SUM(CASE WHEN bill_date < insert_date THEN 1 ELSE 0 END) AS bill_before_insert,
       SUM(CASE WHEN bill_date = insert_date THEN 1 ELSE 0 END) AS same_timestamp,
       SUM(CASE WHEN bill_date > insert_date THEN 1 ELSE 0 END) AS bill_after_insert
FROM dbo.Sales_header;
SELECT N'Sales_header.class' AS field_name, COALESCE(CONVERT(varchar(40),class),N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Sales_header GROUP BY class;
SELECT N'Sales_header.sale_class' AS field_name, COALESCE(CONVERT(varchar(40),sale_class),N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Sales_header GROUP BY sale_class;
SELECT N'Sales_header.back' AS field_name, COALESCE(back,N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Sales_header GROUP BY back;
SELECT N'Sale_classes' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Sale_classes;
SELECT N'header_detail_presence' AS diagnostic,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN d.sales_id IS NULL THEN 1 ELSE 0 END) AS headers_without_details,
       SUM(CASE WHEN d.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS headers_with_details
FROM dbo.Sales_header AS h
LEFT JOIN (SELECT sales_id FROM dbo.Sales_details GROUP BY sales_id) AS d ON d.sales_id=h.sales_id;
SELECT N'detail_count_per_header' AS diagnostic,
       MIN(line_count) AS min_lines, MAX(line_count) AS max_lines,
       SUM(CASE WHEN line_count=1 THEN 1 ELSE 0 END) AS one_line_headers,
       SUM(CASE WHEN line_count>1 THEN 1 ELSE 0 END) AS multi_line_headers
FROM (SELECT sales_id,COUNT_BIG(*) AS line_count FROM dbo.Sales_details GROUP BY sales_id) AS x;

/* 05. Product, store, employee, and inventory snapshot candidate coverage */
SELECT N'Sales_header.store_id_to_Stores' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN s.store_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Sales_header AS h LEFT JOIN dbo.Stores AS s ON s.store_id=h.store_id
WHERE h.store_id IS NOT NULL;
SELECT N'Sales_details.product_id_to_Products' AS relationship, COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN p.product_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Sales_details AS d LEFT JOIN dbo.Products AS p ON p.product_id=d.product_id;
SELECT N'Sales_header.cashier_id_to_Employee' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Sales_header AS h LEFT JOIN dbo.Employee AS e ON e.emp_id=h.cashier_id
WHERE h.cashier_id IS NOT NULL;
SELECT N'Sales_header.insert_uid_to_Employee' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Sales_header AS h LEFT JOIN dbo.Employee AS e ON e.emp_id=h.insert_uid
WHERE h.insert_uid IS NOT NULL;
SELECT N'Sales_details_to_Product_Amount' AS relationship, COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN pa.pa_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_snapshot_rows,
       SUM(CASE WHEN pa.pa_id IS NULL THEN 1 ELSE 0 END) AS unmatched_snapshot_rows
FROM dbo.Sales_details AS d
JOIN dbo.Sales_header AS h ON h.sales_id=d.sales_id
LEFT JOIN dbo.Product_Amount AS pa ON pa.store_id=h.store_id AND pa.product_id=d.product_id AND pa.counter_id=d.counter_id;

/* 06. Customer identity, sentinel buckets, classes, contracts, and financial candidates */
SELECT N'Sales_header.customer_id_coverage' AS diagnostic,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN h.customer_id IS NULL THEN 1 ELSE 0 END) AS null_customer_rows,
       SUM(CASE WHEN h.customer_id=0 THEN 1 ELSE 0 END) AS zero_customer_rows,
       SUM(CASE WHEN h.customer_id<0 THEN 1 ELSE 0 END) AS negative_customer_rows,
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_customer_rows,
       SUM(CASE WHEN h.customer_id IS NOT NULL AND c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_non_null_customer_rows,
       COUNT_BIG(DISTINCT h.customer_id) AS distinct_customer_values
FROM dbo.Sales_header AS h LEFT JOIN dbo.Customer AS c ON c.customer_id=h.customer_id;
SELECT N'unmatched_customer_value_buckets' AS field_name,
       h.customer_id AS raw_source_key_bucket,
       COUNT_BIG(*) AS row_count
FROM dbo.Sales_header AS h
LEFT JOIN dbo.Customer AS c ON c.customer_id=h.customer_id
WHERE h.customer_id IS NOT NULL AND c.customer_id IS NULL
GROUP BY h.customer_id
ORDER BY row_count DESC;
SELECT N'customer_category_by_sale_class' AS diagnostic,
       COALESCE(CONVERT(varchar(40),h.sale_class),N'<NULL>') AS sale_class_bucket,
       SUM(CASE WHEN h.customer_id IS NULL THEN 1 ELSE 0 END) AS null_customer_rows,
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_customer_rows,
       SUM(CASE WHEN h.customer_id IS NOT NULL AND c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_customer_rows,
       COUNT_BIG(*) AS row_count
FROM dbo.Sales_header AS h
LEFT JOIN dbo.Customer AS c ON c.customer_id=h.customer_id
GROUP BY h.sale_class;
SELECT N'Sales_header.customer_class_reference' AS relationship,
       COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN cc.customer_class_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN cc.customer_class_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Customer AS c
LEFT JOIN dbo.Customer_Class AS cc ON cc.customer_class_id=c.customer_class_id
WHERE c.customer_class_id IS NOT NULL;
SELECT N'Gedo_customers.customer_id_to_Customer' AS relationship,
       COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Gedo_customers AS gc
LEFT JOIN dbo.Customer AS c ON c.customer_id=gc.customer_id
WHERE gc.customer_id IS NOT NULL;
SELECT N'Back_sales_header.customer_id_categories' AS diagnostic,
       SUM(CASE WHEN customer_id IS NULL THEN 1 ELSE 0 END) AS null_customer_rows,
       SUM(CASE WHEN customer_id=0 THEN 1 ELSE 0 END) AS zero_customer_rows,
       SUM(CASE WHEN customer_id<0 THEN 1 ELSE 0 END) AS negative_customer_rows,
       COUNT_BIG(DISTINCT customer_id) AS distinct_customer_values
FROM dbo.Back_sales_header;
SELECT N'Sales_header.gf_id_to_Gedo_Financial' AS relationship,
       COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Sales_header AS h
LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id=h.gf_id
WHERE h.gf_id IS NOT NULL;
SELECT N'Sales_details.back_gf_id_to_Gedo_Financial' AS relationship,
       COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Sales_details AS d
LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id=d.back_gf_id
WHERE d.back_gf_id IS NOT NULL;

/* 07. Quantity, units, counters, expiry, and return fields */
SELECT N'Sales_details.amount' AS field_name, COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN amount IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN amount>0 THEN 1 ELSE 0 END) AS positive_count,
       SUM(CASE WHEN amount=0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN amount<0 THEN 1 ELSE 0 END) AS negative_count,
       SUM(CASE WHEN amount<>FLOOR(amount) THEN 1 ELSE 0 END) AS fractional_count,
       MIN(amount) AS min_value, MAX(amount) AS max_value
FROM dbo.Sales_details;
SELECT N'Sales_details.sale_unit' AS field_name, COALESCE(CONVERT(varchar(40),sale_unit),N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Sales_details GROUP BY sale_unit;
SELECT N'Sales_details.sale_unit_change' AS field_name,
       SUM(CASE WHEN sale_unit_change IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN sale_unit_change=0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN sale_unit_change<0 THEN 1 ELSE 0 END) AS negative_count,
       MIN(sale_unit_change) AS min_value, MAX(sale_unit_change) AS max_value
FROM dbo.Sales_details;
SELECT N'Sales_details.counter_id' AS field_name, COUNT_BIG(DISTINCT counter_id) AS distinct_count,
       MIN(counter_id) AS min_value, MAX(counter_id) AS max_value
FROM dbo.Sales_details;
SELECT N'Sales_details.exp_date' AS field_name, COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN exp_date IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN exp_date=CONVERT(datetime,'19000101',112) THEN 1 ELSE 0 END) AS exactly_1900_count,
       SUM(CASE WHEN exp_date IS NOT NULL AND CONVERT(time,exp_date)<>CONVERT(time,'00:00:00') THEN 1 ELSE 0 END) AS non_midnight_count,
       MIN(exp_date) AS min_value, MAX(exp_date) AS max_value
FROM dbo.Sales_details;
SELECT N'Sales_details.back_fields' AS diagnostic,
       SUM(CASE WHEN back IS NULL THEN 1 ELSE 0 END) AS back_null,
       SUM(CASE WHEN back=0 THEN 1 ELSE 0 END) AS back_zero,
       SUM(CASE WHEN back=1 THEN 1 ELSE 0 END) AS back_one,
       SUM(CASE WHEN back_amount IS NULL THEN 1 ELSE 0 END) AS back_amount_null,
       SUM(CASE WHEN back_amount>0 THEN 1 ELSE 0 END) AS back_amount_positive,
       SUM(CASE WHEN back_unit IS NULL THEN 1 ELSE 0 END) AS back_unit_null
FROM dbo.Sales_details;
SELECT N'Back_Sales_details.back_amount' AS field_name,
       SUM(CASE WHEN back_amount IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN back_amount>0 THEN 1 ELSE 0 END) AS positive_count,
       SUM(CASE WHEN back_amount=0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN back_amount<0 THEN 1 ELSE 0 END) AS negative_count,
       SUM(CASE WHEN back_amount<>FLOOR(back_amount) THEN 1 ELSE 0 END) AS fractional_count,
       MIN(back_amount) AS min_value, MAX(back_amount) AS max_value
FROM dbo.Back_Sales_details;
SELECT N'Back_Sales_details.back_unit' AS field_name, COALESCE(CONVERT(varchar(40),back_unit),N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Back_Sales_details GROUP BY back_unit;
SELECT N'Back_Sales_details.exp_date' AS field_name, COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN exp_date IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN exp_date=CONVERT(datetime,'19000101',112) THEN 1 ELSE 0 END) AS exactly_1900_count,
       MIN(exp_date) AS min_value, MAX(exp_date) AS max_value
FROM dbo.Back_Sales_details;

/* 08. Prices, discounts, payment-like values, and safe arithmetic diagnostics */
WITH money_fields AS (
    SELECT N'Sales_header.bill_money_befor' AS field_name, CAST(bill_money_befor AS decimal(38,4)) AS value FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.total_bill', CAST(total_bill AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.total_after_disc', CAST(total_after_disc AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.total_bill_net', CAST(total_bill_net AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.total_disc_money', CAST(total_disc_money AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.total_product_disc', CAST(total_product_disc AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.bill_cash', CAST(bill_cash AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.bill_other_expenses', CAST(bill_other_expenses AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.network_money', CAST(network_money AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.money_change', CAST(money_change AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_header.major_customer_part', CAST(major_customer_part AS decimal(38,4)) FROM dbo.Sales_header
    UNION ALL SELECT N'Sales_details.sell_price', CAST(sell_price AS decimal(38,4)) FROM dbo.Sales_details
    UNION ALL SELECT N'Sales_details.buy_price', CAST(buy_price AS decimal(38,4)) FROM dbo.Sales_details
    UNION ALL SELECT N'Sales_details.disc_money', CAST(disc_money AS decimal(38,4)) FROM dbo.Sales_details
    UNION ALL SELECT N'Sales_details.total_sell', CAST(total_sell AS decimal(38,4)) FROM dbo.Sales_details
    UNION ALL SELECT N'Back_sales_header.total_bill_net', CAST(total_bill_net AS decimal(38,4)) FROM dbo.Back_sales_header
    UNION ALL SELECT N'Back_sales_header.bill_cash', CAST(bill_cash AS decimal(38,4)) FROM dbo.Back_sales_header
    UNION ALL SELECT N'Back_sales_header.network_money', CAST(network_money AS decimal(38,4)) FROM dbo.Back_sales_header
    UNION ALL SELECT N'Back_sales_header.money_change', CAST(money_change AS decimal(38,4)) FROM dbo.Back_sales_header
    UNION ALL SELECT N'Back_Sales_details.back_price', CAST(back_price AS decimal(38,4)) FROM dbo.Back_Sales_details
    UNION ALL SELECT N'Back_Sales_details.disc_money', CAST(disc_money AS decimal(38,4)) FROM dbo.Back_Sales_details
)
SELECT field_name, COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN value IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN value=0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN value<0 THEN 1 ELSE 0 END) AS negative_count,
       MIN(value) AS min_value, MAX(value) AS max_value
FROM money_fields GROUP BY field_name ORDER BY field_name;
SELECT N'Sales_header.percent_fields' AS field_group,
       SUM(CASE WHEN total_disc_per IS NULL THEN 1 ELSE 0 END) AS total_disc_per_null,
       SUM(CASE WHEN total_disc_per<0 THEN 1 ELSE 0 END) AS total_disc_per_negative,
       SUM(CASE WHEN customer_disc_per IS NULL THEN 1 ELSE 0 END) AS customer_disc_per_null,
       SUM(CASE WHEN customer_disc_per<0 THEN 1 ELSE 0 END) AS customer_disc_per_negative
FROM dbo.Sales_header;
SELECT N'Sales_details.percent_fields' AS field_group,
       SUM(CASE WHEN disc_per IS NULL THEN 1 ELSE 0 END) AS disc_per_null,
       SUM(CASE WHEN disc_per<0 THEN 1 ELSE 0 END) AS disc_per_negative,
       SUM(CASE WHEN sale_unit_change IS NULL THEN 1 ELSE 0 END) AS sale_unit_change_null
FROM dbo.Sales_details;

/* Candidate arithmetic only; no formula is approved by this diagnostic. */
WITH lines AS (
    SELECT sales_id,
           SUM(CAST(ISNULL(total_sell,0) AS decimal(38,6))) AS line_total_sell,
           SUM(CAST(ISNULL(amount,0) AS decimal(38,6))*CAST(ISNULL(sell_price,0) AS decimal(38,6))) AS amount_times_sell,
           SUM(CAST(ISNULL(disc_money,0) AS decimal(38,6))) AS line_discount
    FROM dbo.Sales_details GROUP BY sales_id
), c AS (
    SELECT h.class,h.sale_class,h.back,
           ABS(CAST(ISNULL(h.bill_money_befor,0) AS decimal(38,6))-ISNULL(l.line_total_sell,0)) AS diff_before,
           ABS(CAST(ISNULL(h.total_bill,0) AS decimal(38,6))-ISNULL(l.line_total_sell,0)) AS diff_total,
           ABS(CAST(ISNULL(h.total_after_disc,0) AS decimal(38,6))-ISNULL(l.line_total_sell,0)) AS diff_after_disc,
           ABS(CAST(ISNULL(h.total_bill_net,0) AS decimal(38,6))-ISNULL(l.line_total_sell,0)) AS diff_net,
           ABS(CAST(ISNULL(h.total_bill,0) AS decimal(38,6))-(ISNULL(l.line_total_sell,0)-CAST(ISNULL(h.total_disc_money,0) AS decimal(38,6)))) AS diff_total_minus_header_disc
    FROM dbo.Sales_header AS h LEFT JOIN lines AS l ON l.sales_id=h.sales_id
)
SELECT N'candidate_sale_total_arithmetic' AS diagnostic,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN diff_before<=0.01 THEN 1 ELSE 0 END) AS before_within_0_01,
       SUM(CASE WHEN diff_total<=0.01 THEN 1 ELSE 0 END) AS total_within_0_01,
       SUM(CASE WHEN diff_after_disc<=0.01 THEN 1 ELSE 0 END) AS after_disc_within_0_01,
       SUM(CASE WHEN diff_net<=0.01 THEN 1 ELSE 0 END) AS net_within_0_01,
       SUM(CASE WHEN diff_total_minus_header_disc<=0.01 THEN 1 ELSE 0 END) AS total_minus_header_disc_within_0_01,
       MAX(diff_total) AS max_total_difference
FROM c;
WITH lines AS (
    SELECT sales_id,
           SUM(CAST(ISNULL(total_sell,0) AS decimal(38,6))) AS line_total_sell
    FROM dbo.Sales_details GROUP BY sales_id
)
SELECT N'arithmetic_by_class' AS diagnostic,
       COALESCE(CONVERT(varchar(40),h.class),N'<NULL>') AS class_bucket,
       COALESCE(CONVERT(varchar(40),h.sale_class),N'<NULL>') AS sale_class_bucket,
       SUM(CASE WHEN ABS(CAST(ISNULL(h.total_bill,0) AS decimal(38,6))-ISNULL(l.line_total_sell,0))<=0.01 THEN 1 ELSE 0 END) AS within_0_01,
       SUM(CASE WHEN ABS(CAST(ISNULL(h.total_bill,0) AS decimal(38,6))-ISNULL(l.line_total_sell,0))>0.01 THEN 1 ELSE 0 END) AS over_0_01,
       MAX(ABS(CAST(ISNULL(h.total_bill,0) AS decimal(38,6))-ISNULL(l.line_total_sell,0))) AS max_difference
FROM dbo.Sales_header AS h LEFT JOIN lines AS l ON l.sales_id=h.sales_id
GROUP BY h.class,h.sale_class;

/* 09. Return linkage, line coverage, quantity/price reconciliation, and financial references */
SELECT N'Back_Sales_details_to_Back_sales_header' AS relationship, COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN h.back_sales_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN h.back_sales_id IS NULL THEN 1 ELSE 0 END) AS orphan_rows
FROM dbo.Back_Sales_details AS d LEFT JOIN dbo.Back_sales_header AS h ON h.back_sales_id=d.back_sales_id;
SELECT N'Back_sales_header.sales_id_to_Sales_header' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN h.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN h.sales_id IS NULL THEN 1 ELSE 0 END) AS orphan_rows
FROM dbo.Back_sales_header AS b LEFT JOIN dbo.Sales_header AS h ON h.sales_id=b.sales_id
WHERE b.sales_id IS NOT NULL;
SELECT N'Back_Sales_details.sales_id_to_Sales_header' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN h.sales_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN h.sales_id IS NULL THEN 1 ELSE 0 END) AS orphan_rows
FROM dbo.Back_Sales_details AS d LEFT JOIN dbo.Sales_header AS h ON h.sales_id=d.sales_id
WHERE d.sales_id IS NOT NULL;
SELECT N'Back_Sales_details.product_id_to_Products' AS relationship, COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN p.product_id IS NULL THEN 1 ELSE 0 END) AS orphan_rows
FROM dbo.Back_Sales_details AS d LEFT JOIN dbo.Products AS p ON p.product_id=d.product_id;
SELECT N'Back_Sales_details.original_line_pair' AS relationship,
       COUNT_BIG(*) AS return_detail_rows,
       SUM(CASE WHEN s.sales_details_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_source_line_pair,
       SUM(CASE WHEN s.sales_details_id IS NULL THEN 1 ELSE 0 END) AS unmatched_source_line_pair,
       COUNT_BIG(DISTINCT CONVERT(varchar(40),d.sales_id)+N'|'+CONVERT(varchar(40),d.details_id)) AS distinct_return_line_pairs
FROM dbo.Back_Sales_details AS d
LEFT JOIN dbo.Sales_details AS s ON s.sales_id=d.sales_id AND s.details_id=d.details_id;
SELECT N'Back_Sales_details.original_line_pair_duplicates' AS diagnostic,
       COUNT_BIG(*) AS duplicate_pair_groups,
       COALESCE(SUM(pair_count-1),0) AS duplicate_pair_excess
FROM (
    SELECT sales_id,details_id,COUNT_BIG(*) AS pair_count
    FROM dbo.Back_Sales_details
    GROUP BY sales_id,details_id
    HAVING COUNT_BIG(*)>1
) AS pairs;
SELECT N'Back_Sales_details.details_id_only_ambiguity' AS diagnostic,
       COUNT_BIG(*) AS return_detail_rows,
       SUM(CASE WHEN q.match_count=0 THEN 1 ELSE 0 END) AS no_details_id_match,
       SUM(CASE WHEN q.match_count=1 THEN 1 ELSE 0 END) AS one_details_id_match,
       SUM(CASE WHEN q.match_count>1 THEN 1 ELSE 0 END) AS ambiguous_details_id_match
FROM dbo.Back_Sales_details AS d
OUTER APPLY (SELECT COUNT_BIG(*) AS match_count FROM dbo.Sales_details AS s WHERE s.details_id=d.details_id) AS q;
SELECT N'Back_sales_header.customer_id_to_Customer' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN c.customer_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN c.customer_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_sales_header AS b LEFT JOIN dbo.Customer AS c ON c.customer_id=b.customer_id
WHERE b.customer_id IS NOT NULL;
SELECT N'Back_sales_header.cashier_id_to_Employee' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_sales_header AS b LEFT JOIN dbo.Employee AS e ON e.emp_id=b.cashier_id
WHERE b.cashier_id IS NOT NULL;
SELECT N'Back_sales_header.gf_id_to_Gedo_Financial' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_sales_header AS b LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id=b.gf_id
WHERE b.gf_id IS NOT NULL;
SELECT N'Back_Sales_details.back_gf_id_to_Gedo_Financial' AS relationship, COUNT_BIG(*) AS non_null_rows,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_Sales_details AS d LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id=d.back_gf_id
WHERE d.back_gf_id IS NOT NULL;

/* 10. Existing cash/shift/delivery evidence and raw financial type buckets */
SELECT N'Cash_disk_close' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Cash_disk_close;
SELECT N'Sales_delivery_header' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Sales_delivery_header;
SELECT N'Sales_delivery_details' AS table_name, COUNT_BIG(*) AS row_count FROM dbo.Sales_delivery_details;
SELECT N'Gedo_Financial.gf_gedo_type' AS field_name, COALESCE(CONVERT(varchar(40),gf_gedo_type),N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Gedo_Financial GROUP BY gf_gedo_type;
SELECT N'Gedo_Financial.gf_from_type' AS field_name, COALESCE(CONVERT(varchar(40),gf_from_type),N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Gedo_Financial GROUP BY gf_from_type;
SELECT N'Gedo_Financial.gf_to_type' AS field_name, COALESCE(CONVERT(varchar(40),gf_to_type),N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Gedo_Financial GROUP BY gf_to_type;
