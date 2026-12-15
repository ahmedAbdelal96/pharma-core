# Sales and POS Migration and Reconciliation

## Local implementation and execution (2026-12-16)

The source snapshot has been imported into `pharmacore_dev` as read-only historical evidence. The Sales module exposes server-paged history, filters, document details, and return-to-original-sale navigation. Repeating the same snapshot inserts no duplicate documents or lines.

| Check | Actual local result |
|---|---:|
| Historical sale headers / lines | 24,656 / 39,747 |
| Historical return headers / lines | 1,183 / 1,388 |
| Total headers / lines | 25,839 / 41,135 |
| Walk-in/sentinel sale headers | 24,616; no synthetic customer created |
| Registered-customer sale headers mapped | 40/40 |
| Stores mapped | 25,839/25,839 |
| Products mapped | 41,135/41,135 |
| Source cashier and insert-actor IDs/names mapped to safe historical employee evidence | 25,839 headers each; five source employee records, with no credentials or permissions imported |
| Return lines linked by exact `(sales_id, details_id)` | 1,388/1,388 |
| Repeated original-line excess occurrences | 12; every source return row is retained |
| Sale classification references retained | 2 `Sale_classes` rows; code meanings remain opaque |
| Historical source financial evidence staged | 25,866 `Gedo_Financial` rows; no postings |
| Import exceptions | 12 duplicate original-sale-line review flags |
| Repeat import | 0 added documents, 0 added lines |
| Stock / financial integrity | Opening balances unchanged; 0 stock movements, modern sales/returns, receivables, or account movements created |

All 24,656 headers have a missing invoice number and business date in this backup; the UI labels the source insertion timestamp separately when present. Header money, status/classification, unit, quantity, conversion, price, discount, expiry, payment references, cashier IDs, and notes remain unmodified evidence. Temporary and financial evidence is not promoted into operational effects.

The isolated read-only LocalDB restore and original `.bak` are unchanged. The source reader selects only `emp_id`, `emp_code`, `emp_name_ar`, `emp_name_en`, and `job_id` from Employee; authentication, authorization, salary, and contact fields are never staged.

## Source coverage

| Source | Exact rows | Treatment |
|---|---:|---|
| `Sales_header` | 24,656 | Preserve all headers, source IDs, insertion timestamps, missing bill/date state, raw classes, customer sentinel, cashier/store/financial references, and money snapshots. |
| `Sales_details` | 39,747 | Preserve all lines and composite `(sales_id, details_id)` plus `sales_details_id`; exact header/product coverage is complete. |
| `Back_sales_header` | 1,183 | Preserve return headers, source sale IDs, customer sentinel, cashier, financial references, and raw money/status values. |
| `Back_Sales_details` | 1,388 | Preserve return lines, composite keys, original composite sale-line link, units, quantities, expiry, prices, and duplicate-pair reconciliation. |
| `Sales_delivery_header/details` | 0/0 | Preserve zero-row structure and defer operational migration. |
| `Sale_classes` | 2 | Preserve lookup source; do not decode class meaning from values. |
| `Customer` / `Customer_Class` | 25/2 | Customers owns target identity and classification; preserve source mappings. |
| `Gedo_customers` | 78 | Preserve financial/history candidates; do not infer balances. |
| `Product_Amount` | 9,692 | Inventory snapshot candidate only; do not replay sales against the approved opening baseline automatically. |
| `Gedo_Financial` | 25,866 exact; 25,877 stale metadata | CashFinancial classification only; no automatic payment import. |

## Deterministic identity rules

1. Map sale headers by source `sales_id`.
2. Map sale lines by `(sales_id, details_id)` and retain `sales_details_id`.
3. Map return headers by `back_sales_id` and lines by `(back_sales_id, details_id)`.
4. Map return original lines only by verified `(sales_id, details_id)`; do not use `details_id` alone.
5. Map Products, Stores, and Employees through source IDs and preserve all raw values.
6. Map `customer_id=0` to an explicit walk-in/sentinel classification, never to a Customer row.
7. Preserve null bill number/date as source quality state; do not reject the row merely for missing metadata.
8. Preserve `gf_id`, `network_money`, `money_change`, and status/unit fields as raw evidence until their semantics are approved.

## Exact reconciliation gates

- Exact source rows must reconcile to 24,656 headers and 39,747 details. The earlier 24,667/39,768 metadata values are recorded as stale/approximate, not target counts.
- Every exact detail must match a sale header and product; current aggregate evidence is 39,747/39,747.
- Every return detail must match a return header, sale header, product, and original sale line pair; current evidence is complete, with 12 duplicate original-pair excess rows requiring aggregation review.
- Customer classifications must reconcile 24,616 walk-in/sentinel headers plus 40 real customer-linked headers.
- Missing bill/date counts must reconcile to 24,656/24,656 in this restored source.
- Unit, quantity, expiry, price, discount, payment-like, and return fields must be preserved with source precision and raw-value classification.
- Candidate arithmetic diagnostics are reported by class/status bucket; no tolerance/formula is approved by this study.
- Stock and payment effects are not replayed from historical rows unless source lineage and the Inventory/CashFinancial opening policies explicitly approve it.

Customer-specific gate: map the 40 registered-customer sale headers to the Customer source mapping, classify 24,616 `customer_id=0` headers as explicit historical walk-in/sentinel attribution, preserve all 1,183 return sentinels, and keep `Gedo_customers`/`Gedo_Financial` rows as financial evidence until CashFinancial approves their semantics. No fake Customer row or balance is created.

## Historical posting state

Each migrated sale is classified as operationally posted only when its original stock/payment lineage is proven. Otherwise it remains archived/historical/unclassified and stays available for reporting/reconciliation without creating new stock deductions or payment effects.

## Cutover and late transactions

Use a backup fingerprint, exact source row-count snapshot, and cutover timestamp. Re-running the same import is idempotent and cannot duplicate sale/return/stock/payment effects. Late legacy transactions are handled by an explicit delta/review run; they cannot silently overwrite the approved opening baseline. Production import is not authorized by this study.
