# PharmaCore Central Business Metric Dictionary

**Contract version:** `R0.1`
**Authority:** [R0 Reporting Architecture](R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md)
**Scope:** Modern operational facts unless a metric explicitly says `HISTORICAL_EVIDENCE`
**Currency:** EGP for current operations
**Business timezone:** `IPharmacyCalendar` (`Africa/Cairo` in the verified installation)

This is the authoritative formula and eligibility contract shared by dashboards, reports, Entity 360 panels, exports and print. Metric IDs are durable API identifiers. Formula/eligibility changes increment the metric `definitionVersion`; a UI label change alone does not.

## 1. Global calculation rules

1. **Date ranges:** API `from` and `to` are inclusive pharmacy business dates. Convert start-of-`from` and start-of-day after `to` through `IPharmacyCalendar`; SQL uses `[startUtc, endExclusiveUtc)`. Timestamps retain UTC in transport and display in the configured pharmacy timezone. Do not use workstation-local dates.
2. **Posted eligibility:** Only source domain states documented as posted/approved are included. Draft, failed, rejected, conflict, cancelled, intent, and unresolved facts are excluded and can be shown separately as exceptions.
3. **Precision:** PostgreSQL performs exact `numeric` arithmetic. Current money contracts use precision 4 and reject excess precision instead of rounding. Report display defaults to two decimal places and must retain access to the authoritative value where needed. Percentages default to two places; analytical ratios may choose a declared display precision without changing source values. API money is invariant decimal text. Quantity is exact rational or decimal text plus one explicit unit. No browser `Number`, `parseFloat`, `toFixed`, or client total.
4. **Sign:** For account movements, stored signed amount is authoritative. Positive increases the account asset; negative decreases it. Receivable positive means due from customer. Payable positive means due to supplier; negative means supplier credit due to the pharmacy.
5. **Returns:** Sale and purchase returns remain their own event populations. Do not subtract a refund from sales twice. Return commercial value, stock disposition, and actual refund/credit are distinct measurements.
6. **Opening balances:** Only approved CashFinancial opening balances are operational. Pending, rejected, or unresolved source evidence is not a zero balance. An approved zero opening is known zero and creates no movement.
7. **Population:** Every report result identifies operational, historical-evidence, or reconciled-continuity population. Never union historical and modern facts unless a verified source-to-target identity and duplicate policy are explicit.
8. **Grain:** Aggregate one-to-many relationships before joining. Invoice totals aggregate at invoice grain; receipt lines at receipt-line grain; stock at stock-identity grain; no line × stock × allocation fan-out.
9. **Unknowns:** Null/unmapped/unverified values are unavailable, not zero. A partial aggregate reports included and excluded counts and why. “No matching rows” is known zero only after successful scoped query.
10. **Store scope:** The local system is one pharmacy with internal stock locations. Every report follows the source permission/scope. If requested scope cannot be proven or filtered, deny rather than broaden.

Metric record requirements (applied to every row below): stable ID and version, exact formula, source owner and grain, date basis, unit/currency and sign, included/excluded states, returns/reversals/opening behavior, aggregate rule, null/zero semantics, permission, and owner-domain reconciliation. The `contract` column is shorthand for these explicit shared rules and the specific row notes.

## 1.1 Reporting defaults (R1 origin, current through R17)

- Expiry review presets are 30, 60, 90, and 180 days. Slow-moving review may use 30, 60, 90, 180, and 365 days only when the chosen population has a trustworthy sale-date history; legacy insertion chronology does not qualify.
- All 47 registered reports (catalog: `04_REPORT_CATALOG.md`) expose operational views; historical rows use source insertion chronology when document dates are absent and never contribute to operational metrics.
- Every report supports server paging/search/sort (default newest, stable tie-breaker), page-size choice, full-filter totals separate from page totals, URL filters, saved views (filters+columns), and full filtered+sorted print/PDF/Excel/CSV with period, filters, basis, generated time (Africa/Cairo) and record count, up to the explicit 10,000-record cap; larger exports are rejected, never truncated.
- Grouped detail, persisted default columns, full-result print and the R8–R17 metric slices are implemented and reconciled by the R17 cross-report test suite.
- Customer and supplier payment terms, reorder/safety-stock defaults, and inventory planning values require explicit configurable business policy. Do not create a default numeric threshold or infer a due date from an invoice date.

## 2. Current operational and catalog metrics

| Metric ID / v1 | Meaning and exact formula | Owner / grain / date | State, precision, permission and reconciliation |
|---|---|---|---|
| `sales.posted.invoice_count` | `COUNT(sale_documents)` where status `Posted`. | Sales; invoice; `PostedAtUtc` business date. | Implemented. Count, not unique customer. `reports.operational.view` + Sales read; equals Posted invoice query after same scope. |
| `sales.posted.commercial_value` | `SUM(SaleDocument.Total)` across eligible posted invoices after persisted line and allocated invoice discounts, at the approved or explicitly overridden applied price. | Sales; invoice; `PostedAtUtc`. | Implemented. EGP commercial bill value, not cash received, recognized revenue, or net after returns. Sum equals invoice detail totals; discount and override snapshots remain separately inspectable. |
| `sales.posted.line_count` | Count `SaleLine` whose parent invoice is eligible/posted. | Sales; line; parent `PostedAtUtc`. | Implemented. A line count is not sold quantity or distinct products. Compare exact selected invoice line joins. |
| `sales.posted.average_invoice_value` | `sales.posted.commercial_value / sales.posted.invoice_count` when count > 0. | Sales; filtered invoice population; `PostedAtUtc`. | R2. Exact decimal ratio returned as exact text under approved report precision; known zero invoices returns not-applicable, not zero average. |
| `sales.posted.period_trend` | Count and sum posted invoices per local business day, then bucket by day/week/month; week begins Monday. | Sales; business date bucket; `PostedAtUtc`. | Current dashboard implemented. SQL totals by local date reconcile to the source period total. No zero-filled date is interpreted as missing source unless the range has no invoices. |
| `sales.posted.product_line_activity` | Count eligible sale lines grouped by product ID and sale-name snapshot; order by count, then stable name/ID. | Sales; product snapshot. | Current dashboard implemented. Not a quantity, value, profitability, or current catalog ranking. |
| `sales.walk_in.invoice_count` | Count eligible invoices with `CustomerId IS NULL`. | Sales; invoice; `PostedAtUtc`. | R2. Distinct anonymous segment; must not attach sentinel ID `0` or create a fake customer. Reconcile registered + anonymous = scoped invoice count. |
| `sales.registered_customer.invoice_count` | Count eligible invoices with a verified non-null Customer FK. | Sales; invoice; `PostedAtUtc`. | R2. A missing/unresolved historical customer is not a modern customer sale. |
| `sales.payment_allocation.amount` | Sum posted sale allocations by method/account using saved allocation amount. Credit allocations are not cash movement. | Sales allocation; parent `PostedAtUtc`. | R2. EGP; methods are mutually grouped but can split invoice; total allocations equal each posted sale total. Financial movement joins dedupe by allocation/document key. |
| `sales.return.posted_count` | Count `SaleReturn` status `Posted`. Current contract timestamps at `CreatedAtUtc`. | Sales; return document; CreatedAt (posting transaction time). | Implemented as count. Display its exact date basis; equals posted return list. Do not net count against sale invoices. |
| `sales.return.commercial_value` | For each posted return line, `original SaleLine.UnitPrice × exact returned quantity in that same original unit`, summed only when exactly representable under the accepted money policy. | Sales; linked return line; return `CreatedAtUtc` for activity or original sale `PostedAtUtc` for cohort. | R2. Derived from immutable original applied price and verified exact line linkage. Not equal to refund. Unrepresentable value is unavailable with row count, never rounded. |
| `sales.return.refund_amount` | Sum associated posted `SaleRefund` movement amounts in absolute value, separately by return. | CashFinancial; movement/return; `CreatedAtUtc`. | R5. Refund amounts are negative account movements; display positive magnitude as a refund measure and retain movement sign in account statement. No-refund return contributes 0 known refund, not unknown. |
| `sales.net_commercial.cohort_value` | Posted commercial sales for invoices posted in cohort date range minus commercial value of linked posted returns whose original sale is in that cohort and whose return is posted by `asOf`. | Sales; original sale cohort. | R2. EGP commercial value, not financial revenue. Requires verified link, price, and precision. Do not compare return-activity window to sales cohort without labeling denominator mismatch. |
| `sales.return.cohort_rate` | Eligible linked return commercial value by original-sale cohort and `asOf` / original cohort commercial sales value; undefined when denominator = 0. | Sales; original sale cohort. | R2. Percent text/decimal under the report contract; return maturity window shown. Reconcile to original sale line and posted return line. |
| `catalog.product.active_count` | Count products with lifecycle `Active`. | ProductsCatalog; product; current. | Catalog report. Unavailable for users without catalog permission; reconcile to product list. Not equal to POS-eligible count if price, packaging, stock, or identifier constraints block sale. |
| `catalog.product.current_price` | Approved active `ProductSalePrice` row for product+unit whose effective interval includes the selected instant (`from <= t < to` or no end); uniqueness/ambiguity validated by ProductsCatalog. | ProductsCatalog; product × unit × price version; effective UTC time. | Current catalog contract. EGP/unit; no aggregation across units; absent price is unavailable. Reconcile to ProductsCatalog approved-price reader, not legacy candidate price. |
| `catalog.packaging.coverage` | Count active products with an approved valid packaging snapshot / active product count. | ProductsCatalog; product. | R4. Count/ratio; unresolved product and excluded reason are visible. Do not assume an English label or same-named unit establishes conversion. |
| `catalog.identifier.state_count` | Count ProductIdentifier by approved/ambiguous/rejected/unreviewed state and kind. | ProductsCatalog; identifier. | R4. Collision is a review state, not proof of barcode conflict. Reconcile to identifier review service. Search must not auto-select ambiguous POS result. |
| `catalog.reference.coverage` | Count products with mapped verified manufacturer/category FK / eligible products. | ProductsCatalog; product. | R4, unavailable until canonical references/linkage exist. Legacy candidate IDs/names cannot be grouped as verified manufacturer/category. |

## 3. Customer and supplier metrics

| Metric ID / v1 | Meaning and exact formula | Owner / grain / date | State, precision, permission and reconciliation |
|---|---|---|---|
| `customer.sales.value` | Sum `SaleDocument.Total` for eligible posted invoices with verified `CustomerId`. | Sales + Customers; customer × invoice; `PostedAtUtc`. | R2. EGP commercial value; no anonymous rows assigned; equals invoice list subtotal for same customer/filter. |
| `customer.purchase_frequency` | Count distinct posted sale documents per customer over selected period; optionally average days between verified invoice dates. | Sales + Customers; customer. | R2. Null for fewer than two timestamps; avoid extrapolation/retention score. |
| `customer.recency_days` | Business-date difference from report `asOf` to the latest eligible posted invoice date for that customer. | Sales + Customers; customer. | R2. Not a forecast; no modern purchase yields unavailable/never, not zero days. |
| `customer.receivable.outstanding` | Sum current `CustomerReceivable.OutstandingAmount` for customer and authorized scope. | CashFinancial; open receivable. | R5. Positive EGP due from customer; includes approved opening and posted invoice effects, less posted collections/adjustments. Legacy evidence excluded. Reconcile to detailed statement. |
| `customer.receivable.days_since_posting` | As-of business date minus original receivable posting date for each remaining outstanding amount; opening row uses approved `EffectiveDate`. | CashFinancial; receivable; `CreatedAtUtc` or opening `EffectiveDate`. | R5. Age only; do not label overdue or age from a mutated update timestamp. |
| `customer.credit_limit_utilization` | Current outstanding / verified credit limit × 100 only when `CreditEligible=true` and limit > 0. | Customers + CashFinancial; customer. | R5. Limit and balance permissions required. Ineligible/no-limit is not applicable; never grant credit from reporting. |
| `supplier.purchase.invoice_value` | Sum each eligible posted `PurchaseDocument.GrandTotal` exactly once. | SuppliersPurchases; invoice; purchase invoice business date. | R3. EGP invoice value; do not add once per receipt. Pending/partial invoice status shown separately. |
| `supplier.received_quantity` | Sum accepted posted `GoodsReceiptLine` quantities grouped by exact unit and approved packaging conversion only. | SuppliersPurchases + Inventory; receipt line. | R3. Exact quantity. Never combine unlike units; exact packaging version required for normalized value. |
| `supplier.payable.outstanding` | Sum supplier payable outstanding, positive due to supplier and negative credit due to pharmacy. | CashFinancial; payable. | R5. Return credits reduce net payable; show positive payable and credit separately as well as net. Excludes legacy finance evidence. |
| `supplier.payable.gross_due` | Sum `max(outstanding, 0)` for supplier payables, before supplier credit offsets. | CashFinancial; payable. | R5. EGP due; negative balances excluded from gross due but reported by separate credit metric. |
| `supplier.credit.available` | Sum magnitude of negative supplier payable outstanding. | CashFinancial; supplier payable. | R5. Positive EGP credit due to pharmacy; does not imply refund received. |
| `supplier.payable.days_since_invoice` | Business date `asOf` minus payable `BusinessDate`, weighted by remaining positive due where useful. Opening row uses effective date. | CashFinancial; payable. | R5. Not overdue without contractual due date/terms. No guessed payment term. |
| `supplier.payment.amount` | Sum supplier payment allocations against payable rows; movement ledger amount retained signed negative. | CashFinancial; allocation. | R5. EGP positive payment magnitude for the report, negative in account movement. Reconcile allocations exactly to movement and outstanding reduction. |
| `supplier.refund.amount` | Sum posted positive `SupplierRefund` account movements allocated against supplier credit rows. | CashFinancial; movement/allocation. | R5. EGP cash-in magnitude; does not equal purchase return value. Reconcile to account movement and payable allocations. |
| `party.statement.closing` | Opening verified balance + chronologically ordered source subledger debits/credits/adjustments/reversals through end date. | CashFinancial; customer/supplier subledger entry. | R5. Exact EGP. Customer and supplier sign rules are distinct. Closing equals authorized current ledger balance at matching `asOf`; opening evidence only if approved. |
| `party.statement.overdue_amount` | Sum open amounts with an explicit, verified contractual due date before `asOf`. | CashFinancial + party terms. | BLOCKED until due dates or payment-term contract exists. Invoice date age is not due date age. |

## 4. Purchase, inventory, and product metrics

| Metric ID / v1 | Meaning and exact formula | Owner / grain / date | State, precision, permission and reconciliation |
|---|---|---|---|
| `purchase.receipt.count` | Count `GoodsReceipt` status `Posted`. | SuppliersPurchases; receipt; `PostedAtUtc`. | Current dashboard implemented. A partial purchase may have several receipts; count receipts, not invoices or spend. |
| `purchase.invoice.value` | Sum `PurchaseDocument.GrandTotal` once per eligible invoice/status. | SuppliersPurchases; invoice; `InvoiceDate` or `CreatedAtUtc` clearly selected. | R3. EGP. Do not use receipt posting date to repeat total. Unposted invoice excluded. |
| `purchase.received.value` | Sum the allocated acquisition value of posted receipt lines from their immutable per-receipt cost snapshot. | Purchases + Inventory; receipt line; `PostedAtUtc`. | New receipts with verified line unit cost/bonus and document discount/charges record the allocated cost. Historical/missing-cost receipts remain unknown. Never multiply invoice line total by partial receipt count or substitute current price. |
| `purchase.remaining_to_receive.quantity` | Ordered quantity minus cumulative accepted posted receipt quantity, by original unit; report returns separately. | SuppliersPurchases; purchase line. | R3. Exact rational; does not subtract returned quantity from “received” history. A separate net-retained quantity may be shown. Reconcile to all receipt lines. |
| `purchase.bonus.quantity` | Sum bonus quantity actually received per receipt line after R3 adds that persisted field. | SuppliersPurchases; receipt line. | BLOCKED until per-receipt capture; purchase-line intended bonus is not proof it was received. |
| `purchase.effective_unit_cost` | Verified net acquisition amount divided by normalized paid + bonus quantity, including only explicitly allocated document discount and additional charges. | Purchases + ProductsCatalog + Inventory; receipt layer. | Implemented for new supported receipt postings with explicit bonus and verified packaging; document discount/charges allocate proportionally by line value with four-place rounding and a final exact residual. No tax support; unknown inputs remain unknown. Unit and packaging version remain mandatory. |
| `purchase.return.commercial_credit` | Sum posted SupplierPayable adjustments tied to posted purchase-return documents. | Purchases + CashFinancial; return. | R3/R5. Positive supplier-credit magnitude; distinguish inventory cost relieved and refund. Reconcile adjustment to return and source invoice. |
| `inventory.available.position_count` | Count stock identities whose Inventory-owned current state is sellable Available and quantity established. | Inventory; product × store × identity. | Current dashboard implemented for status Available/non-null quantity. Count positions, not products/units. Reconcile to Inventory query. |
| `inventory.established_zero.position_count` | Count stock positions with `EstablishedZero`. | Inventory; stock identity. | Current dashboard implemented. Known zero is distinct from `NotEstablished`. |
| `inventory.current.quantity` | Current position balance for one product/store/stock identity/unit. | Inventory; stock identity; current as-of. | R4/current Inventory. Exact; no sum across batch, expiry, unit, or store unless separately grouped and converted by approved packaging contract. |
| `inventory.expired.position_count` | Count eligible existing positions with verified expiry `< businessDate` and non-zero available quantity under Inventory’s policy. | Inventory; stock identity; as-of business date. | Current dashboard uses status Available and expiry before pharmacy business date. Position count, not product count or units. Reconcile to Inventory expiry page. |
| `inventory.near_expiry.position_count` | Count positions with verified expiry from business date through `businessDate + horizon` inclusive; default horizon 90 days. | Inventory; stock identity; as-of business date. | Current dashboard uses 90 days. User-configurable horizon in report (dedicated `inventory.expiry` report, default 180 days/six months, presets 30/60/90/180/365 or explicit inclusive from/to period). Null/unknown expiry separated; no assumed expiry. |
| `inventory.expiry.quantity` | Sum quantity only within the same product/store/unit and verified expiry bucket. | Inventory; stock identity group. | R4. Exact unit retained. All-unit total unavailable without approved conversion; expired stock is not automatically saleable. |
| `inventory.expiry.report` | Dedicated expiry report (`INV-002`, `/reports/expiry`, `GET /api/reports/inventory/expiry`): one row per stock identity with quantity/unit/batch/expiry/days-remaining/bucket (expired, near-expiry within horizon or explicit period, unknown-expiry, valid). Population is expiry-tracked products (plus any position carrying a recorded expiry) with an established available balance; established-zero only on request; non-tracked stock without a date never appears as unknown. | Inventory typed reader + SuppliersPurchases typed reader (supplier from latest posted receipt, with distinct-supplier count); stock identity; pharmacy business date. | Implemented. Search (name/barcode/batch), store, bucket, horizon/period, server sort/paging, full-filter bucket counts. Supplier column requires `suppliers.view`; known/partial/unknown cost value requires `reports.cost.view` (unknown never zero, known subtotal labelled). CSV/XLSX/PDF/print share filters and authorized columns, 10,000-row cap, `reports.export.standard`, audited. |
| `inventory.stock_card.closing` | Verified opening baseline + sum signed `Posted` Inventory movement quantities through `asOf`, all in same stock identity/unit. | Inventory; stock identity. | R4. Only if movement history is complete from verified baseline; current imported position alone cannot reconstruct older dates. Must equal current balance when `asOf` is current and all movements are included. |
| `inventory.stock_turnover` | COGS released in period / average verified inventory valuation over same period. | Inventory valuation; product/store × period. | BLOCKED until cost valuation and daily/as-of balances exist. Never use unit count or purchases divided by current inventory value. |
| `inventory.days_of_cover` | Sellable normalized reference-unit quantity / average normalized posted net demand per active day in declared lookback. | Inventory + Sales; product/store. | BLOCKED until per-product/store policy, verified packaging conversion, return treatment and eligibility. No demand → undefined, not infinite zero. |
| `inventory.reorder_point` | Average daily eligible demand × approved supplier lead-time days + approved safety-stock quantity, all in a single reference unit. | Inventory + Sales + approved planning policy. | BLOCKED until per-product/store policy exists. User-configured lead time/safety unit; no hardcoded global threshold. |
| `inventory.suggested_order_quantity` | `max(0, targetStock − sellableOnHand − confirmedNotYetReceivedQuantity)` in policy reference unit. | Inventory + Purchases + planning policy. | BLOCKED until target/reorder policies and approved unit conversions exist. Exclude expired/quarantined positions and cancelled/unapproved POs. |
| `inventory.adjustment.loss` | Sum negative posted adjustment quantities, separated by reason; value only if verified cost layer is relieved. | Inventory; movement; posted time. | R4/R5. Quantity remains unit-scoped. “Loss value” unavailable if cost missing. |
| `product.sale.quantity` | Sum exact sale-line quantity per unit, or convert each line using the packaging snapshot version into a declared reference unit before grouping. | Sales + ProductsCatalog; sale line. | R2/R4. Without verified snapshot, group by unit and disclose; never sum unlike units. Returns subtract only accepted linked same-unit quantity for net demand. |
| `product.price.change` | Difference between successive approved price versions for same product/unit/currency, with effective intervals. | ProductsCatalog; price version. | R4. Show old/new absolute and percentage only if old price > 0; no inference from legacy source price candidates. |
| `product.identifier.coverage` | Products with at least one unique approved usable identifier / eligible catalog products. | ProductsCatalog; product. | R4. Ambiguous identifiers do not count as safe POS coverage; rejected/unreviewed states remain separately visible. |

## 5. Finance, operations, and historical metrics

| Metric ID / v1 | Meaning and exact formula | Owner / grain / date | State, precision, permission and reconciliation |
|---|---|---|---|
| `cash.account.book_balance` | Sum signed immutable `AccountMovement.Amount` by account, including opening and reversal movements; show active state. | CashFinancial; account; current or as-of complete ledger. | R2 correction. EGP. Include non-zero inactive accounts in total position; separately disclose their count and list active accounts. Reconcile movement ledger. |
| `cash.physical_count` | Last approved/recorded cash reconciliation counted amount by account/date. | CashFinancial; reconciliation. | R5. EGP; a count is an operator-reported value; show its status and time. It does not alter book balance. |
| `cash.reconciliation.variance` | `CountedBalance − BookBalance` stored at reconciliation time. | CashFinancial; account × reconciliation date. | Current reconciliation workflow stores this exact variance. Signed; positive = cash over book, negative = short. Reconcile row to its exact saved book/count snapshots; later account movements do not rewrite old reconciliation. |
| `cash.external.inflow` | Sum positive signed external cash effects for sale tender, customer collection, other income, supplier refund, cash deposit, and reversals of qualifying outflows. Classify a reversal by its linked original movement, not by `Reversal` alone. | CashFinancial; account movement; `CreatedAtUtc` business date. | R5. EGP; opening balance excluded. A reversal contributes its signed compensating amount to the same external-flow direction as its original movement's inverse. Reversals of either internal-transfer leg remain internal and excluded. |
| `cash.external.outflow` | Sum the magnitude of negative signed external cash effects for sale refunds, supplier payments, expense, withdrawal, and reversals of qualifying inflows. Classify a reversal by its linked original movement, not by `Reversal` alone. | CashFinancial; account movement. | R5. EGP positive outflow magnitude in report; raw signed value remains signed in statement. Opening is excluded. Reversals of either internal-transfer leg remain internal and excluded. `Adjustment` is reported separately until its direction and external classification are approved; never infer it from sign alone. |
| `cash.internal_transfer` | Sum source/destination `InternalTransfer` pair; report gross moved amount separately; net consolidated amount is zero. | CashFinancial; TransferGroupId. | R5. Each group must have exactly two equal/opposite legs across two accounts; reconcile pair. Never classify as income or expense. |
| `cash.net_external_flow` | `external inflow − external outflow` for selected period, including qualifying signed reversal effects under the original movement's classification. | CashFinancial; account/store scope. | R5. Excludes opening, both internal-transfer legs and unresolved adjustments. Does not equal profit or revenue. |
| `cash.opening_balance.pending_count` | Count opening requests `PendingApproval`, with pending total reported only as requested evidence, not book balance. | CashFinancial; opening request. | Current dashboard implemented as count. `reports.financial.view` + opening review permission. Pending is not included in cash/party balance. |
| `cash.opening_balance.approved_amount` | Sum approved opening request amount by target/effective date; zero approved rows counted as confirmed zero with amount zero. | CashFinancial; opening request. | R5. EGP; effective date is business date. If positive account opening posts a movement on approval, display the request’s effective date for the opening balance row, not approval `CreatedAtUtc`. |
| `receivable.collection.amount` | Sum customer collection allocation amounts; movement is positive account inflow. | CashFinancial; allocation. | R5. EGP. Allocation sum equals movement amount and open receivable decreases by same amount. |
| `payable.payment.amount` | Sum supplier payment allocation amounts; account movement is negative. | CashFinancial; allocation. | R5. EGP positive payment magnitude; open payable decreases by same amount. |
| `finance.category.original_amount` | Sum original amount of posted and reversed expense/other-income documents in range, grouped by the owning CashFinancial category. | CashFinancial; financial document × category; `BusinessDate`. | R2. Excludes drafts. Report shows expenses and classified other income separately; not sales, capital, transfers, or statutory revenue. |
| `finance.category.reversal_amount` | Sum the absolute value of the immutable linked reversal movements for reversed documents in the same scope. | CashFinancial; reversal movement × original document. | R2. Reconciliation requires each reversed document to reference one compensating movement; do not add the reversal as another original document. |
| `finance.category.net_amount` | `original_amount − reversal_amount` by category and document kind. | CashFinancial; category; `BusinessDate`. | R2. Exact decimal strings; expense and other-income categories remain separate and do not constitute a full operating-profit statement. |
| `finance.daily_cash_flow` | Sum positive and negative account movements by persisted `BusinessDate`, separated into incoming, outgoing, operating expense, and classified operating other income. | CashFinancial; account movement; `BusinessDate`. | R2 `/reports/financial-activity`. Uses the same period/account/store/search/type scope as the movement report. Null business date remains in separate undated totals and is never bucketed from insertion time. Owner capital and transfers are not operating income/expense. |
| `finance.owner_capital.contribution` / `finance.owner_capital.withdrawal` | Sum immutable owner contribution inflows and withdrawal outflows, retaining signed movement and reversal evidence. | CashFinancial; account movement; actor/account; `BusinessDate`. | R2 `/reports/owner-capital`. Requires `cash.owner-capital.manage`; never included in operating income, expenses, or gross profitability. |
| `finance.payment_fee.total` | Sum immutable `SalePaymentAllocation.FeeAmount` snapshots at payment-allocation grain. | Sales; posted sale payment allocation; `PostedAtUtc` in pharmacy business date. | R2 `/reports/payment-fees`. Includes only allocations with saved fee evidence and filters by account/store/search; invoice totals are not repeated across split tenders. |
| `finance.payment_fee.customer` / `finance.payment_fee.pharmacy` | Sum saved customer-borne and pharmacy-borne amounts separately from each posted payment-allocation fee snapshot. | Sales; posted payment allocation; fee policy snapshot. | R2 `/reports/payment-fees`. Current configuration is never applied to old tenders. The report is operational policy evidence, not external processor settlement confirmation. |
| `finance.legacy.evidence.count` | Count current snapshot `LegacyFinancialEvidence` by source table/classification/review status. | CashFinancial legacy archive; source record. | Current migration dashboard implemented. `reports.migration.view`; all 26,904 current records are review-required in baseline. A raw source amount remains text evidence only. |
| `finance.legacy.opening_balance` | No formula until type, direction, balance semantics, date and duplicate source reference are verified. | LegacyImport/CashFinancial evidence. | BLOCKED. Never show under financial balances or cash flow. |
| `employee.sales_activity` | Count/value posted modern invoices and posted returns grouped by recorded ActorUserId; map to Employee only through existing verified account link. | Sales + Identity/Employees; actor × period. | Current endpoint implemented under employee permission, but a return-only user not appearing in sale groups is a current completeness gap to fix. Null actor is “unassigned.” No legacy permission inference. |
| `employee.discount_override` | Count and amount of persisted line/invoice discounts and explicit price override events by verified sale actor. | Sales; actor × sale line/invoice; `PostedAtUtc`. | Implemented at posted line grain in `/reports/sales-discounts-overrides`. Invoice counts are distinct, allocated invoice discount is included once per line, signed price delta stays separate, missing actor remains `غير محدد`, and totals cover the full authorized filter scope independently of pagination. |
| `legacy.sales.source_record_count` | Count source sale/return headers and lines by lineage/table/fingerprint. | LegacyImport/Sales archive; source record. | Current evidence 25,839 headers/41,135 lines. `reports.migration.view`; source counts only. Not a sales KPI. |
| `legacy.sales.source_insert_chronology` | Count source-inserted records by source insertion timestamp. | LegacyImport/Sales archive; source record. | Historical only; explicitly “وقت إدخال المصدر,” never “تاريخ البيع.” Exact header `bill_date` is absent in the documented restore. |
| `legacy.purchase.source_record_count` | Count historical purchase/return headers and lines by source table/lineage. | LegacyImport/Purchases archive. | Current evidence 814 headers/13,616 lines. Source evidence only; not purchase totals, receipts, stock or payable. |
| `legacy.mapping.coverage` | `verified unique source rows linked / eligible source rows`, with unresolved/rejected/no-match counts and reason. | LegacyImport; source row and mapping version. | R6. Ratios expose numerator/denominator; duplicate references stay separate; no arithmetic amount is inferred. |
| `profit.gross_commercial_sales` | Sum eligible modern posted sale line totals after persisted discounts, less linked returns allocated from those original net line totals, according to selected activity/cohort date basis. | Sales; document/line. | R5; not statutory recognized revenue. The cost report exposes recorded discount and override count. Historical imports without verified discount evidence remain outside this metric. |
| `profit.cogs` | Sum verified receipt-layer cost released on posted sale line movements minus original sale cost restored by eligible linked return movements; append a separately audited historical correction when verified evidence resolves a prior unknown-cost issue. | Inventory costing + Sales; sale line/layer. | `/reports/cost-of-sales` provides invoice/product pagination and line drill-down, full-filter totals, linked return reversal, and coverage. Historical correction is immutable and does not rewrite the sale snapshot. Never use current buy price or historical source raw cost as substitute. |
| `profit.gross_contribution` | `profit.gross_commercial_sales − profit.cogs` for cost-complete eligible population only. | Sales + Inventory costing; sale cohort. | `/reports/profitability` reports this only when all scoped costs and commercial return values are known; incomplete contribution is suppressed. It is not net profit. |
| `profit.gross_margin` | `profit.gross_contribution / profit.gross_commercial_sales × 100`, only with positive denominator and same eligible population. | Sales + Inventory costing. | `/reports/profitability` suppresses it when cost/return coverage is incomplete or the denominator is zero. Requires financial and cost permissions. |

The operational report uses posted `SaleLine.LineTotal` as discounted commercial sale value and exposes recorded discounts as `GrossAmount - LineTotal`, with explicit override count/reason snapshots. A posted return's commercial value is cumulatively allocated from the original net `LineTotal` by exact accepted return quantity, preserving the original link and conserving four-place amounts across repeated returns. The report does not substitute refund/tender amounts. Historical records without verified discount evidence remain unavailable; no discount is inferred for them.
| `profit.operating_result` | `net sales − net COGS − classified operating expenses − prepared monthly salary obligations − posted inventory loss cost + classified other operating income`; `net sales = gross line sales − persisted discounts − commercial return value`. Pharmacy-borne tender fees are included once in operating expenses. Salary payouts are excluded from category expenses when their matching obligation is included. | Reports orchestration; Sales line/return activity by posted/return instant, Inventory cost/loss movement by effective instant, CashFinancial posted movement by persisted pharmacy business date, Employees obligation by month. | R4. Exact EGP `numeric`; requires `reports.cost.view`, `reports.financial.view`, Sales, Inventory and `employees.salary.view`. Incomplete costs, return commercial values, unknown active salaries, missing obligations, or unknown loss cost suppress gross/operating result. Reversals use their own activity date. Excludes capital, transfers, collections, settlements, opening balances, legacy evidence, purchases themselves, and unposted expiry alerts. |

### R4 period policy

`profit.operating_result` uses one activity-period basis for Sales, returns, cost events, classified financial movements and reversals. A sale uses its persisted posted timestamp converted through `IPharmacyCalendar`; a return and inventory cost event use their own posted/effective timestamp; a classified CashFinancial entry or reversal uses its persisted business date. The selected month is bounded by the current pharmacy business date; comparison is returned only after the selected calendar month is complete. Salary expense is the prepared month obligation, even when paid in another month. Payment totals and unpaid amounts are displayed for reconciliation only and are never deducted again. Unprepared historical salary is not estimated from today's setting.

The report shows category subtotals and searchable source documents under the same permissions. Category and detail page totals remain full-filter totals, including when the requested page is beyond the final populated page. Customer-paid fees are not pharmacy expense; only saved pharmacy-borne allocation fees are included. A salary financial document with category `SALARIES` is not added to classified expenses. A reversal contributes its compensating signed effect in the movement's own period.

## 6. Explicitly unavailable or policy-gated measures

| ID | Display name | Why unavailable; condition to enable |
|---|---|---|
| `sales.discount.amount` | قيمة الخصومات | Available from modern persisted sale snapshots in the R2 cost-of-sales report; historical source rows without verified discount evidence remain unavailable. |
| `sales.price_override.amount` | فرق سعر البيع عن السعر الأصلي | Modern sale-line snapshots expose the original and accepted unit price, exact rational quantity, override flag and reason. `/reports/cost-of-sales` reports signed override delta at line/invoice/product scope as `round((original unit price − accepted unit price) × exact line quantity, 4)`. `/reports/sales-discounts-overrides` groups posted discounted/overridden lines by saved sale actor; an absent actor remains `غير محدد`. |

### R2 discount and price-override actor report

`/reports/sales-discounts-overrides` reads posted modern sale lines only. Its reported invoice count is the distinct set of invoices containing at least one line with a positive saved discount or a saved price override under the requested period/store/search scope. A line with `GrossAmount < LineTotal` is invalid/incomplete evidence and is excluded from discount totals; it is never surfaced as a negative discount. Line discount is `GrossAmount - LineTotal`, which includes the persisted invoice discount allocation once at line grain. Override count is a count of overridden sale lines; override delta is the signed four-place difference between saved original and accepted unit prices times the exact rational line quantity. Discount and override delta are independent metrics and must not be added as if they were the same adjustment. Source actor is the user saved on the posted sale; missing actor evidence is grouped as `غير محدد`, never inferred from the current cashier or employee directory. Totals cover the full filtered result independently of actor pagination. The endpoint and export require `reports.employee.view` in addition to operational, financial, receipt and store permissions.
| `sales.historical.business_date` | تاريخ البيع التاريخي | Source invoice business date missing. Source insert timestamp is not a substitute. |
| `sales.historical.net_revenue` | صافي المبيعات القديمة | Source arithmetic/tender evidence is inconsistent and return matching has duplicate source reference cases; preserve rows only. |
| `sales.quantity.all_units` | إجمالي كمية البيع | Mixed packaging units cannot be summed absent same-version conversion to declared unit. |
| `purchase.historical.received_cost` | تكلفة الاستلام القديمة | No approved legacy purchase unit, bonus allocation, cost layer, posting or return semantics. |
| `inventory.historical.daily_balance` | رصيد المخزون بتاريخ سابق | Snapshot is opening/current evidence; change tables are not a complete verified movement ledger. |
| `inventory.low_stock` | النواقص | Requires authorized product/store min/target, unit, lead-time and safety-stock policy. |
| `inventory.slow_moving` | الرواكد | Requires declared no-sale lookback and completeness; legacy sales dates cannot supply a reliable history. |
| `inventory.stock_valuation` | قيمة المخزون | Current valuation exposes known remaining cost-layer value and unknown/partial coverage. Inventory also supports end-of-business-day historical layer valuation from its immutable tracking baseline; dates before that baseline are unavailable, late-recorded changes appear from their recorded date, and historical sellability is not reconstructed. Audited opening-cost review requires verified evidence. Raw legacy buy price remains candidate evidence only. |
| `inventory.loss.writeoff` | هالك المخزون | Permissioned report of posted negative adjustments with an explicit loss reason; exact quantities remain scoped to their recorded unit. Known value is based only on cost movement evidence. Unknown or partial cost stays unresolved. Count corrections and reversed movements are excluded. |
| `inventory.turnover` | دوران المخزون | Requires COGS and average verified historical stock value over the same period. |
| `customer.overdue` / `supplier.overdue` | المتأخرات | Due dates/payment terms not recorded; age since invoice/entry is not delinquency. |
| `finance.legacy.balance` | رصيد مالي قديم | Type codes/direction/reference collisions unresolved; no posting or netting allowed. |
| `finance.cash.revenue` | الإيراد النقدي | Cash inflow is not revenue; sales/collection/refund and internal transfers have different meanings. |
| `finance.statements.profit_loss` | قائمة دخل أو مركز مالي رسمي | No complete accounting classification/accrual/tax/period-close contract. Reports provides operational subledger views only. |
| `employee.performance.score` | تقييم أداء الموظف | No agreed denominator, shift exposure, prescription mix or accountability policy. Report objective activity counts only. |
| `product.category/manufacturer.performance` | تحليل فئة/شركة مصنع | Legacy reference candidates are not normalized operational dimension FKs. |

## 7. Worked reconciliation examples

### 7.1 Cash sale, credit sale, return and refund

Invoice commercial total is EGP 100.00 with EGP 60.00 cash and EGP 40.00 customer credit. Sales commercial value = 100; tender allocation is 60 cash + 40 credit; account cash movement is +60; receivable original amount is +40. If EGP 10.00 of goods is returned and the customer receives EGP 6.00 cash while EGP 4.00 is credited back to receivable, the return commercial value is 10, cash refund is 6, and customer receivable adjustment is 4. Net commercial sale value is 90; cash movement is +54; none of these values is gross profit. Each fact reconciles separately.

### 7.2 Partial purchase receipt, bonus, payment and return

Invoice total EGP 1,000 is received in two receipts. Invoice value is counted once (1,000), receipts are counted twice, and received quantity accumulates by exact line unit. A payment allocation of 300 produces payable 1,000 and remaining payable 700; it is not another purchase cost. If 50 units are returned, the return quantity is linked to the original receipt line, supplier credit is recorded separately, and inventory valuation relief uses the cost layer. Bonus units reduce effective cost only when actually recorded as received.

### 7.3 Unit aggregation

If product quantity A is 2 علبة and quantity B is 3 شريط, do not report 5. Convert both through the approved packaging version into one declared reference unit; if the conversion is unapproved/unknown, show 2 علبة and 3 شريط in separate rows and mark combined quantity unavailable.

### 7.4 Transfers and reversals

A transfer of EGP 250 has two account legs: source −250 and destination +250. Gross internal moved amount is 250; consolidated external cash flow is 0. A reversal contributes equal opposite compensating legs and never edits either original. Reconcile by TransferGroupId and ReversesMovementId.

### 7.5 Empty, unknown and unavailable

No posted invoice in a valid scoped period means invoice count 0. A missing/unverified legacy invoice date means date-based historical sales count is unavailable, even if the record count is known. A user without financial permission receives neither financial values nor financial totals/chart aggregates. An approved zero opening balance is a known zero with a verified event; absence of an approved opening plus unresolved legacy evidence is not a verified real-world zero.

## 8. Owner dashboard (R8) — one definition everywhere

The owner dashboard (`GET /api/reports/owner-dashboard`), its drilldowns, print, CSV, Excel and PDF
consume the same backend contracts. The frontend never recalculates a KPI. A different basis always
carries a different Arabic label.

| Metric | Definition (single source) | Basis label shown |
|---|---|---|
| Gross invoice sales | `SUM(posted SaleDocument.Total)` in the Africa/Cairo business-date period; equals the sales-analysis full-filter total for the same period | إجمالي فواتير البيع المرحلة قبل المرتجعات (شامل الخدمات) |
| Product line value | Gross invoice sales − additional service charges (= sum of posted line totals after discounts) | مبيعات الأصناف بعد الخصم قبل المرتجعات |
| Service income | `SUM(AdditionalChargeTotal)` on posted invoices; separate line in dashboard, operating result, exports. Never folded into product sales, never omitted from operating result | إيراد الخدمات الإضافية |
| Commercial returns | Posted return documents by return-event business date, valued from the original sale-line net allocation (not refund cash) | مرتجعات تجارية مرحلة في الفترة |
| Net sales | Gross invoice sales − commercial returns of the period. If any return line lacks its original sale-line link, net is **unavailable** with an Arabic reason — never a partial number presented as final | صافي المبيعات شامل الخدمات بعد مرتجعات الفترة |
| Operating-result net sales | Product net sales only (gross product − discounts − returns), excluding service income, which is its own line added once to operating result | صافي مبيعات الأصناف بعد الخصم والمرتجعات |
| Collections | Signed `CustomerCollection` account movements by persisted business date, net of reversals of collections in the period; includes overpayment that became customer credit. Undated collections are disclosed separately, never bucketed by UTC/browser date. Collections are cash received, not sales. Drilldown uses the `CustomerCollectionsNet` financial-activity filter (dated collections plus their reversals) so detail incoming − outgoing equals the KPI | تحصيلات عملاء مستلمة في الفترة |
| Purchases value | Each posted `PurchaseDocument.GrandTotal` once, dated by supplier `InvoiceDate`. Held purchases excluded. Posted receipt count by receipt `PostedAtUtc` is a separate count. Drilldown opens the purchases list filtered `status=Posted` with the same invoice-date range | قيمة فواتير الشراء المرحلة بتاريخ الفاتورة |
| Held sales/purchases | Current held documents only; no stock/receivable/account effect. Held-sale value uses the single `SalesMoneyMath.EstimatedHeldTotal` definition; unknown price/quantity/service charge ⇒ unknown-value count, never zero | فواتير معلقة الآن (لا تدخل المبيعات/المشتريات) |
| Operating cash | Book balance (signed account movements) of **active EGP** accounts only, grouped by type (drawer/safe/InstaPay/Vodafone Cash/wallet/bank/card settlement/other). Type slices sum to the operating total. Inactive-with-balance is an exception outside the total; non-EGP is shown per currency and never added to EGP | إجمالي حسابات التشغيل النشطة بالجنيه |
| Customers عليه/له | Per customer: outstanding receivables − remaining customer credit. عليه = sum of positive per-customer balances; له = magnitude of negative ones; net = عليه − له. Example: owed 1000, pays 1500 ⇒ له 500. One customer's credit never hides another's debt | عليه / له عند الصيدلية / الصافي |
| Suppliers علينا/لنا | Per supplier signed payable outstanding; positive directions and negative directions summed separately across suppliers, never net-hidden | علينا للموردين / لنا عند الموردين / الصافي |
| Expiry near | Same reader and default horizon as the expiry report: **180 days**, horizon end date shown | قربت تنتهي خلال 180 يوم |
| Shortages | Open automatic + manual shortages from the shortages service; unavailable (not zero) without its permission | النواقص المفتوحة |
| Product performance | Product × unit grain; quantity summed only within the same unit, never across units. Default rank by line value after discount, not by line count. Sort by value/quantity/name/invoices, server-side, with full-filter totals independent of page | أداء الأصناف — كل صنف ووحدة لوحدهم |

Report UX contract (all R8-touched reports): server-side sort/filter/pagination over the full
result; default newest business date/time with a stable tie-breaker (expiry report defaults to
soonest expiry first, its management action order, and is user-sortable); user-changeable sort with
visible direction; page-size selector that never changes full-filter totals; filters/search/presets/
reset persisted in the URL for back navigation; print/PDF/Excel/CSV export the **full** filtered and
sorted report with period, filters, generated time and record count, rejecting explicitly above
10,000 records instead of truncating. Dashboard print renders the exact full rows of the backend CSV export (one repeatable-read snapshot for KPIs plus all product rows), and dashboard filters can be saved as a named view (`owner.dashboard`) like other reports. A section/side the caller cannot see is absent/null, never zero.

Reporting indexes added 2026-12-30 (migration `OwnerDashboardReportingIndexes20261230`, additive
only, no new source of truth): sale documents by status/posted/number, sale lines by
product/unit/document, sale returns by status/created, purchase documents by status/invoice date,
account movements by type/business date, held sales by status/created. Chosen from the dashboard and
report query predicates; no aggregate/snapshot field was added because documents and movements remain
the single source and no measured need justified a derived copy. Measured 2026-12-30 on a disposable PostgreSQL with 50,000 synthetic posted sales/lines over a year (warm cache, SQL-only): 30-day sales aggregate 2.5 ms via `ix_sale_documents_status_posted_number`; product×unit grouping for 30 days 24 ms. Representative imported-data profiling remains a field task.

## 9. Sales, returns, discounts, payment mix and held sales (R9)

R9 reports (`sales.detail`, `sales.returns`, `sales.discounts-overrides`,
`sales.payment-mix`, `sales.held`) consume the §8 definitions unchanged; the
dashboard, detail, groups, alerts, print, CSV, XLSX and PDF read the same
backend rows. A different basis always carries a different Arabic label.

| Metric | Definition (single source) | Basis label shown |
|---|---|---|
| Gross product value | `SUM(sale_lines.gross_amount)` on posted invoices in the Africa/Cairo period | قيمة الأصناف قبل الخصم |
| Discount total | `SUM(gross_amount - line_total)` per posted line (the operating-result/dashboard definition). Line discount and allocated invoice discount are the recorded split; their sum may differ by line rounding | إجمالي الخصم المسجل · خصم سطور / خصم فاتورة موزع |
| Product net / service / gross invoice | §8 unchanged: product net = invoice total − service; gross invoice includes service | مبيعات الأصناف بعد الخصم قبل المرتجعات · إيراد الخدمات الإضافية · إجمالي فواتير البيع المرحلة قبل المرتجعات (شامل الخدمات) |
| Settlement kind | From actual payment allocations: `Credit` amount > 0 and other methods > 0 = mixed; only `Credit` = credit; otherwise settled now (including `CustomerCredit`, paid from the customer's credit balance). No allocation = settlement not recorded, never assumed cash | مسددة / آجل / مختلطة (جزء مسدد وجزء آجل) / تسوية غير مسجلة |
| Returns against an invoice | Commercial value of posted returns linked to that invoice's lines, all dates | مرتجعات على الفاتورة حتى الآن · صافي الفاتورة بعد مرتجعاتها |
| Period commercial returns / net sales | §8 unchanged (return-event date). Net is unavailable with an Arabic reason when any period return line lacks its original sale-line link, or when a settlement/payment/search filter cannot be applied to returns the same way | مرتجعات تجارية مرحلة في الفترة · صافي المبيعات شامل الخدمات بعد مرتجعات الفترة |
| Return commercial value | Cumulative allocation of the original line net total by returned quantity (returning 1 strip of a 2-strip 90 line = 45). A return line without an original sale-line link is unknown with its line count, never invented and never zero | القيمة التجارية للمرتجع / قيمة معروفة + سطور غير محسومة |
| Refund cash vs customer credit | Header `TotalRefundAmount` classified by recorded refund method: `Credit`/`CustomerCredit` = customer credit / receivable reduction; other methods = cash refund. Distinct from commercial value | إجمالي المردود · مردود نقدي · رصيد دائن / تخفيض آجل للعميل |
| Cost reversal | `SaleReturnRestore` cost movements on every stock movement of the return line, verified amounts only. Rejected stock restores nothing (known zero). No verified restore evidence = unknown with line count. Cost-permission gated in rows, totals and exports | عكس التكلفة المعروف + سطور غير محسومة |
| Price-override delta | Signed `(original unit price − accepted unit price) × exact quantity`, rounded once to 4 places. Separate from recorded discount | فرق السعر عن الأصلي |
| Discount limit vs actual | The limit shown is the user's **current** configured limit (no sale-time snapshot exists) and is labelled as current. Actual = each invoice's combined discount and its percent of invoice subtotal; over-limit counts invoices above the current limit | حد المستخدم الحالي · أعلى نسبة خصم فاتورة · فواتير فوق الحد الحالي |
| Payment mix gross | Allocation grain by method × account. A split-tender invoice contributes each partial amount to its method and is counted once in the filtered invoice total; allocation total minus invoice total is shown as the reconciliation difference | إجمالي توزيعات الدفع · إجمالي فواتير الفترة المطابقة (مرة واحدة) |
| Net settled | Allocation amount + customer-paid fee − pharmacy fee, from sale-time fee snapshots | صافي التسوية بعد الرسوم |
| Refunds by method | Posted return documents of the period by recorded refund method (return-event basis), shown beside allocations and only then netted in an explicitly mixed-basis column | مردودات بنفس الطريقة في الفترة · الصافي بعد مردودات الفترة |
| Held sales | Current held documents with age in pharmacy business days and the single `EstimatedHeldTotal` value; unknown price/quantity/service = unknown-value count. Conversion/cancellation counts are the created-in-period cohort by current status. Held never enters posted sales, stock or accounts | فواتير معلقة الآن (لا تدخل المبيعات) · قيمة معروفة / غير محسومة · نسبة الاكتمال |

Report UX contract (§8) applies to every R9 report: server sort/filter/
pagination over the full result, default newest with stable tie-break (discount
and payment-mix groups default to largest discount/gross, their management
order, and are user-sortable), visible sort direction, page-size selector,
full-filter totals separate from page totals, search/presets/reset, URL and
saved-view persistence, and full filtered+sorted print/PDF/Excel/CSV with
period, filters, generated time and record count, rejecting above 10,000
records. Customer identity requires `customers.view`, employee identity
`employees.list.view`/`reports.employee.view`, payment split
`reports.financial.view` + `cash.summary.view`, refund amounts
`reports.financial.view`, and cost reversal `reports.cost.view`; a hidden side
is absent/null in rows, totals and exports, never zero, and identity filters
without the permission are rejected.

Reporting indexes added 2026-12-30 (migration
`SalesReportsR9Indexes20261230`, additive only, no new source of truth):
sale documents by actor/posted and customer/posted, sale returns by
actor/created and customer/created, payment allocations by method/account,
held sales by creator/status/created. The existing return-line index by
original sale line already serves the commercial-return join.
Chosen from the R9 filter, grouping and commercial-return join predicates.

## 10. Customers, statement, aging and collections (R10)

R10 reports (`customers.balances`, `customers.statement`, `customers.aging`,
`customers.collections`) consume the §8 عليه/له definition unchanged; the
dashboard, customers report, aging, statement closing, alerts, print, CSV,
XLSX and PDF read the same backend rows. A different basis always carries a
different Arabic label.

| Metric | Definition (single source) | Basis label shown |
|---|---|---|
| Signed balance as of a date | Per customer: receivable originals − collection allocations − return adjustments − credit originals + credit consumptions, all posted before the end of the Africa/Cairo as-of day. Identical to outstanding − remaining today, so dashboard (today) = report = aging = statement closing for the same as-of | الرصيد كما في نهاية الفترة · عليه / له عند الصيدلية / خالص |
| عليه / له | Netted inside each customer first (§8); عليه = positive part, له = magnitude of the negative part. One customer's credit never hides another's debt. Owed 1000, pays 1500 ⇒ له 500; deposit 1000 from zero ⇒ له 1000 | عليه (بعد مقاصة كل عميل) · له عند الصيدلية · الصافي (عليه − له) |
| Credit limit state | `CreditLimit` null = open/unlimited, never zero and never blocked. Over = signed balance > limit; near = signed ≥ 80% of limit; utilization = max(signed, 0) ÷ limit. Raising the limit is reflected immediately | بدون حد (مفتوح) · عدّى الحد · قرب من الحد · داخل الحد · نسبة استخدام الحد |
| Oldest balance age | Age in business days of the oldest lot remaining after netting the smaller side against the oldest lots of the larger side (FIFO). Age from posting only — there are no due dates, so never "overdue" | عمر أقدم رصيد من تاريخ ترحيله، مش تاريخ استحقاق |
| Aging buckets | 0–30 / 31–60 / 61–90 / 91–180 / >180 business days by posting age of the net lots, عليه and له separately; bucket totals reconcile to dashboard عليه/له for the same as-of and filters | أعمار أرصدة العملاء — عليه وله منفصلين |
| Period sales / discounts / returns | Posted invoices in the period (§8/§9): gross invoice total including service, discount = Σ(gross − line total), commercial returns by return-event date with unknown lines disclosed. Held sales never enter | مبيعات الفترة شامل الخدمات · خصومات الفترة · مرتجعات تجارية في الفترة |
| Period collections / deposits | §8 collections definition per customer (business date, net of reversals, undated disclosed separately). Deposits are the `CUSTOMER_DEPOSIT` subset (advance with no allocation); credit created is the overpayment/deposit part that became له | تحصيلات الفترة صافية بعد العكس · توريدات الفترة · زيادة أصبحت له |
| Credit consumption | Customer-credit consumptions posted in the period (paying from له) | دفع من رصيد العميل في الفترة |
| New / dormant | New = customer registered inside the period. Dormant = bought before the period and not inside it. Both bases are labelled; neither is inferred from balance | جديد اتسجل في الفترة · خامل: اشترى قبلها ومشتراش فيها |
| Statement | Opening = sum of balance effects before the period; each posted sale (effect = آجل + paid-from-balance), collection/deposit (−amount), return-to-balance, adjustment, credit entry, credit consumption and collection reversal is one chronological row; running balance is computed ascending and never changes with display sort; opening + period effects = closing | كشف حساب عميل · رصيد أول الفترة · الرصيد الجاري · رصيد آخر الفترة |
| Collections report | Collection/deposit/reversal movements by business date with method/account/employee groups; net equals dashboard collections for the same period unfiltered; undated movements are disclosed and excluded from period totals unless explicitly shown | تحصيلات وتوريدات العملاء · بدون تاريخ عمل مثبت |

Report UX contract (§8) applies to every R10 report: server sort/filter/
pagination over the full result, default newest activity/movement with
stable tie-break (aging defaults to oldest balance first, its management
order, and is user-sortable), visible sort direction, page-size selector,
full-filter totals separate from page totals, search/presets/reset, URL and
saved-view persistence, and full filtered+sorted print/PDF/Excel/CSV with
period, filters, generated time and record count, rejecting above 10,000
records. Contact requires `customers.contact.view`, balance/limit/aging/
statement amounts `customers.financial.view`, collections amounts/account
`reports.financial.view` + `cash.summary.view`, and employee identity
`employees.list.view`/`reports.employee.view`; a hidden side is absent/null
in rows, totals and exports, never zero, and balance/limit filters or sorts
without the permission are rejected.

Reporting indexes added 2026-12-31 (migration
`CustomersReportsR10Indexes20261231`, additive only, no new source of
truth): customer receivables by customer/created, collection allocations by
receivable/created, credit entries by customer/created and by movement,
credit consumptions by entry/created. Chosen from the R10 as-of lot,
statement and collections predicates; balances remain derived from the
posted documents and movements, never a stored snapshot.

## 11. Suppliers, statement, aging, purchases, orders, returns and price comparison (R11)

R11 reports (`suppliers.balances`, `suppliers.statement`, `suppliers.aging`,
`purchases.analysis`, `purchases.orders`, `purchases.returns`,
`purchases.price-comparison`) consume the §8 علينا/لنا and purchases
definitions unchanged; the dashboard, suppliers report, aging, statement
closing, alerts, print, CSV, XLSX and PDF read the same backend rows. A
different basis always carries a different Arabic label. Quantities are
never summed across units, and an unknown price/cost/expected value is
disclosed as unknown, never zero.

| Metric | Definition (single source) | Basis label shown |
|---|---|---|
| Signed balance as of a date | Per supplier: payable originals − payment allocations + refund allocations − return/edit adjustments − overpayment credit created, all posted before the end of the Africa/Cairo as-of day. A reversal posted before the as-of undoes its original payment/refund completely (allocations and overpayment credit net to zero). Identical to Σ outstanding today, so dashboard (today) = suppliers report = aging = statement closing for the same as-of | الرصيد كما في نهاية الفترة · علينا للمورد / لنا عند المورد / خالص |
| علينا / لنا | Netted inside each supplier first (§8); علينا = positive part, لنا = magnitude of the negative part. One supplier's credit never hides another's debt | علينا للموردين (بعد مقاصة كل مورد) · لنا عند الموردين · الصافي (علينا − لنا) |
| Payable limit state | `MaxPayableLimit` null = open/unlimited, never zero and never blocked. Over = signed balance > limit; near = signed ≥ 80% of limit; utilization = max(signed, 0) ÷ limit | بدون حد (مفتوح) · عدّى الحد · قرب من الحد · داخل الحد · نسبة استخدام الحد |
| Oldest balance age | Age in business days of the oldest lot remaining after netting the smaller side against the oldest lots of the larger side (FIFO), from the payable business date (supplier invoice date or opening/credit posting). There are no contractual due dates, so never "overdue" | عمر أقدم رصيد من تاريخ الفاتورة/الترحيل، مش تاريخ استحقاق |
| Aging buckets | 0–30 / 31–60 / 61–90 / 91–180 / >180 business days by age of the net lots, علينا and لنا separately; bucket totals reconcile to dashboard علينا/لنا for the same as-of and filters | أعمار أرصدة الموردين — علينا ولنا منفصلين |
| Period purchases | Posted purchase invoices by supplier `InvoiceDate`, each `GrandTotal` once (§8); partial receipts never repeat the invoice value. Held/posting-failed never enter | مشتريات الفترة بتاريخ الفاتورة · قيمة فواتير الشراء المرحلة بتاريخ الفاتورة (كل فاتورة مرة واحدة) |
| Period receipts / received value | Posted goods receipts by receipt posting time; received value is the immutable receipt-line cost snapshot, unknown-cost lines counted and disclosed | استلامات الفترة · قيمة المستلم المعروفة |
| Period payments / refunds | Supplier payment movements by business date, gross, reversals and net shown separately; refunds likewise. Movements without a proven business date are disclosed separately and excluded from period payment totals | دفعات الفترة صافية بعد العكس · ردود نقدية في الفترة · بدون تاريخ عمل مثبت |
| Period returns / bonus | Posted purchase returns by posting time; return credit from payable adjustments; unresolved = `FinancialStatus != SupplierCreditPosted`. Bonus quantity per exact unit from posted receipt lines; bonus value = receipt-line cost × bonus ÷ (paid + bonus), the allocated effective-cost share, never cash paid for bonus | مرتجعات الفترة · رصيد دائن من مرتجعات الفترة · قيمة البونص بالتكلفة الفعلية الموزعة |
| Statement | Opening = sum of balance effects before the period; each payable (cash/partial/credit invoice, opening, edit increase), return credit, adjustment, payment, refund and reversal is one chronological row by posting time; a cash invoice and its immediate payment appear as a pair with no net علينا increase; running balance is computed ascending and never changes with display sort; opening + period effects = closing | كشف حساب مورد · رصيد أول الفترة · أثرها على علينا · الرصيد الجاري · رصيد آخر الفترة |
| Purchases analysis value | Invoice/supplier/employee/store/status/payment grain: Σ posted `GrandTotal` once. Item+unit grain: allocated line value after document discount/charges allocated by line total (last line takes the residual) — a different basis with its own label. A product filter at non-item grain selects whole invoices containing the product; their value stays whole-invoice value | قيمة فواتير الشراء المرحلة بتاريخ الفاتورة · صافي تكلفة سطور الصنف الموزعة بعد خصم ومصاريف الفاتورة |
| List price / discount | List value = public price × paid quantity where public price is known; line discount = list − line total; discount % over known list value only. Public 100 at 20% ⇒ net unit cost 80 | قيمة سعر الجمهور المعروفة · خصم السطور المعروف |
| Paid / payable remaining | Paid = recorded `PaidAmount` on the invoices; payable remaining = current outstanding of the invoices' payable rows (including edit-increase rows), null if any included posted invoice has no payable row rather than a partial total presented as final | مدفوع مسجل · المتبقي الحالي على المستحقات |
| Held / posting-failed | Current-state count, held value and oldest age (Africa/Cairo business days), supplier/store filtered; excluded from posted purchases and balances. Explicitly filtering status to held/failed/all relabels the value basis so it is never presented as posted purchases | معلقة وفاشلة ترحيل الآن · لا تدخل المشتريات المرحلة |
| Purchase orders | Period by order creation time; ordered/reserved/received/remaining per exact unit (remaining = ordered − reserved − received, clamped at zero). Expected value only where expected public price and discount are both known; fulfillment % = received expected ÷ expected known | طلبيات الشراء وتنفيذ الموردين · القيمة المتوقعة المعروفة · نسبة التنفيذ بالقيمة المتوقعة |
| Purchase returns | Quantity per exact unit at original purchase terms; inventory cost relieved = absolute stock-movement cost (unknown lines disclosed); supplier credit from payable adjustments; cash refund is not recorded against a return document, so it is attributed FIFO to return credits on the same payable row and labelled as such; unresolved financial state disclosed | تكلفة مخزون اتحررت معروفة · رصيد دائن للمورد · رد نقدي موزع على المرتجع FIFO · ماليتها غير محسومة |
| Price comparison | Posted purchase lines by invoice date, grouped by product + unit + packaging definition + packaging version only — never box vs strip or different packaging. Last = latest invoice in the group; best = lowest effective unit cost (allocated value ÷ paid+bonus quantity, including document discount/charges). Supplier-item last terms are association memory with no unit dimension, labelled as not same-unit proof | مقارنة أسعار وخصومات الموردين · التكلفة الفعلية للوحدة شامل البونص والمصاريف · آخر شروط مسجلة عند المورد |

Report UX contract (§8) applies to every R11 report: server sort/filter/
pagination over the full result, default newest activity/movement/invoice
with stable tie-break (aging defaults to oldest balance first, its
management order, and is user-sortable), visible sort direction, page-size
selector, full-filter totals separate from page totals, searchable
supplier/product/unit/employee/store comboboxes, search/presets/reset, URL
and saved-view persistence, drill-down to statement/invoice/order, and full
filtered+sorted print/PDF/Excel/CSV with period, filters, generated time
and record count, rejecting above 10,000 records. Balance/limit/aging/
statement amounts and supplier contact require `purchases.financial.view`
(there is no separate supplier-contact permission; contact is never
searchable, so search cannot be used as an oracle for masked contact),
cost/price/expected/received-value `reports.cost.view` or
`purchases.financial.view`, supplier identity `suppliers.view`, employee
identity `employees.list.view`/`reports.employee.view`, and statement
account/method `reports.financial.view` + `cash.summary.view`; a hidden
side is absent/null in rows, totals and exports (explicitly
«محجوب بالصلاحية» in export cells), never zero, and balance/limit/cost/
identity filters or sorts without the permission are rejected. The price
comparison group summary shows the first 50 groups with the total group
count disclosed; the line rows themselves paginate and export in full.

Reporting indexes added 2026-12-31 (migration
`SuppliersPurchasesReportsR11Indexes20261231`, additive only, no new source
of truth; four redundant single-column FK indexes are replaced by the
composites below): purchase documents by supplier/invoice-date and
store/invoice-date, purchase lines by product/unit, goods receipts by
status/posted, goods receipt lines by purchase line, purchase returns by
supplier/posted and status/financial-status, purchase return lines by
original line, supplier payment allocations by payable/created, supplier
payable adjustments by payable/created and source document, purchase
orders by supplier/created, purchase order lines by product/unit, purchase
order allocations by line/status. Chosen from the R11 period, grouping,
statement, aging and price-comparison predicates; balances remain derived
from the posted documents and movements, never a stored snapshot.

Performance note (2026-12-31): the migration was applied and the indexes
verified present on the disposable `pharmacore_test_r11` database, and the
R11 reconciliation test runs end to end there; no representative-volume
(large pharmacy history) timing was measured, so no latency claim is made.
The suppliers/aging readers load the bounded supplier/finance sets and
aggregate in memory inside one repeatable-read snapshot; re-measure with a
realistic migrated copy before relying on these reports at large volume.

## 12. Product 360, catalog quality and price changes (R12)

R12 reports (`products.360`, `products.catalog-quality`,
`products.price-changes`) consume the §8–§11 definitions unchanged; the
dashboard, detail reports, alerts, print, CSV, XLSX and PDF read the same
backend rows. A different basis always carries a different Arabic label.
Quantities are never summed across units, and an unknown price/cost is
disclosed as unknown, never zero.

| Metric | Definition (single source) | Basis label shown |
|---|---|---|
| Item code vs barcode | Item code = unique `ProductCode`/`InternalCode` identifier, else the legacy source id (the label rule); ambiguous codes are disclosed and never guessed. The scannable barcode is only the `PrintBarcode` identifier. Example: item code `7758` is not a barcode. Supplier code appears only when the pack's supplier is known (last posted receipt), preferring the legacy original code | كود الصنف (مش الباركود) · باركود قابل للمسح · كود المورد (آخر استلام) |
| Current prices | Active `ProductSalePrice` per unit: base = full-unit public price, derived = exact rational base ÷ units-per-reference (100/3 strips; payable examples 33.33 / 66.67 / 100, rounding once at the payable line), manual-fixed = preserved exactly and warned when it differs from the derived value (manual strip 40 stays 40) | سعر جمهور الوحدة الكاملة · محسوب تلقائيًا من الوحدة الكاملة · ثابت يدويًا |
| Stock physical vs sellable | Physical = every stock position of the product by store/unit/expiry/batch with its exact quantity (unknown quantity disclosed). Sellable = the expiry-report rule (Available, active store, MODERN provenance, proven batch/expiry identity, not expired). Quantities per exact unit only | الرصيد الفعلي بالوحدة · القابل للبيع بالوحدة |
| Expiry risk | Expiry-report scope and buckets unchanged: Available positions of expiry-tracked products (plus any dated position), 180-day horizon, expired / near / unknown / valid counts equal the expiry report for the same product/store | قربت تنتهي خلال 180 يوم · بدون تاريخ صلاحية مثبت |
| Valuation | Cost-layer definition unchanged: known value = Σ `remaining_value` of Verified/VerifiedZero layers with remaining quantity, physical and sellable separately; positions fully/partially/unknown cost counted; unknown never folded in as zero | قيمة التكلفة المعروفة (فعلي / قابل للبيع) |
| Period sales by unit | Posted sale lines in the Africa/Cairo period (§8/§9): quantity per exact unit, gross, discount = gross − line total, net after discount before returns. Held/failed/cancelled never enter | مبيعات الأصناف بعد الخصم قبل المرتجعات — كل وحدة لوحدها |
| Period returns | Return-event period (§9): commercial value from cumulative allocation of the original line net; unlinked lines unknown with count. Net after returns uses known commercial value only and is labelled as such | مرتجعات تجارية معروفة · صافي بعد مرتجعات الفترة المعروفة |
| Profit and coverage | Known profit = net of lines with verified cost − their verified cost; coverage = those lines' net ÷ period net × 100. Lines with unknown cost are counted, never treated as zero cost, so profit is never presented as complete when coverage is partial | ربح معروف (تغطية التكلفة) |
| Purchases / supplier terms history | The R11 purchases-analysis (item grain, allocated line value) and price-comparison rows themselves, embedded unchanged; supplier last terms are association memory labelled as such. No second purchase calculation exists in R12 | صافي تكلفة سطور الصنف الموزعة · التكلفة الفعلية للوحدة شامل البونص والمصاريف · آخر شروط مسجلة عند المورد |
| Shortages / on-order | Open shortages (Pending/PartiallyFulfilled) per unit; on-order remaining = ordered − reserved − received per exact unit over Open/PartiallyReceived orders (R11 order definition, clamped at zero) | نواقص مفتوحة · متبقي في طلبيات مفتوحة |
| Movements summary | Posted stock movements in the period grouped by type × unit, exact signed quantity per unit | حركات الفترة المرحلة |
| Stocktake variances | Posted count items in the period: before/after/variance in the reference unit exactly as counted | فرق الجرد (وحدة مرجعية) |
| Alternatives | Documented active ingredient + strength + dosage form match only, both products documented and active; never a therapeutic-equivalence claim | بدائل موثقة — نفس المادة والتركيز والشكل فقط |
| Price changes | Every `ProductSalePrice` row by effective time (Africa/Cairo period); old price = previous row for the same product+unit (first price labelled, never zero); source from the label queue/bulk batch (bulk batch id + reason), derived rows labelled as computed from the base change; label queue pending/printed/cancelled counted per price row | تغيرات أسعار الجمهور · أول سعر · تحديث جماعي |
| Catalog quality | One row per product × issue: missing/ambiguous barcode, missing/ambiguous item code, missing Arabic/English name, missing active price, packaging not approved, expiry-policy conflict, alternatives undocumented, retired with stock, duplicate candidate (same normalized Arabic name). Severity: critical (blocks selling/scanning), warning, info. Each row links to the existing fix screen | جودة بيانات الأصناف · حرج — يوقف الشغل |

Report UX contract (§8) applies to every R12 report: server sort/filter/
pagination over the full result, default newest (catalog quality defaults
to critical-first then newest updated, its management order, and is
user-sortable), visible sort direction, page-size selector, full-filter
totals separate from page totals, searchable product/unit comboboxes plus
hidden barcode-scanner capture (scan selects the product; item code also
resolves), search/presets/reset, URL and saved-view persistence, drill-down
to source documents and fix screens, and full filtered+sorted
print/PDF/Excel/CSV with period, filters, generated time and record count,
rejecting above 10,000 records. Product 360 print renders the exact backend
CSV export rows. Cost/profit/valuation requires `reports.cost.view` or
`purchases.financial.view`, supplier identity/code `suppliers.view`,
employee/actor identity `employees.list.view`/`reports.employee.view`, and
purchases/terms sections `purchases.view`; a hidden side is absent/null in
rows, totals and exports (explicitly «محجوب بالصلاحية» in export cells),
never zero.

Reporting indexes added 2026-12-31 (migration
`ProductsReportsR12Indexes20261231`, additive only, no new source of truth;
one redundant single-column FK index is replaced by its composite): audit
log by resource type/id/occurred, sale prices by effective-from (catalog-wide
price-change period), label queue by product/created, stock-count items by
product/counted. Chosen from the R12 Product360, price-change and audit
predicates; all figures remain derived from the posted documents, movements
and price rows, never a stored snapshot.

Performance note (2026-12-31): the migration was applied and the indexes
verified present on the disposable `pharmacore_test_r12` database, and the
R12 reconciliation test runs end to end there; no representative-volume
(large pharmacy history) timing was measured, so no latency claim is made.
Catalog quality loads the bounded catalog/identifier sets and evaluates
issues in memory inside the request; re-measure with a realistic migrated
copy before relying on it at large catalog volume.

## 13. Inventory movement card, stocktake, shortages, slow-moving, valuation, losses (R13)

R13 reports (`inventory.stock-movements`, `inventory.stocktake-variances`,
`inventory.shortages`) and the improved `inventory.expiry`,
`inventory.slow-moving`, `inventory.valuation`, `inventory.losses` consume
the §8–§12 definitions unchanged; dashboard, detail, alerts, print, CSV,
XLSX and PDF read the same backend rows. Quantities are exact rationals in
one named unit and are never summed across units; an unknown
quantity/cost/value is disclosed as unknown, never zero; a masked side is
absent/null in rows, totals and exports («محجوب بالصلاحية» in export cells).

| Metric | Definition (single source) | Basis label shown |
|---|---|---|
| Movement card opening/closing | Per stock identity (product × store × unit × expiry × batch): opening = Σ balance effect of posted movements before the Africa/Cairo period; in/out by movement type (non-adjustment, non-reversal); ± adjustment net; ± reversal net (reversal is a new posted movement, never a deletion); closing = opening + in − out ± adjustment ± reversal. When the period ends today or later, closing must equal the current balance or the unexplained difference is shown. Running balance is computed chronologically (effective time, then movement id) whatever the display sort | رصيد أول الفترة + داخل − خارج ± تسوية ± عكس = آخر الفترة · الرصيد الجاري بعد الحركة |
| Non-balance returns | Posted sales/purchase returns whose disposition is not `Available` are shown with their note and excluded from running/closing balance; they are not sellable stock | مرتجع مش داخل الرصيد القابل للبيع |
| Mixed units / reference conversion | Each identity keeps its own unit. A reference-unit equivalent appears only through the product's approved packaging and is labelled review-only; the official balance stays in the identity unit | محسوب بالعبوة المعتمدة — للمراجعة فقط |
| Stocktake expected/counted | Expected = system quantity at the posting moment (`Before*`), counted = physically counted (`After*`), exact rationals in the product reference unit, per expiry/batch line (e.g. expected 2+2+2 → counted 2+2+0). Natural mixed-unit components are shown exactly as entered (3 boxes + 2 strips + 4 tablets = 19/5 reference boxes through approved packaging). Default population is posted items; superseded recounts only on explicit request | المتوقع قبل الجرد · المعدود فعليًا بكل صلاحية |
| Stocktake variance value | From the cost-movement evidence attached to the count movements only; known/partial/unknown counted separately, unknown never zero. Quantity totals aggregate reference-unit quantities across products and are labelled as such | قيمة فرق معروفة · بوحدة كل صنف المرجعية |
| Sales during count | Posted Sale movements for the same product/store between session creation and item posting. They already reduced the expected quantity, so they are disclosed separately and never added into count variance | مبيعات وقت الجرد (منفصلة عن فرق الجرد) |
| Uncounted / open session | Full-count scope products without a posted count item; open session = not Posted and not Cancelled, with age in business days and completion = counted ÷ scope | لسه ما اتجردش · جلسة مفتوحة من كذا يوم · نسبة إنجاز |
| Shortages categories | Automatic = configured minimum/target only, sellable known and below minimum (suggested to target when target > sellable, else to minimum); manual = Pending/PartiallyFulfilled requests grouped per product/store/unit, remaining = max(requested − sellable, 0); zero-without-minimum = active product with established-zero sellable and no minimum, an explicit exception with no invented threshold; unknown = minimum configured but sellable unproven. Dashboard automatic+manual counts equal this report's automatic+manual; zero-without-minimum and unknown are separate labelled categories outside that count | أقل من الحد الأدنى · طلب يدوي · صفر مثبت من غير حد أدنى · القابل للبيع غير محسوم |
| On-order / suggested after on-order | On-order remaining = ordered − reserved − received (allocations: Reserved = reserved, Posted = received, bonus included), clamped at zero, per exact unit over Open/PartiallyReceived orders (R11 definition). Suggested after on-order = max(suggested − on-order remaining, 0), so the same quantity is never suggested twice | متبقي بالطلبية · مقترح بعد خصم المتبقي بالطلبية |
| Demand / coverage | Posted sale quantity over the last 90 business days ÷ 90, only when every demand line converts through approved packaging; otherwise unknown. Coverage = (sellable + on-order remaining) ÷ demand per day when sellable is known. It is a documented average, never a forecast | متوسط بيع مرحل آخر 90 يوم (مش تنبؤ) · تغطية بالأيام |
| Expected order value | Suggested-after-on-order × last recorded supplier buy price, only with cost permission and only when the suggested unit is the reference unit (association terms carry no unit); labelled before discount/bonus. Zero only when the suggestion is fully covered by open orders; otherwise unknown, never zero | بآخر سعر شراء مسجل عند المورد (قبل الخصم/البونص) · غير محسومة |
| Expiry horizons/actions | Same expiry population/buckets as §12; default horizon 180 days everywhere including the dashboard. Action links go only to existing flows (adjustment, purchase returns, product price/label, count, consolidated order, movement card) | قربت تنتهي خلال 180 يوم · إجراءات |
| Slow-moving | Sellable positions with no posted sale line in the chosen horizon (30/60/90/180/365 days); no verified operational sale history is a separate status; legacy history never proves movement. Known cost value (cost layers of the position) and current public-price value are separate bases; unknown counted, never zero. Default order is oldest last sale first (management order), user-sortable | راكد في الفترة · بدون تاريخ بيع موثق · قيمة تكلفة معروفة / قيمة بسعر الجمهور الحالي |
| Valuation public-price value | Current active public price × remaining layer quantity, summed only where a price is proven; unknown-price layers counted. Separate basis from cost value, and never attributed to a historical as-of date (historical public value is unavailable, not today's price). Known sellable cost value is the sellable subset of known cost | قيمة بسعر الجمهور الحالي (منفصلة عن التكلفة) · غير منسوبة لتاريخ سابق |
| Losses vs count variance | Losses = posted negative adjustments with an explicit loss reason excluding `CountCorrection`, by reason, known value from cost evidence. Count corrections are summarised separately and never folded into losses | هالك معتمد حسب السبب · تصحيحات جرد منفصلة ومش هالك |

Report UX contract (§8) applies to every R13 report: server
sort/filter/pagination over the full result, default newest with a stable
tie-breaker (shortages default to their labelled management order: unknown
sellable, then zero, then oldest; slow-moving to oldest last sale),
user-changeable sort, page-size selector, full-filter totals separate from
page totals, searchable product/store/supplier/employee comboboxes plus
hidden barcode-scanner capture, presets/reset, URL and saved-view
persistence, drill-down to source documents and existing action flows, and
full filtered+sorted print/PDF/Excel/CSV with period, filters, generated
time and record count, rejecting above 10,000 records instead of
truncating. Cost/value requires `reports.cost.view` or
`purchases.financial.view`, supplier identity/code `suppliers.view`,
employee/actor identity `employees.list.view`/`reports.employee.view`;
losses and valuation keep their existing `reports.cost.view` route gate.

No new stored field or snapshot was added for R13: every figure derives
from posted movements, count items/lines, minimum/manual shortage rows,
purchase-order lines/allocations and cost layers/movements, so it stays
reconcilable and e-stock-migration compatible. Existing indexes already
cover the R13 predicates (stock movements by identity/effective, store/
product/effective and product/effective; count items by session/product/
counted and product/counted; count lines by item; minimum stock by
product/store; shortages by status/created), so no migration was needed.
Performance note (2026-12-31): the R13 reconciliation test runs end to end
on the disposable `pharmacore_test_r13` database; no representative-volume
timing was measured, so no latency claim is made. Bounded in-memory
evaluation (10,000 report rows, 50,000 opening/aggregate movements) rejects
explicitly above the cap instead of returning partial numbers.

## 14. Accounts, cashflow, expenses, salaries, shifts (R14)

R14 reports (`financial.cash-position`, `financial.cashflow`,
`financial.account-statement`, `financial.expenses-income`,
`financial.salaries`, `financial.cashier-shifts`) consume the §5/§8
definitions unchanged; dashboard, detail, alerts, print, CSV, XLSX and PDF
read the same backend rows. Every figure derives from posted account
movements on the persisted Africa/Cairo business date; a reversal is
classified by its original movement and nets against it in the period the
reversal is dated; undated movements are a separate labelled subtotal and
are never bucketed by UTC/insertion time; currencies are never summed
together; owner capital requires `cash.owner-capital.manage` and salary
amounts `employees.salary.view`, masked (null / «محجوب بالصلاحية») in rows,
totals and exports otherwise.

| Metric | Definition (single source) | Basis label shown |
|---|---|---|
| Cash position close | Per account: opening = Σ dated movements before the period; external in/out = non-reversal, non-transfer, non-owner-capital period movements by sign (before reversal); internal in/out/net = internal-transfer legs; reversals net = reversal movements except owner-capital reversals, which stay in the owner-capital column; owner capital net = contributions − withdrawals ± their reversals; closing = opening + external in − external out + internal net + reversals net + owner capital net. Current book = closing + undated net + future-dated net = Σ all movements, the owner-dashboard balance for the same accounts; by-type/current slices use the dashboard type × currency × active grouping. Negative closing/current, inactive-with-balance, undated, not-externally-reconciled and recorded count-variance are explicit exceptions | أول الفترة + داخل خارجي − خارج خارجي + صافي التحويلات + صافي العكس + صافي رأس مال المالك = آخر الفترة · الرصيد الحالي الدفتري |
| Cashflow buckets | Period movements classified once (reversal by original): sale tender, customer collections (= dashboard collections, cash received), other income, supplier refunds, deposits, sale refunds, supplier payments (cash paid), expenses excluding salaries, salaries paid (cash payout), payment fees, withdrawals, approved opening balance, adjustments net, owner capital net, internal transfers in/out/net with gross = matched moved amount; each bucket net of its reversals dated in the period. Net excluding owner capital + owner capital net = position closing − opening for the same accounts/period. Without salary permission the payout stays inside a labelled شامل المرتبات expenses bucket; without owner-capital permission net change is labelled من غير رأس مال المالك | التحصيل مش مبيعات · تسوية البيع مش إيراد · الدفعة للمورد مش مشتريات ولا مصروف · التحويلات الداخلية صافيها صفر مجمعة |
| Account statement | All accounts; running balance chronological per account over all its dated period movements whatever the row filters; opening + period in − out = closing per account (position basis); header in/out/net/reversal/transfer totals computed from exactly the filtered rows; undated filtered movements separate. Owner-capital rows/totals excluded entirely without permission, and the running balance then excludes them (labelled). The legacy financial-activity header uses the same filtered-row rule and dated-only period rows | إجماليات الترويسة من نفس الحركات المفلترة · رصيد الحساب بعد الحركة |
| Expenses / other income | Document rows by category, account and account type, employee, payee (beneficiary), recurring (linked recorded occurrence) vs one-off, draft/posted/reversed, supporting-document presence. Net = posted+reversed originals − reversed originals; period cash effect = posted movement dated in period + reversal movement dated in period (cashflow basis); drafts never touch cash. Due recurring comes only from recorded definitions/occurrences still Due on/before period end (overdue kept visible with age); expected amount unknown is disclosed, never zero. Salary documents excluded without salary permission | مسودة لسه ما أثرتش على النقدية · أثر نقدي في الفترة · مستحق متكرر من الجدول المسجل |
| Salaries | Per employee × month: prepared obligation = salary expense of that month, counted once in the operating result (§5); paid = posted salary payments against the obligation (all dates) and paid-in-period by payment date = cashflow salaries-paid bucket; remaining = obligation − paid with age from month end. Unprepared month (active employee, salary recorded, no obligation) and unknown salary (not recorded) are explicit states with null amounts, never zero and never estimated from today's setting | الاستحقاق المجهز مصروف الشهر مرة واحدة · المدفوع نقدًا في التدفق النقدي · غير مجهز / غير مسجل مش بصفر |
| Cashier shifts | Opening found, movement net of shift-linked movements, expected closing as saved at close (opening + shift movements), counted/left, variance = counted − expected (shortage/surplus/exact/unknown when no count), forgotten close = still open with business date before today, handover chain = previous counted/left vs next opening found per drawer with break difference, per-cashier patterns (shortage/surplus counts and totals, average variance, closed-without-count, forgotten, handover breaks). Counts/variances are observations; review posts no adjustment, so shifts have no accounting effect | الافتتاح الموجود · المعدود المتروك · كسر سلسلة التسليم · المراجعة ما بتعملش حركة تعديل |

Report UX contract (§8) applies to every R14 report: server
sort/filter/pagination over the full result, default newest (position and
cashflow default to their labelled management order: closing / net change),
user-changeable sort, page-size selector, full-filter totals separate from
page totals, searchable account/store/category/employee comboboxes,
presets/reset, URL and saved-view persistence, drill-down to the account
statement and source documents, and full filtered+sorted print/PDF/Excel/CSV
with period, filters, generated time and record count, rejecting above
10,000 records instead of truncating.

R14 adds indexes only (account movements by business date/account/created
and actor/business date; financial documents by employee/business date and
business date/status/kind; cashier shifts by account/opened and business
date/status; salary obligations by year/month/employee) — no new stored
field or snapshot, so every figure stays reconcilable from movements,
documents, obligations/payments and shifts and e-stock-migration
compatible. Performance note (2026-12-31): the R14 reconciliation test runs
end to end on the disposable `pharmacore_test_r14` database; no
representative-volume timing was measured, so no latency claim is made.
Bounded in-memory classification (100,000 account movements, 50,000
documents/shifts) rejects explicitly above the cap instead of returning
partial numbers.

## 15. Profitability dimensions, operating period and profit-to-cash bridge (R15)

R15 reports (`sales.profitability` upgraded, `financial.operating-result`
generalized to any period, new `financial.profit-cash-bridge`) consume the
§5/§8/§9/§14 definitions unchanged; dashboard, R9 sales detail, R14
cashflow/position, detail, print, CSV, XLSX and PDF read the same backend
rows. A different basis always carries a different Arabic label. Held
documents never enter; only posted sales/returns/cost movements and dated
posted account movements count, on the Africa/Cairo business date; a
reversal counts in its own period.

| Metric | Definition (single source) | Basis label shown |
|---|---|---|
| Profitability — event-period basis (default) | Sale lines posted in the period (gross, recorded discount = gross − line total, product net) + commercial returns whose return event is in the period (cumulative allocation of the original line net, §9) + COGS cost events effective in the period (`SaleIssue` + `HistoricalCostCorrection` − `SaleReturnRestore`, the operating-result COGS). Totals equal the operating result's product net / net COGS / gross profit and the dashboard/R9 net sales for the same period and store scope | أساس فترة الحدوث: بيع الفترة ومرتجعات وتكلفة حدثت في الفترة |
| Profitability — cohort basis | Sale lines posted in the period with **all** linked returns and cost restores to date, whenever they happened; COGS is the line effective cost snapshot (§5 `profit.cogs`). Totals equal the previous cost-of-sales/profitability report. Never mixed with the event basis in one number | أساس فترة البيع (كوhort): مرتجعات الفواتير دي حتى الآن مهما كان تاريخها |
| Dimensions | Item = product × unit (money only; quantities never summed across units); customer (walk-in is its own row); employee = recorded sale actor (unassigned its own row); store; invoice; supplier-of-cost-layer and batch/expiry split a line across its consumed cost layers by consumed-quantity share with the exact residual on the last slice, so slices sum to the line; payment method splits invoice amounts by tender allocation share of the invoice total (credit included, no allocation = «تسوية غير مسجلة»). Return/COGS events attribute to the original line's dimensions; an unlinked return is an explicit unknown row/count, never zero | حسب الصنف والوحدة · حسب العميل · حسب مورد طبقة التكلفة · حسب الموظف · حسب المخزن · حسب التشغيلة والصلاحية · حسب طريقة الدفع |
| Service income | `AdditionalChargeTotal` of posted invoices, its own line, never inside product net. Attributable to customer/employee/store/invoice/payment dimensions; for item/supplier/batch it is shown only in totals as not attributable to that dimension, never allocated by invention | إيراد الخدمات الإضافية (منفصل عن مبيعات الأصناف) |
| COGS coverage / suppression | Known COGS = verified/verified-zero cost evidence only. Coverage = product net of cost-known lines ÷ product net. Gross profit is **suppressed** (null + Arabic reason) when any scoped line cost is partial/unknown or any return commercial value or cost restore is unresolved, and margin is suppressed when product net after returns is not positive; the known part is labelled known-only, never presented as the total. Example: box 100, cost 80 ⇒ profit 20, margin 20%. Bonus receipt 10+2 for 800 ⇒ effective unit cost 800/12, COGS of the 12 sold = 800 | تكلفة معروفة · تغطية التكلفة · الربح محجوب لعدم اكتمال التكلفة |
| Operating result — any period | Day/week/custom/month from one builder: product net (event basis) + service income − net COGS − classified operating expenses − pharmacy payment fees (once, inside expenses) − salary obligation accrued to the period − known inventory losses + classified other operating income. Month = the existing monthly definition exactly. Comparison is the previous equivalent period (previous calendar month for a month, otherwise the same number of days immediately before). Incomplete cost/returns/losses/salary suppresses gross profit and/or the result with Arabic reasons; known components still show labelled | نتيجة تشغيل الفترة · الفترة السابقة المكافئة |
| Salary accrual | The prepared monthly obligation is the salary expense, counted once. For a period cutting a month, the obligation accrues by calendar days of that month inside the period (obligation ÷ days in month × days, exact residual so a full month sums to the obligation), labelled derived. Salary payout is cash only (R14), never deducted again. Unknown salary or an unprepared overlapping month suppresses the result | مرتبات مستحقة موزعة على أيام الفترة (الاستحقاق مرة واحدة) |
| Profit-to-cash bridge | Indirect: operating result − Δ customer signed balance (R10 عليه/له net, as-of) + Δ supplier signed balance (R11 علينا/لنا net) − Δ known inventory cost value (historical layer valuation; unavailable when unknown layers or no tracking baseline) + salary obligation accrued − salary paid cash + known losses added back only through the inventory change (never twice) ± fee timing difference + deposits/withdrawals/opening/adjustments/other non-operating cash facts + owner capital net = explained cash change. Actual cash change is the R14 cashflow/position EGP change for the same period; **unexplained residual = actual − explained is always shown**, never hidden or forced to zero. Every line is labelled fact / derived / unavailable. Collections, supplier payments, transfers (gross, net zero) and capex are shown as fact reference lines from R14 buckets; capex has no classification fact in the system, so it is unavailable (equipment bought as an expense stays in expenses), never invented | من نتيجة التشغيل إلى تغير النقدية · فرق غير مفسر (ظاهر دايمًا) |

Report UX contract (§8) applies to every R15 report: server
sort/filter/pagination over the full result, default newest activity with a
stable tie-breaker (profitability groups default to largest product net,
their management order, and are user-sortable), user-changeable sort,
page-size selector, full-filter totals separate from page totals,
searchable product/customer/supplier/employee/store comboboxes,
presets/reset, URL and saved-view persistence, drill-down to
invoice/lines/purchase layer and to R9/R14 source reports, and full
filtered+sorted print/PDF/Excel/CSV with period, basis, filters, generated
time and record count, rejecting above 10,000 records instead of
truncating. Cost/profit/margin/coverage requires `reports.cost.view` and is
masked (null / «محجوب بالصلاحية») in rows, totals and exports otherwise,
and cost/profit sorts are rejected without it; customer identity requires
`customers.view`, supplier identity `suppliers.view`, employee identity
`employees.list.view`/`reports.employee.view` — without the identity
permission that dimension collapses to one masked aggregate row and identity
filters are rejected; salary amounts require `employees.salary.view` and
owner capital `cash.owner-capital.manage`, masked the same way (the bridge
then reconciles to cash change excluding owner capital, labelled).

R15 adds indexes only (inventory cost movements by kind/effective time,
inventory cost layers by source document) — no new stored field or
snapshot, so every figure stays reconcilable from posted sale/return
documents, cost movements/layers, obligations/payments and account
movements and e-stock-migration compatible; legacy/unknown cost stays
unknown. Bounded in-memory fact evaluation (50,000 sale lines / return
lines / cost events per report) rejects explicitly above the cap instead
of returning partial numbers.

## 16. R16 — Employee activity, audit exceptions, data quality

| Report | Definition | Arabic basis label |
| --- | --- | --- |
| Employee/user activity (`employees.activity`) | One row per recorded actor. Linked employee only through `Employee.UserAccountId`; a user with no employee link is «حساب مستخدم غير مربوط بموظف»; a null actor is «غير مسجل / بدون موظف» — identity is never inferred, and a returns-only actor appears. Sales are R9 posted invoices by `PostedAtUtc` (gross/discount/product net from lines, service income separate, invoice total once); returns are R9 posted returns by creation time with the same cumulative commercial allocation (unknown commercial lines counted, refund separate, return of another employee's sale and return without invoice counted). Discount/override is the R9 line definition; the limit shown is the account's **current** limit (no sale-time snapshot exists) and invoices over that current limit are counted. Held sales are created-in-period with still-held/completed/cancelled states and never enter posted sales. Purchases are R11 posted by supplier invoice date with actor `PostedByUserId ?? CreatedByUserId`; held purchases are current-now and labelled as such; purchase returns are posted in period with unresolved financial status counted. Stocktake is R13 posted count items (shortage/overage/zero by exact rational, known net variance value from verified cost events only, unknown counted); adjustments exclude count corrections and losses are the R13 loss definition (adjustment, loss reason other than count correction, negative quantity, known value from verified cost, unknown counted). Price changes by effective-from, bulk batches and label queue/print by their recorded actors (item code and supplier code are never the barcode). Collections/supplier payments are R14 account movements by business date, EGP only, reversals classified by the original movement, undated and other-currency movements disclosed in totals and never bucketed by UTC or summed across currencies. Expenses/other income are R14 net documents (posted net, reversed net zero, drafts excluded, salary documents separate and never double-counted as expense). Shifts are R14 by business date (variance net/shortage/surplus, forgotten open, closed without count). Duplicate merges and denied/audit exceptions are counted with the audit definition below. With a store filter, price/label/merge/audit counts are excluded because they have no store dimension, and the basis label says so | نشاط الموظفين والمستخدمين · مربوط/غير مربوط/غير مسجل · حد الخصم الحالي |
| Audit exceptions (`audit.exceptions`) | Exception = any non-`SUCCESS` result (denied/conflict/failed/rejected/…) **or** a sensitive module/action (identity, permissions, roles, password, session, discount, override, price, salary, owner capital, duplicate merge, export, legacy/cutover, …) even when successful — one predicate shared by this report, employee activity and owner alerts. Period is the Africa/Cairo business date of `OccurredAtUtc`. Before/after is an allowlisted primitive-field summary with changed fields shown old ← new; non-allowlisted fields are counted as hidden, and secret-like keys (password/hash/token/secret/session/credential/authorization/cookie/connection/private/…) plus IP, session id, workstation and raw JSON never appear in screen or exports. Summaries by actor/action/module/result cover the full filtered result | استثناءات التدقيق · قبل/بعد ملخص مسموح فقط |
| Duplicates/data quality/migration (`quality.data`) | Duplicate candidates mirror `DuplicateCleanupService` exactly: same normalization, signals and scores (same name 50, same English name 50, scientific-name candidate 40, same identifier 100, same phone 70, same supplier company code 80, capped at 100), same 5,000 most-recently-updated seed bound per type and 25-record group cap, merged losers excluded. Blocked-legacy = customer/supplier candidate with a legacy source id on either side, or product candidate with legacy opening-stock/stock-identity provenance; other preview blockers are decided in the merge screen and the row says so. Merged rows are merges created in the period. Catalog rows and totals come from the R12 catalog-quality report itself (same numbers, drill to `/reports/catalog-quality`). Migration rows count import runs, unified refresh executions, current baseline presence/read-only verification, product mappings by status, import changes by domain/change kind (needs-review is the alert definition), catalog reference candidates by review state, legacy sales/purchase/financial evidence counts, archive tables/rows and legacy identity staging by migration status. Legacy evidence is separate historical evidence: amounts/dates/direction that are not proven stay unknown and never enter operating sales, purchases or cash; raw legacy JSON, fingerprints and backup file names are not shown | المكررات وجودة البيانات ومطابقة القديم · أدلة قديمة منفصلة ومجهولها معلن |

Owner alerts reuse the same numbers: audit exceptions/denied over the last
7 business days equal the audit report for that period, and the
migration needs-review count equals the data-quality total
(`LegacyImportChanges` where change kind is `NeedsReview`).

Report UX contract (§8) applies to every R16 report: server
sort/filter/pagination over the full result, default newest (last activity /
occurred / occurred-or-updated) with a stable tie-breaker, user-changeable
sort, page-size selector, full-filter totals separate from page totals,
searchable employee combobox and search, presets/reset, URL and saved-view
persistence, drill-down to source reports/documents, and full
filtered+sorted print/PDF/Excel/CSV with period, basis, filters, generated
time and record count, rejecting above 10,000 records instead of
truncating. Masking is backend-enforced in rows, totals, page totals,
summaries and exports: employee identity requires
`employees.list.view`/`reports.employee.view` (without it activity and audit
collapse to one masked aggregate and identity filters/search/sort are
rejected), purchase/stocktake/loss money requires `reports.cost.view`
(purchase value also `purchases.financial.view`), collections/payments/
expenses/shift money and return refund require `reports.financial.view` +
`cash.summary.view`, salary money requires `employees.salary.view`,
customer/supplier/product identity in data quality requires
`customers.view`/`suppliers.view`/`products.catalog.view`, and migration
rows/totals require `reports.migration.view`. Masked is null /
«محجوب بالصلاحية», never a hidden zero; unknown stays explicit.

R16 adds indexes only (security audit by result/module+action/actor with
occurred time, duplicate merges by created time/actor, legacy import
changes by domain/change kind with created time) — no new stored field,
snapshot or aggregate, so every figure stays reconcilable from the original
documents, movements, audit events and legacy evidence and
e-stock-migration compatible. Bounded in-memory fact evaluation (50,000
facts per source) rejects explicitly above the cap instead of returning
partial numbers. No representative-volume latency was measured for R16, so
no performance claim is made.

## 17. R17 acceptance — parity, sensitive export, reconciliation

- Registry = frontend route = backend controller = role grants = export
  formats for all 47 reports (`04_REPORT_CATALOG.md`, enforced by
  `ReportsR17ParityTests`). Every report outputs CSV, XLSX, PDF and print of
  the full filtered+sorted result; reports whose CSV is the single export
  definition build PDF from those exact rows, so PDF cannot drift.
- Sensitive export: all reports except sales analysis, stock availability,
  catalog quality and price changes require `reports.export.sensitive` in
  addition to `reports.export.standard` for any output (menu hidden in UI,
  enforced in controller). FINANCE and AUDITOR hold it and can open their
  reports; MANAGER does not; AUDITOR cannot open owner-capital or salaries.
- Cross-report reconciliation (`ReportsR17ReconciliationTests`, one fixture,
  one Africa/Cairo period): dashboard = sales detail/analysis, returns,
  payment mix (split tender once), held (unknown ≠ zero), customer/supplier
  balances = aging = dashboard directions, statement opening+effect=closing,
  collections net of reversals, purchases posted-only, expiry buckets,
  shortages totals, cash position identity with internal net zero and
  currencies never summed, cashflow collections, profitability/operating/
  employee sales basis with unknown COGS explicit, and export totals.
- Saved views store filters+columns for every report at its current
  definition version; default-column preferences cover all 47 reports.
- Generated-at metadata in print/PDF/XLSX is Africa/Cairo pharmacy time;
  persisted instants remain UTC.
- Performance evidence (2026-12-31, disposable synthetic PostgreSQL only,
  service-level calls, 3 runs each): 20,000 posted sales / 40,000 sale lines /
  20,000 account movements / 2,000 stock balances over 30 days. Warm owner
  dashboard 182–317 ms (first cold call ≈5.1 s incl. JIT/first-query),
  sales-detail page 276–450 ms, expiry 22–142 ms, cash position 98–182 ms,
  profitability 851–952 ms, employee activity 261–478 ms. A 30-day sales
  export (20,000 rows) is rejected by the 10,000 cap in ≈0.3 s; a 7-day
  export (4,668 invoices, 1.41 MB CSV) measured ≈7.9 s before the fix and
  1.13–1.28 s after internal export paging was raised to 1,000 rows
  (public page-size cap stays 100; `PageRequest.ForReportExport`). No new
  index was added: existing R8–R16 reporting indexes covered the measured
  queries, and the measured bottleneck was repeated totals recomputation
  per 100-row export page, not index absence. These are synthetic-volume
  measurements only, not a production latency claim.
