/*
  PharmaCore bounded, aggregate-only Sales/POS validation.

  Execution contract:
  - Run only against the approved isolated LocalDB restore below.
  - Refuse a different database, non-LocalDB server, or writable database.
  - Select aggregate counts/distributions only; never select source records.
  - This is intentionally smaller than profile-legacy-sales-pos.sql so it can
    be rerun on a constrained LocalDB instance without a large hash join.
  - No UPDATE, DELETE, TRUNCATE, DDL, restore, or transaction write is used.
*/
SET NOCOUNT ON;

IF DB_NAME() <> N'PharmaCoreLegacyAnalysis_20261117'
    THROW 51401, 'Refusing a non-approved Sales/POS analysis database.', 1;

IF COALESCE(CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), N'') NOT LIKE N'%LOCALDB%'
    THROW 51402, 'Refusing a non-LocalDB Sales/POS analysis server.', 1;

IF COALESCE(CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Status')), N'') <> N'ONLINE'
    THROW 51403, 'Refusing a database that is not ONLINE.', 1;

IF COALESCE(CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')), N'') <> N'READ_ONLY'
    THROW 51404, 'Refusing a writable Sales/POS analysis database.', 1;

SELECT N'profile_database' AS metric,
       DB_NAME() AS database_name,
       CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')) AS server_name,
       CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Status')) AS database_status,
       CONVERT(nvarchar(60), DATABASEPROPERTYEX(DB_NAME(), 'Updateability')) AS updateability;

SELECT N'exact_counts' AS metric,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header) AS sales_headers,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_details) AS sales_details,
       (SELECT COUNT_BIG(*) FROM dbo.Back_sales_header) AS return_headers,
       (SELECT COUNT_BIG(*) FROM dbo.Back_Sales_details) AS return_details;

/* LOOP JOIN keeps the bounded existence checks predictable on the legacy indexes. */
SELECT N'detail_header_product_snapshot_coverage' AS metric,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_details AS d
        WHERE EXISTS (SELECT 1 FROM dbo.Sales_header AS h WHERE h.sales_id=d.sales_id)) AS detail_header_matches,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_details AS d
        WHERE EXISTS (SELECT 1 FROM dbo.Products AS p WHERE p.product_id=d.product_id)) AS detail_product_matches,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_details AS d
        WHERE EXISTS (SELECT 1 FROM dbo.Sales_header AS h WHERE h.sales_id=d.sales_id)
          AND EXISTS (SELECT 1 FROM dbo.Product_Amount AS pa
                      WHERE pa.store_id=(SELECT TOP (1) h.store_id FROM dbo.Sales_header AS h WHERE h.sales_id=d.sales_id)
                        AND pa.product_id=d.product_id
                        AND pa.counter_id=d.counter_id)) AS detail_snapshot_matches
OPTION (LOOP JOIN, MAXDOP 1);

SELECT N'header_actor_store_coverage' AS metric,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header AS h
        WHERE EXISTS (SELECT 1 FROM dbo.Stores AS s WHERE s.store_id=h.store_id)) AS store_matches,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header AS h
        WHERE EXISTS (SELECT 1 FROM dbo.Employee AS e WHERE e.emp_id=h.cashier_id)) AS cashier_matches,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header AS h
        WHERE EXISTS (SELECT 1 FROM dbo.Employee AS e WHERE e.emp_id=h.insert_uid)) AS insert_actor_matches,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header WHERE customer_id=0) AS walk_in_headers,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header AS h
        WHERE EXISTS (SELECT 1 FROM dbo.Customer AS c WHERE c.customer_id=h.customer_id)) AS registered_customer_headers,
       (SELECT COUNT_BIG(*) FROM dbo.Back_sales_header WHERE customer_id=0) AS return_walk_in_headers
OPTION (LOOP JOIN, MAXDOP 1);

SELECT N'quantity_unit_expiry' AS metric,
       SUM(CASE WHEN amount<>FLOOR(amount) THEN 1 ELSE 0 END) AS fractional_sale_amounts,
       MIN(amount) AS min_sale_amount,
       MAX(amount) AS max_sale_amount,
       COUNT(DISTINCT counter_id) AS counter_values,
       SUM(CASE WHEN exp_date IS NULL THEN 1 ELSE 0 END) AS null_sale_expiry
FROM dbo.Sales_details
OPTION (MAXDOP 1);

SELECT N'return_quantity_expiry' AS metric,
       SUM(CASE WHEN back_amount<>FLOOR(back_amount) THEN 1 ELSE 0 END) AS fractional_return_amounts,
       MIN(back_amount) AS min_return_amount,
       MAX(back_amount) AS max_return_amount,
       SUM(CASE WHEN exp_date IS NULL THEN 1 ELSE 0 END) AS null_return_expiry
FROM dbo.Back_Sales_details
OPTION (MAXDOP 1);

SELECT N'return_parent_and_original_line' AS metric,
       (SELECT COUNT_BIG(*) FROM dbo.Back_Sales_details AS d
        WHERE EXISTS (SELECT 1 FROM dbo.Back_sales_header AS h WHERE h.back_sales_id=d.back_sales_id)) AS return_header_matches,
       (SELECT COUNT_BIG(*) FROM dbo.Back_Sales_details AS d
        WHERE EXISTS (SELECT 1 FROM dbo.Sales_details AS s
                      WHERE s.sales_id=d.sales_id AND s.details_id=d.details_id)) AS original_pair_matches,
       (SELECT COUNT_BIG(*) FROM dbo.Back_Sales_details AS d
        WHERE EXISTS (SELECT 1 FROM dbo.Products AS p WHERE p.product_id=d.product_id)) AS return_product_matches
OPTION (LOOP JOIN, MAXDOP 1);

SELECT N'return_pair_duplicates' AS metric,
       COUNT_BIG(*) AS duplicate_pair_groups,
       COALESCE(SUM(pair_count-1),0) AS duplicate_pair_excess
FROM (
    SELECT sales_id, details_id, COUNT_BIG(*) AS pair_count
    FROM dbo.Back_Sales_details
    GROUP BY sales_id, details_id
    HAVING COUNT_BIG(*) > 1
) AS duplicate_pairs
OPTION (MAXDOP 1);

SELECT N'raw_flags_and_money_anomalies' AS metric,
       SUM(CASE WHEN class=0 THEN 1 ELSE 0 END) AS class_zero,
       SUM(CASE WHEN class=1 THEN 1 ELSE 0 END) AS class_one,
       SUM(CASE WHEN sale_class=0 THEN 1 ELSE 0 END) AS sale_class_zero,
       SUM(CASE WHEN back=0 THEN 1 ELSE 0 END) AS back_zero,
       SUM(CASE WHEN back=1 THEN 1 ELSE 0 END) AS back_one,
       SUM(CASE WHEN network_money=0 THEN 1 ELSE 0 END) AS network_zero,
       SUM(CASE WHEN bill_cash<0 THEN 1 ELSE 0 END) AS negative_cash,
       SUM(CASE WHEN total_bill<0 THEN 1 ELSE 0 END) AS negative_total,
       SUM(CASE WHEN total_bill_net<0 THEN 1 ELSE 0 END) AS negative_net,
       MAX(CAST(money_change AS decimal(38,4))) AS max_change
FROM dbo.Sales_header
OPTION (MAXDOP 1);

SELECT N'operational_and_candidate_tables' AS metric,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_header_Temp) AS sales_header_temp_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_details_Temp) AS sales_details_temp_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Product_units) AS product_units_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Product_Changes) AS product_changes_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Cash_depots) AS cash_depots_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Cash_disk_close) AS cash_close_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Sale_classes) AS sale_classes_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_delivery_header) AS delivery_header_rows,
       (SELECT COUNT_BIG(*) FROM dbo.Sales_delivery_details) AS delivery_detail_rows
OPTION (MAXDOP 1);
