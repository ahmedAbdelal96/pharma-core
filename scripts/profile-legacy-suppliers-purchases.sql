/*
  PharmaCore safe aggregate profile for Suppliers/Purchases discovery.

  Execution contract:
  - Run only against the isolated, read-only analysis database restored from the
    approved backup set.
  - This script returns counts, distributions, ranges, and reconciliation
    diagnostics only. It must not select source names, contacts, invoice text,
    notes, credentials, or individual financial records.
  - Raw status/type values are reported only as aggregate buckets; their
    operational meaning remains UNKNOWN until confirmed by pharmacy owners.
*/
SET NOCOUNT ON;
USE [PharmaCoreLegacyAnalysis_20261117];

/* 01. Scope, table counts, keys, and declared relationships */
SELECT N'profile_database' AS metric, DB_NAME() AS value_text, CAST(NULL AS bigint) AS value_number;

SELECT t.name AS table_name,
       SUM(p.rows) AS row_count
FROM sys.tables AS t
JOIN sys.partitions AS p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
WHERE t.name IN (N'Vendor',N'Companys',N'Product_Vendor',N'Gedo_Vendors',
                 N'Purchase_header',N'Purchase_details',N'Back_purchase_header',
                 N'Back_purchase_details',N'Order_header',N'Order_details',
                 N'Products',N'Product_Amount',N'Stores',N'Employee',N'Gedo_Financial')
GROUP BY t.name
ORDER BY t.name;

SELECT N'exact_table_count' AS metric, N'Temp_Purchase_header' AS table_name, COUNT_BIG(*) AS exact_row_count
FROM dbo.Temp_Purchase_header
UNION ALL
SELECT N'exact_table_count', N'Temp_Purchase_details', COUNT_BIG(*)
FROM dbo.Temp_Purchase_details
UNION ALL
SELECT N'exact_table_count', N'company_Owner', COUNT_BIG(*)
FROM dbo.company_Owner;

SELECT N'declared_foreign_keys' AS metric, COUNT_BIG(*) AS value_number
FROM sys.foreign_keys;

SELECT t.name AS table_name,
       i.name AS primary_key_name,
       ic.key_ordinal,
       c.name AS primary_key_column
FROM sys.tables AS t
JOIN sys.indexes AS i ON i.object_id = t.object_id AND i.is_primary_key = 1
JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
JOIN sys.columns AS c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE t.name IN (N'Vendor',N'Companys',N'Product_Vendor',N'Gedo_Vendors',
                 N'Purchase_header',N'Purchase_details',N'Back_purchase_header',
                 N'Back_purchase_details',N'Order_header',N'Order_details')
ORDER BY t.name, ic.key_ordinal;

/* 02. Candidate-key quality and document identifiers */
SELECT N'Vendor.vendor_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT vendor_id) AS distinct_non_null_count,
       SUM(CASE WHEN vendor_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Vendor;
SELECT N'Companys.company_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT company_id) AS distinct_non_null_count,
       SUM(CASE WHEN company_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Companys;
SELECT N'Product_Vendor.PV_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT PV_id) AS distinct_non_null_count,
       SUM(CASE WHEN PV_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Product_Vendor;
SELECT N'Purchase_header.purchase_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT purchase_id) AS distinct_non_null_count,
       SUM(CASE WHEN purchase_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Purchase_header;
SELECT N'Purchase_details.details_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT details_id) AS distinct_non_null_count,
       SUM(CASE WHEN details_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Purchase_details;
SELECT N'Back_purchase_header.back_purchase_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT back_purchase_id) AS distinct_non_null_count,
       SUM(CASE WHEN back_purchase_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Back_purchase_header;
SELECT N'Back_purchase_details.details_id' AS candidate_key, COUNT_BIG(*) AS row_count,
       COUNT_BIG(DISTINCT details_id) AS distinct_non_null_count,
       SUM(CASE WHEN details_id IS NULL THEN 1 ELSE 0 END) AS null_count
FROM dbo.Back_purchase_details;

SELECT N'Purchase_header.bill_number' AS identifier,
       COUNT_BIG(*) AS non_null_rows,
       COUNT_BIG(DISTINCT NULLIF(LTRIM(RTRIM(bill_number)), N'')) AS distinct_non_blank,
       SUM(CASE WHEN bill_number IS NULL OR LTRIM(RTRIM(bill_number)) = N'' THEN 1 ELSE 0 END) AS blank_or_null_count
FROM dbo.Purchase_header;
SELECT N'duplicate_non_blank_purchase_bill_numbers' AS metric, COUNT_BIG(*) AS duplicate_group_count,
       COALESCE(SUM(group_count - 1), 0) AS duplicate_excess_rows
FROM (
    SELECT LTRIM(RTRIM(bill_number)) AS bill_number, COUNT_BIG(*) AS group_count
    FROM dbo.Purchase_header
    WHERE bill_number IS NOT NULL AND LTRIM(RTRIM(bill_number)) <> N''
    GROUP BY LTRIM(RTRIM(bill_number))
    HAVING COUNT_BIG(*) > 1
) AS duplicates;

/* 03. Supplier/company/product relationships and reference coverage */
SELECT N'Product_Vendor.product_id_to_Products' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN p.product_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Product_Vendor AS pv
LEFT JOIN dbo.Products AS p ON p.product_id = pv.product_id;
SELECT N'Product_Vendor.vendor_id_to_Vendor' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN v.vendor_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Product_Vendor AS pv
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = pv.vendor_id;
SELECT N'Products.company_id_to_Companys' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN c.company_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN c.company_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Products AS p
LEFT JOIN dbo.Companys AS c ON c.company_id = p.company_id
WHERE p.company_id IS NOT NULL;
SELECT N'Gedo_Vendors.vendor_id_to_Vendor' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN v.vendor_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Gedo_Vendors AS gv
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = gv.vendor_id
WHERE gv.vendor_id IS NOT NULL;
SELECT N'Gedo_Vendors.gf_id_to_Gedo_Financial' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Gedo_Vendors AS gv
LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = CASE WHEN ISNUMERIC(gv.gf_id) = 1 THEN CONVERT(decimal(18,0), gv.gf_id) END
WHERE gv.gf_id IS NOT NULL AND LTRIM(RTRIM(gv.gf_id)) <> N'';

/* 04. Purchase and return header/detail relationships */
SELECT N'Purchase_details.purchase_id_to_Purchase_header' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN h.purchase_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN h.purchase_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Purchase_details AS d
LEFT JOIN dbo.Purchase_header AS h ON h.purchase_id = d.purchase_id;
SELECT N'Purchase_details.product_id_to_Products' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN p.product_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Purchase_details AS d
LEFT JOIN dbo.Products AS p ON p.product_id = d.product_id;
SELECT N'Purchase_header.vendor_id_to_Vendor' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN v.vendor_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Purchase_header AS h
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = h.vendor_id;
SELECT N'Purchase_header.store_id_to_Stores' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN s.store_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Purchase_header AS h
LEFT JOIN dbo.Stores AS s ON s.store_id = h.store_id;
SELECT N'Purchase_header.insert_uid_to_Employee' AS relationship,
       COUNT_BIG(*) AS non_null_parseable_child_rows,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Purchase_header AS h
LEFT JOIN dbo.Employee AS e ON e.emp_id = CASE WHEN ISNUMERIC(h.insert_uid) = 1 THEN CONVERT(decimal(18,0), h.insert_uid) END
WHERE h.insert_uid IS NOT NULL AND LTRIM(RTRIM(h.insert_uid)) <> N'';
SELECT N'Purchase_header.gf_id_to_Gedo_Financial' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Purchase_header AS h
LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
WHERE h.gf_id IS NOT NULL;
SELECT N'Purchase_header.order_id_to_Order_header' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN o.order_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN o.order_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Purchase_header AS h
LEFT JOIN dbo.Order_header AS o ON o.order_id = h.order_id
WHERE h.order_id IS NOT NULL;
SELECT N'Back_purchase_details.back_purchase_id_to_Back_purchase_header' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN h.back_purchase_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN h.back_purchase_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_purchase_details AS d
LEFT JOIN dbo.Back_purchase_header AS h ON h.back_purchase_id = d.back_purchase_id;
SELECT N'Back_purchase_details.product_id_to_Products' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN p.product_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN p.product_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_purchase_details AS d
LEFT JOIN dbo.Products AS p ON p.product_id = d.product_id;
SELECT N'Back_purchase_header.vendor_id_to_Vendor' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN v.vendor_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_purchase_header AS h
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = h.vendor_id
WHERE h.vendor_id IS NOT NULL;
SELECT N'Back_purchase_header.gf_id_to_Gedo_Financial' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN gf.gf_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN gf.gf_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_purchase_header AS h
LEFT JOIN dbo.Gedo_Financial AS gf ON gf.gf_id = h.gf_id
WHERE h.gf_id IS NOT NULL;
SELECT N'Back_purchase_header.store_id_to_Stores' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN s.store_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN s.store_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_purchase_header AS h
LEFT JOIN dbo.Stores AS s ON s.store_id = h.store_id
WHERE h.store_id IS NOT NULL;
SELECT N'Back_purchase_header.insert_uid_to_Employee' AS relationship,
       COUNT_BIG(*) AS non_null_parseable_child_rows,
       SUM(CASE WHEN e.emp_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN e.emp_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Back_purchase_header AS h
LEFT JOIN dbo.Employee AS e ON e.emp_id = CASE WHEN ISNUMERIC(h.insert_uid) = 1 THEN CONVERT(decimal(18,0), h.insert_uid) END
WHERE h.insert_uid IS NOT NULL AND LTRIM(RTRIM(h.insert_uid)) <> N'';
SELECT N'Purchase_header.back_number_to_Back_purchase_header_id' AS relationship,
       COUNT_BIG(*) AS non_blank_child_rows,
       SUM(CASE WHEN b.back_purchase_id IS NOT NULL THEN 1 ELSE 0 END) AS numeric_id_matches,
       SUM(CASE WHEN b.back_purchase_id IS NULL THEN 1 ELSE 0 END) AS unmatched_or_non_numeric
FROM dbo.Purchase_header AS h
LEFT JOIN dbo.Back_purchase_header AS b ON b.back_purchase_id = CASE WHEN ISNUMERIC(h.back_number) = 1 THEN CONVERT(decimal(18,0), h.back_number) END
WHERE h.back_number IS NOT NULL AND LTRIM(RTRIM(h.back_number)) <> N'';
SELECT N'Purchase_details.to_Product_Amount_by_store_product_counter' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN pa.pa_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_snapshot_rows,
       SUM(CASE WHEN pa.pa_id IS NULL THEN 1 ELSE 0 END) AS unmatched_snapshot_rows
FROM dbo.Purchase_details AS d
JOIN dbo.Purchase_header AS h ON h.purchase_id = d.purchase_id
LEFT JOIN dbo.Product_Amount AS pa ON pa.store_id = h.store_id AND pa.product_id = d.product_id AND pa.counter_id = d.counter_id;
SELECT N'Back_purchase_details.to_Product_Amount_by_store_product_counter' AS relationship,
       COUNT_BIG(*) AS child_rows,
       SUM(CASE WHEN pa.pa_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_snapshot_rows,
       SUM(CASE WHEN pa.pa_id IS NULL THEN 1 ELSE 0 END) AS unmatched_snapshot_rows
FROM dbo.Back_purchase_details AS d
JOIN dbo.Back_purchase_header AS h ON h.back_purchase_id = d.back_purchase_id
LEFT JOIN dbo.Product_Amount AS pa ON pa.store_id = h.store_id AND pa.product_id = d.product_id AND pa.counter_id = d.counter_id;

/* 05. Purchase dates, quantities, and unit evidence */
SELECT N'purchase_date_vs_entry_date' AS metric,
       SUM(CASE WHEN bill_date IS NULL THEN 1 ELSE 0 END) AS bill_date_null,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_null,
       SUM(CASE WHEN bill_date < insert_date THEN 1 ELSE 0 END) AS bill_before_entry,
       SUM(CASE WHEN bill_date = insert_date THEN 1 ELSE 0 END) AS same_timestamp,
       SUM(CASE WHEN bill_date > insert_date THEN 1 ELSE 0 END) AS bill_after_entry
FROM dbo.Purchase_header;
SELECT N'Purchase_details.amount' AS field_name,
       SUM(CASE WHEN amount IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN amount > 0 THEN 1 ELSE 0 END) AS positive_count,
       SUM(CASE WHEN amount = 0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN amount < 0 THEN 1 ELSE 0 END) AS negative_count,
       SUM(CASE WHEN amount <> FLOOR(amount) THEN 1 ELSE 0 END) AS fractional_count,
       MIN(amount) AS min_value, MAX(amount) AS max_value
FROM dbo.Purchase_details;
SELECT N'Purchase_details.bouns' AS field_name,
       SUM(CASE WHEN bouns IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN bouns > 0 THEN 1 ELSE 0 END) AS positive_count,
       SUM(CASE WHEN bouns = 0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN bouns < 0 THEN 1 ELSE 0 END) AS negative_count,
       SUM(CASE WHEN bouns <> FLOOR(bouns) THEN 1 ELSE 0 END) AS fractional_count,
       MIN(bouns) AS min_value, MAX(bouns) AS max_value
FROM dbo.Purchase_details;
SELECT N'Back_purchase_details.amount' AS field_name,
       SUM(CASE WHEN amount IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN amount > 0 THEN 1 ELSE 0 END) AS positive_count,
       SUM(CASE WHEN amount = 0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN amount < 0 THEN 1 ELSE 0 END) AS negative_count,
       SUM(CASE WHEN amount <> FLOOR(amount) THEN 1 ELSE 0 END) AS fractional_count,
       MIN(amount) AS min_value, MAX(amount) AS max_value
FROM dbo.Back_purchase_details;
SELECT N'Purchase_details_unit_columns' AS metric,
       CAST(0 AS bigint) AS explicit_purchase_unit_column_count,
       N'No explicit unit column in verified Purchase_details schema' AS value_text;

/* 06. Prices, discounts, tax-like fields, and bonus diagnostics */
WITH price_fields AS (
    SELECT N'Purchase_header.total_bill' AS field_name, CAST(total_bill AS decimal(38,4)) AS value FROM dbo.Purchase_header
    UNION ALL SELECT N'Purchase_header.bill_disc_money', CAST(bill_disc_money AS decimal(38,4)) FROM dbo.Purchase_header
    UNION ALL SELECT N'Purchase_header.bill_other_expenses', CAST(bill_other_expenses AS decimal(38,4)) FROM dbo.Purchase_header
    UNION ALL SELECT N'Purchase_header.bill_tax', CAST(bill_tax AS decimal(38,4)) FROM dbo.Purchase_header
    UNION ALL SELECT N'Purchase_details.sell_price', CAST(sell_price AS decimal(38,4)) FROM dbo.Purchase_details
    UNION ALL SELECT N'Purchase_details.buy_price', CAST(buy_price AS decimal(38,4)) FROM dbo.Purchase_details
    UNION ALL SELECT N'Purchase_details.gain_price', CAST(gain_price AS decimal(38,4)) FROM dbo.Purchase_details
    UNION ALL SELECT N'Purchase_details.tax_price', CAST(tax_price AS decimal(38,4)) FROM dbo.Purchase_details
    UNION ALL SELECT N'Purchase_details.back_price', CAST(back_price AS decimal(38,4)) FROM dbo.Purchase_details
    UNION ALL SELECT N'Purchase_details.back_tax_price', CAST(back_tax_price AS decimal(38,4)) FROM dbo.Purchase_details
    UNION ALL SELECT N'Purchase_details.co_tax_price', CAST(co_tax_price AS decimal(38,4)) FROM dbo.Purchase_details
    UNION ALL SELECT N'Back_purchase_header.total', CAST(total AS decimal(38,4)) FROM dbo.Back_purchase_header
    UNION ALL SELECT N'Back_purchase_details.buy_price', CAST(buy_price AS decimal(38,4)) FROM dbo.Back_purchase_details
    UNION ALL SELECT N'Back_purchase_details.tax_price', CAST(tax_price AS decimal(38,4)) FROM dbo.Back_purchase_details
)
SELECT field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN value IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN value = 0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN value < 0 THEN 1 ELSE 0 END) AS negative_count,
       MIN(value) AS min_value, MAX(value) AS max_value
FROM price_fields
GROUP BY field_name
ORDER BY field_name;

SELECT N'Purchase_header.bill_disc_per' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN bill_disc_per IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN bill_disc_per = 0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN bill_disc_per < 0 THEN 1 ELSE 0 END) AS negative_count,
       MIN(bill_disc_per) AS min_value, MAX(bill_disc_per) AS max_value
FROM dbo.Purchase_header;
SELECT N'Product_Vendor.discounts' AS field_group,
       SUM(CASE WHEN product_disc1 IS NULL THEN 1 ELSE 0 END) AS disc1_null,
       SUM(CASE WHEN product_disc2 IS NULL THEN 1 ELSE 0 END) AS disc2_null,
       SUM(CASE WHEN product_disc3 IS NULL THEN 1 ELSE 0 END) AS disc3_null,
       SUM(CASE WHEN product_disc1 <> 0 OR product_disc2 <> 0 OR product_disc3 <> 0 THEN 1 ELSE 0 END) AS any_non_zero_row
FROM dbo.Product_Vendor;

/* 07. Expiry precision and opaque status/return-code distributions */
SELECT N'Purchase_details.exp_date' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN exp_date IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN exp_date < CONVERT(datetime, '19000101', 112) THEN 1 ELSE 0 END) AS before_1900_count,
       SUM(CASE WHEN exp_date = CONVERT(datetime, '19000101', 112) THEN 1 ELSE 0 END) AS exactly_1900_count,
       SUM(CASE WHEN exp_date IS NOT NULL AND CONVERT(time, exp_date) <> CONVERT(time, '00:00:00') THEN 1 ELSE 0 END) AS non_midnight_count,
       MIN(exp_date) AS min_value, MAX(exp_date) AS max_value
FROM dbo.Purchase_details;
SELECT N'Back_purchase_details.exp_date' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN exp_date IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN exp_date < CONVERT(datetime, '19000101', 112) THEN 1 ELSE 0 END) AS before_1900_count,
       SUM(CASE WHEN exp_date = CONVERT(datetime, '19000101', 112) THEN 1 ELSE 0 END) AS exactly_1900_count,
       SUM(CASE WHEN exp_date IS NOT NULL AND CONVERT(time, exp_date) <> CONVERT(time, '00:00:00') THEN 1 ELSE 0 END) AS non_midnight_count,
       MIN(exp_date) AS min_value, MAX(exp_date) AS max_value
FROM dbo.Back_purchase_details;

SELECT N'Purchase_header.class' AS field_name, COALESCE(class, N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Purchase_header GROUP BY class;
SELECT N'Purchase_header.back' AS field_name, COALESCE(back, N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Purchase_header GROUP BY back;
SELECT N'Purchase_header.sell_back' AS field_name, COALESCE(sell_back, N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Purchase_header GROUP BY sell_back;
SELECT N'Purchase_details.back' AS field_name, COALESCE(back, N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Purchase_details GROUP BY back;
SELECT N'Back_purchase_header.class' AS field_name, COALESCE(class, N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Back_purchase_header GROUP BY class;
SELECT N'Order_header.order_class' AS field_name, COALESCE(order_class, N'<NULL>') AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Order_header GROUP BY order_class;

/* 08. Arithmetic diagnostics; these do not define approved business formulas */
WITH line_totals AS (
    SELECT purchase_id,
           SUM(CAST(ISNULL(amount, 0) AS decimal(38,6)) * CAST(ISNULL(buy_price, 0) AS decimal(38,6))) AS line_buy_total
    FROM dbo.Purchase_details
    GROUP BY purchase_id
), comparison AS (
    SELECT h.purchase_id,
           CAST(ISNULL(h.total_bill, 0) AS decimal(38,6)) AS header_total,
           CAST(ISNULL(l.line_buy_total, 0) AS decimal(38,6)) AS line_buy_total,
           ABS(CAST(ISNULL(h.total_bill, 0) AS decimal(38,6)) - CAST(ISNULL(l.line_buy_total, 0) AS decimal(38,6))) AS absolute_difference
    FROM dbo.Purchase_header AS h
    LEFT JOIN line_totals AS l ON l.purchase_id = h.purchase_id
)
SELECT N'header_total_vs_amount_times_buy_price' AS diagnostic,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN absolute_difference <= 0.01 THEN 1 ELSE 0 END) AS within_0_01,
       SUM(CASE WHEN absolute_difference > 0.01 THEN 1 ELSE 0 END) AS over_0_01,
       MAX(absolute_difference) AS max_absolute_difference
FROM comparison;

WITH line_totals AS (
    SELECT purchase_id,
           SUM(CAST(ISNULL(amount, 0) AS decimal(38,6)) * CAST(ISNULL(buy_price, 0) AS decimal(38,6))) AS line_buy_total
    FROM dbo.Purchase_details
    GROUP BY purchase_id
), comparison AS (
    SELECT h.purchase_id,
           CASE WHEN ISNULL(h.bill_other_expenses, 0) = 0 THEN N'zero' ELSE N'non_zero' END AS other_expenses_bucket,
           COALESCE(h.class, N'<NULL>') AS class_bucket,
           COALESCE(h.back, N'<NULL>') AS back_bucket,
           COALESCE(h.sell_back, N'<NULL>') AS sell_back_bucket,
           ABS(CAST(ISNULL(h.total_bill, 0) AS decimal(38,6)) - CAST(ISNULL(l.line_buy_total, 0) AS decimal(38,6))) AS absolute_difference
    FROM dbo.Purchase_header AS h
    LEFT JOIN line_totals AS l ON l.purchase_id = h.purchase_id
)
SELECT N'purchase_total_discrepancy_by_raw_buckets' AS diagnostic,
       other_expenses_bucket, class_bucket, back_bucket, sell_back_bucket,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN absolute_difference <= 0.01 THEN 1 ELSE 0 END) AS within_0_01,
       SUM(CASE WHEN absolute_difference > 0.01 THEN 1 ELSE 0 END) AS over_0_01,
       MAX(absolute_difference) AS max_absolute_difference
FROM comparison
GROUP BY other_expenses_bucket, class_bucket, back_bucket, sell_back_bucket
ORDER BY other_expenses_bucket, class_bucket, back_bucket, sell_back_bucket;

WITH line_totals AS (
    SELECT back_purchase_id,
           SUM(CAST(ISNULL(amount, 0) AS decimal(38,6)) * CAST(ISNULL(buy_price, 0) AS decimal(38,6))) AS line_buy_total
    FROM dbo.Back_purchase_details
    GROUP BY back_purchase_id
), comparison AS (
    SELECT h.back_purchase_id,
           CAST(ISNULL(h.total, 0) AS decimal(38,6)) AS header_total,
           CAST(ISNULL(l.line_buy_total, 0) AS decimal(38,6)) AS line_buy_total,
           ABS(CAST(ISNULL(h.total, 0) AS decimal(38,6)) - CAST(ISNULL(l.line_buy_total, 0) AS decimal(38,6))) AS absolute_difference
    FROM dbo.Back_purchase_header AS h
    LEFT JOIN line_totals AS l ON l.back_purchase_id = h.back_purchase_id
)
SELECT N'return_header_total_vs_amount_times_buy_price' AS diagnostic,
       COUNT_BIG(*) AS header_count,
       SUM(CASE WHEN absolute_difference <= 0.01 THEN 1 ELSE 0 END) AS within_0_01,
       SUM(CASE WHEN absolute_difference > 0.01 THEN 1 ELSE 0 END) AS over_0_01,
       MAX(absolute_difference) AS max_absolute_difference
FROM comparison;

/* 09. Actors, audit coverage, and financial candidate references */
SELECT N'Purchase_header.actor_fields' AS field_group,
       SUM(CASE WHEN insert_uid IS NULL OR LTRIM(RTRIM(insert_uid)) = N'' THEN 1 ELSE 0 END) AS insert_uid_missing,
       SUM(CASE WHEN cashier_id IS NULL OR LTRIM(RTRIM(cashier_id)) = N'' THEN 1 ELSE 0 END) AS cashier_id_missing,
       SUM(CASE WHEN update_uid IS NULL OR LTRIM(RTRIM(update_uid)) = N'' THEN 1 ELSE 0 END) AS update_uid_missing,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_missing,
       SUM(CASE WHEN update_date IS NULL THEN 1 ELSE 0 END) AS update_date_missing
FROM dbo.Purchase_header;
SELECT N'Purchase_details.actor_fields' AS field_group,
       SUM(CASE WHEN insert_uid IS NULL THEN 1 ELSE 0 END) AS insert_uid_missing,
       SUM(CASE WHEN update_uid IS NULL THEN 1 ELSE 0 END) AS update_uid_missing,
       SUM(CASE WHEN insert_date IS NULL THEN 1 ELSE 0 END) AS insert_date_missing,
       SUM(CASE WHEN update_date IS NULL THEN 1 ELSE 0 END) AS update_date_missing
FROM dbo.Purchase_details;
SELECT N'Gedo_Financial.type_buckets' AS field_group, gf_gedo_type AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Gedo_Financial GROUP BY gf_gedo_type;
SELECT N'Gedo_Financial.from_type_buckets' AS field_group, gf_from_type AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Gedo_Financial GROUP BY gf_from_type;
SELECT N'Gedo_Financial.to_type_buckets' AS field_group, gf_to_type AS raw_bucket, COUNT_BIG(*) AS row_count
FROM dbo.Gedo_Financial GROUP BY gf_to_type;

/* 10. Product/vendor commercial snapshot diagnostics */
SELECT N'Product_Vendor.buy_price' AS field_name,
       COUNT_BIG(*) AS row_count,
       SUM(CASE WHEN buy_price IS NULL THEN 1 ELSE 0 END) AS null_count,
       SUM(CASE WHEN buy_price = 0 THEN 1 ELSE 0 END) AS zero_count,
       SUM(CASE WHEN buy_price < 0 THEN 1 ELSE 0 END) AS negative_count,
       MIN(buy_price) AS min_value, MAX(buy_price) AS max_value
FROM dbo.Product_Vendor;
SELECT N'Product_Amount.vendor_id_to_Vendor' AS relationship,
       COUNT_BIG(*) AS non_null_child_rows,
       SUM(CASE WHEN v.vendor_id IS NOT NULL THEN 1 ELSE 0 END) AS matched_rows,
       SUM(CASE WHEN v.vendor_id IS NULL THEN 1 ELSE 0 END) AS unmatched_rows
FROM dbo.Product_Amount AS pa
LEFT JOIN dbo.Vendor AS v ON v.vendor_id = pa.vendor_id
WHERE pa.vendor_id IS NOT NULL;
