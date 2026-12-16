# Sales, Purchases, and Inventory Reporting Contracts

Reports uses operational facts created by their owning domains and queries read-only PostgreSQL projections. The 2026 source evidence described below applies only to legacy rows; it does not block independent modern metrics.

## Sales

Posted sales are `SaleDocument.Status=Posted`, filtered by `PostedAtUtc` in UTC. The report sums `SaleDocument.Total` and counts associated `SaleLine` rows. Returns are a separate family, filtered by their posting timestamp; the report does not net their values into sales. A product popularity measure counts lines and does not sum quantities across units.

Legacy sales are separate read-only evidence. The exact source had missing `bill_date` and `bill_number`; only `insert_date` is known source chronology. The 24,616 customer sentinel rows remain walk-in evidence. No legacy source revenue, payment, discount, or net-sales amount is calculated.

## Purchases

Operational activity counts posted `GoodsReceipt` records by `PostedAtUtc`; a partially received purchase document may have more than one receipt. This count is not an invoice total or supplier settlement. Purchase and return details remain in the Purchases module. Historical source purchase arithmetic has 69/811 invoice mismatches beyond 0.01, so source formulas are not substituted for modern approved commercial totals.

## Inventory

Reports displays `StockBalance` positions in their stored unit, store, and expiry. Available and established-zero states are separate. Expiry metrics count positions only. `Product_Amount` remains a legacy snapshot candidate, not an as-of history; change tables are incomplete as a full ledger. No mixed-unit sum, low-stock threshold, or stock valuation is inferred.

## Returns

Sales and Purchases own their return documents. Reports shows counts separately. Legacy duplicate composite return references and missing business dates remain historical evidence and do not affect modern posted transactions.
