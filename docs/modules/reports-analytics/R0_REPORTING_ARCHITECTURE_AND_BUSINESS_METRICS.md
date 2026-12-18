# PharmaCore Reporting Architecture & Business Metrics — R0

**Status:** Approved implementation specification  
**Version:** R0.1  
**Owner:** Reports & Analytics, with business facts owned by each source module  
**Scope:** One pharmacy installation, one PostgreSQL database, current modular monolith  
**Business timezone:** `Africa/Cairo`, resolved by `IPharmacyCalendar`  
**Evidence date:** 2026-12-16  

This document is the implementation contract for the reporting roadmap. The current `/reports` dashboard is an initial read-only slice, not the finished reporting product. Stable metric formulas live in [03_METRIC_DICTIONARY.md](03_METRIC_DICTIONARY.md). Verified legacy source populations and their limits live in [01_LEGACY_REPORTING_EVIDENCE.md](01_LEGACY_REPORTING_EVIDENCE.md).

## 1. Product decisions

1. Reports is a read-only application capability over facts owned by Sales, Customers, SuppliersPurchases, Inventory, ProductsCatalog, CashFinancial, Employees, Identity, and LegacyImport. It never posts or repairs business facts.
2. The source of truth remains the single PostgreSQL database. There is no warehouse, reporting database, broker, external BI service, or speculative materialized-view layer in R0.
3. Reports use a **static, typed report registry** and explicit report-family queries. A user can choose only declared dimensions, filters, metrics, and sort keys. No user-provided SQL, expression language, or generic query builder is allowed.
4. Every report declares its grain, date basis, metric IDs, permissions, row scope, provenance, and reconciliation method. The same metric definition is reused by dashboard, report, entity workspace, export, and print.
5. Modern posted facts, historical source evidence, and reviewed continuity remain separate populations. A historical count or raw source amount is never silently promoted to posted sales, revenue, balance, cost, or profit.
6. A date filter is a pharmacy **business date**, not a UTC date. The API accepts inclusive `from` and `to` dates and converts each boundary with `IPharmacyCalendar`; timestamps are returned with their source and timezone metadata.
7. Money and pharmacy quantities remain exact strings at HTTP/UI boundaries and decimal/rational values in PostgreSQL. The browser never sums financial values or mixes packaging units.
8. Summary totals describe the complete filtered result, separately from the current page. Paging, grouping, export, and print use the same filters and authorized scope.
9. Costing must be implemented before cost, COGS, or profitability reports. Recommended policy is receipt-layer acquisition costing linked to the physical receipt/stock identity; unresolved legacy opening cost stays unavailable.
10. A report is discoverable only if the user has its required effective permissions. Export and drill-down add permissions; they never substitute for the permission required to read the underlying data.

## 2. Verified implementation and data baseline

### 2.1 Current Reports slice and R1 delivery status

The original dashboard and bounded summary endpoints remain available. The current R1 slice adds a permission-filtered three-report catalog and center; Arabic shared filters; paged sales and stock reports; separate historical sales evidence; full-filter totals; sales day/week/month trend data and prior-period comparison; user-owned favorites, recents, and version/permission-validated saved views with column visibility; CSV and genuine RTL XLSX exports; export audit events; and a branded browser print view. Sales, stock, and history use bounded projections and repeatable-read snapshots. Sensitive customer identities are redacted from sales results unless `customers.view` is present; customer filters/options require that permission. Store-bearing report routes require `inventory.stores.view`.

This is a delivered reporting foundation, not a declaration that all R1 acceptance is complete. The catalog advertises only the three implemented reports. Per-user default columns outside named saved views are implemented and permission-validated. Remaining R1 gaps include expandable grouped result tables and group subtotals, full-result browser print (print explicitly identifies the displayed page and CSV/XLSX exports the complete filtered result up to 10,000 rows), direct report API forbidden regression coverage for every endpoint, concurrent report load while POS/inventory mutations run, and module-owned typed source read interfaces. Historical source rows with missing dates remain visibly labeled as source insertion time, never sale time. Do not add unfinished reports to the catalog.

The current bounded queries still project owning-module entities through `PharmaCoreDbContext`; this preserves read-only behavior but does not yet complete the planned incremental migration to typed source-domain readers. Do not disrupt owner-module write services while closing that boundary.

### 2.2 Read-only database evidence

The application Development connection was opened in a PostgreSQL `REPEATABLE READ`, `READ ONLY` transaction. The script asserted `current_database() = pharmacore_dev` and `default_transaction_read_only = on` before reading. No row was written or changed.

| Current target population | Count / observed state |
|---|---:|
| Catalog products | 33,551 (26,153 Active; 7,398 Draft) |
| Approved product packaging definitions | 26,153 |
| Superseded packaging definitions | 26,150 |
| Active product sale-price rows | 36,360 |
| Product identifiers | 86,743 total (31 collision, 30,065 rejected, 56,647 unreviewed) |
| Customers | 25 (11 active, 14 inactive and lifecycle review required) |
| Suppliers | 161 (6 Active, 155 Blocked) |
| Supplier/product associations | 6,092 |
| Stores | 2, exactly 1 primary |
| Legacy opening-stock source evidence | 9,692 snapshots: 9,691 Matched and linked; 1 Discrepant and unlinked |
| Current stock identities / balances | 9,691 / 9,691 (3,385 Available; 6,306 EstablishedZero) |
| Current stock positions without expiry | 240 |
| Modern sale documents/lines and sales returns/lines | 0 / 0; 0 / 0 |
| Modern purchase documents/lines, receipts/lines and purchase returns | 0 / 0; 0 / 0; 0 |
| Modern stock movements | 0 |
| Financial accounts / account movements | 1 / 0 |
| Customer receivables / supplier payables | 0 / 0 |
| Imported historical sales headers/lines | 25,839 / 41,135 |
| Imported historical purchase/return headers and lines | 814 / 13,616 |
| Historical financial evidence/links | 26,904 / 29,114 |

Historical header composition is 24,656 `Sales_header` + 1,183 `Back_sales_header`; lines are 39,747 + 1,388. Purchase evidence is 811 purchase + 3 purchase-return headers and 13,555 + 61 lines. All 25,839 historical sale/return headers remain `HistoricalUnposted`; all 41,135 sale lines are `HistoricalEvidenceOnly`; all 13,616 purchase lines have unknown purchase units. Every one of the 26,904 financial evidence rows is `NeedsReview`. Financial evidence source counts are 25,866 Gedo_Financial, 911 party-history rows, 114 account-tree candidates, 5 cash-location candidates, 2 bank candidates, and 6 reason labels.

These counts describe the local database on the evidence date only; they are not report targets or guarantees for a later refresh. The operational data being empty is a verified current state, not a reason to fabricate test activity or to call legacy evidence an operational posting.

### 2.3 Verified source contracts and current gaps

| Domain | Verified persisted facts | Reporting limit or required contract |
|---|---|---|
| Sales | Posted document, business store, optional Customer, actor account, exact line quantity and applied unit price/line total snapshots, unit and packaging version, payment allocations, inventory movement, return-to-original-line link, return disposition, refund/no-refund evidence. | No discount or price-override amount/reason; no invoice discount field; date is `PostedAtUtc`, return timestamp is `CreatedAtUtc`. Return commercial value can be derived only from the original sale line and returned exact quantity; actual refund is a separate financial amount. Sale lines now snapshot Inventory's known/partial/unknown receipt-layer cost status and amount, but complete historical cost coverage is not established. |
| Purchases | Draft/review/approved/receiving/posted document states; supplier/store/date; line quantity, unit cost, line total, bonus quantity, expiry and batch; individual receipt quantities and inventory movement; returns link to original receipt line; payable and payment allocations. | New documents can record aggregate discount and additional acquisition charges, allocated proportionally to purchase lines. No tax contract. Actual bonus is captured per new receipt; old receipts without bonus evidence remain cost-unknown. Payable is posted after full receipt; final receipt can include a payment and later partial payments are separate. |
| Inventory | Store/product/unit/expiry/batch stock identity, current exact balance, posted immutable quantity movements, receipt/sale/return/adjustment/transfer provenance, count sessions and reconciliation; receipt-layer cost projections and append-only valuation evidence. | Stock positions are not a historical daily balance ledger. Legacy snapshot buy/sell/tax strings remain evidence, not a verified valuation basis. Unknown opening cost and incomplete layer coverage must remain visible. Expired/quarantined availability comes from Inventory-owned eligibility queries, not a Reports reimplementation. |
| ProductsCatalog | Lifecycle, identifiers and ambiguity state, typed sale-price history with effective dates, approved packaging versions/levels and rational conversion factors. | Company/group/description values are legacy candidate IDs/names on products, not normalized operational manufacturer/category foreign keys. Do not report normalized manufacturer/category until approved references are modeled and linked. |
| Customers | Customer identity, activity, credit eligibility/limit; current receivables and original/outstanding values; customer collections allocate to receivables; adjustments are preserved. | No customer due date or payment terms. `CreatedAtUtc` supports “days outstanding since posting,” not “overdue.” Anonymous sale has `CustomerId = null` and is its own segment. |
| SuppliersPurchases / suppliers | Supplier lifecycle, stable source identity, product association, last-buy evidence, purchases/receipts/returns, payable business date, payment/refund/return-credit allocations. | No supplier contractual due date. `BusinessDate` allows age since invoice, not overdue status. Supplier-product raw legacy discount/price evidence is not an approved current quote. |
| CashFinancial | Signed immutable account movements, account/store/type, movement kind, source document, actor, collections/payments allocations, current receivable/payable, opening-balance review and cash count reconciliation. | No validated legacy financial direction; no formal chart-of-account/P&L model. Opening effective date is on the opening request, while movement timestamp is approval/post time. Statements must use the effective date evidence for the opening row. |
| Employees / Identity | Employee identity, optional unique `UserAccountId`, employment status evidence, current actor user ID on operational documents, permissioned display name. | Do not equate user account with an Employee unless the link exists. Legacy actor attribution is historical evidence and never grants permission. |
| LegacyImport | Immutable, versioned source evidence with source lineage/table/ID/fingerprint, source row links, review status, refresh executions. | `insert_date` is source insertion chronology, not a sale or posting date. Unclassified financial codes, purchase units, and return ambiguities remain unavailable as business metrics. |

## 3. Business-question coverage

`NOW` means answerable from current approved target facts or direct source evidence with the displayed label. `R#` means the roadmap phase that adds the missing reliable contract. `BLOCKED` means no numeric answer is allowed until evidence or an owner policy exists.

| Business area | Questions covered | Current answerability and planned report |
|---|---|---|
| Sales | What was posted, when, by store, cashier, customer, product and payment method? What changed vs the prior period? Which invoices or returns explain it? | Posted totals, invoice/line counts and time trends are `NOW`; dimensions and invoice drill-down R2; discount/override and sale-time cost `BLOCKED` pending facts. Historical source counts are separate `NOW` evidence, historical sale value/date claims are `BLOCKED`. |
| Customers | Who buys often, what they buy, what they owe, what was collected, and how balances changed? | Customer-linked modern activity R2; current receivables and allocation-backed statements R2; age since posting is derivable; overdue/credit-term analysis R2 after due-date policy. Anonymous walk-ins stay separate. |
| Suppliers | Who supplies what, how prices change, what is owed, paid, credited, or due? | Current data contracts support R3; current target suppliers are mostly blocked and there are no posted purchase docs/payables in the baseline. Supplier due dates/terms need a policy. |
| Purchasing | What was invoiced, received, returned, paid, left to receive, and at what acquisition cost? | Document/receipt lifecycle R3, with invoice and receipt grain separated; cost/bonus/discount allocation requires capture changes before R5. No total is multiplied by receipt count. |
| Inventory | What is available by product/store/batch/unit/expiry? What is expired, near expiry, short, excess, or not moving? | Current position and expiry R4 via Inventory read facts; no current as-of history; low-stock/reorder and days cover need per-product/store policy; movement history exists only from baseline onward. |
| Product/catalog | Which active products have missing identifiers, price, packaging, or mappings? How does each product sell, cost, and stock? | Catalog and sale-price facts NOW; Product 360 R4; company/category dimensions require normalized reference links; profitability waits for costing. |
| Finance | What is in each account, what moved in/out, what is owed/collected/paid, and what does not reconcile? | Modern signed ledger and counterparty balances R5; current baseline has no modern movements or party balances. Legacy rows remain review evidence. No formal revenue/profit or statutory statements. |
| Employees/operations | What activity was performed, by whom, and which exceptions need action? | Modern user-attributed counts after R2/R6; employee identity only through verified account link; sensitive details require employee permissions. Operational exception rows come from owning module review states. |

## 4. Implementation-ready report catalog

The 23 initial definitions below are the first release slice, not a ceiling. Add related questions as dimensions, comparisons, and drilldowns in these families: sales/demand, customers, suppliers/purchasing, stock risk/capital, products/references, cash/financial operations, employees, and migration quality. Do not multiply pages for each entity when a supported dimension or Entity 360 entry point can reuse the same definition.

All catalog reports use the shared workspace contract in section 9. “Default filters” are always applied unless stated; “dimensions” are only the choices declared for that report. All list-style reports are server-paged and have filtered-result totals distinct from current-page totals.

### 4.1 Management

#### `DASH-001` — لوحة متابعة الصيدلية / Pharmacy Operations Dashboard
- **Owner/purpose/users:** Reports; owner and authorized manager. Identify today’s trade, cash/inventory exceptions, and actions needing attention.
- **Questions/decisions:** What was posted in this business period? What is different from the previous equal period? Are stock, expiry, purchase, cash, or reconciliation exceptions growing?
- **Grain/sources:** One summary per selected period plus daily trend points and separate exception counts. Sales, Sales returns, Inventory read contract, Purchases, CashFinancial, LegacyImport.
- **Dimensions/filters/grouping:** Business date range, store where permitted, day/week/month bucket; comparison is immediately preceding equal number of business days. No grouping of unrelated balances into one chart.
- **Metrics/default columns:** Posted invoice count/value, comparison, line count, separate returns/receipts, position counts, expiry exceptions, open receivable/payable, account balance, pending approvals, unresolved data coverage only when each permission is present.
- **Drill-down/visual/export:** Sales trend line; compact exception list; links to report IDs and owner-module reviews. Print summary. No default export of sensitive values.
- **Permission/eligibility:** `reports.operational.view`; each financial, employee, migration, customer, or supplier element additionally requires its domain/report permission. Respect store scope; fail closed if scope cannot be enforced.
- **Unavailable/acceptance/dependencies:** Show “غير متاح” with reason, never zero, when contract is missing. Dashboard totals reconcile to the report with same filters. R1 then R6.

### 4.2 Sales and customers

#### `SALE-001` — تحليل المبيعات / Sales Analysis
- **Purpose/users:** Compare commercial activity and reveal trends for owner/manager.
- **Questions/decisions:** Which days/hours/stores/products/customers/users contribute posted activity? How do counts and commercial value compare?
- **Grain/sources:** Posted sale document or sale line, with grouping performed in PostgreSQL; `SaleDocument.PostedAtUtc` converted to business date. `SaleDocument.Total` is the persisted commercial invoice amount.
- **Dimensions/filters/grouping:** Date, store, customer including a distinct anonymous walk-in bucket, actor/user, product, approved manufacturer/category after R4 reference mapping, payment method. Group by exactly one supported dimension at a time or a declared period + one dimension. Search, status fixed to Posted.
- **Metrics/default columns:** Invoice count, line count, commercial value, average invoice value, tender allocation totals/count by method, distinct baskets. Do not call total revenue or cash collected. No mixed-unit quantity sum.
- **Sort/drill/compare:** Value/count/date; previous equal period; drill to authorized invoice and product/customer details while preserving filters.
- **Visual/export:** Daily/weekly/monthly line chart or one grouped bar when useful; table is authoritative. CSV/XLSX and print share permission, filters, totals, business timezone and row ceiling.
- **Permission/eligibility:** `reports.operational.view` plus Sales read (`sales.receipt.reprint`) for invoice detail; customer, employee, store, cost dimensions need their respective permissions.
- **Limits/acceptance/dependency:** Exclude failed/conflict/cancelled docs and all historical evidence. Header total equals sum persisted line totals by invoice. R2.

#### `SALE-002` — تفاصيل فواتير البيع / Sales Invoice Detail
- **Purpose/users:** Trace a summary amount to the exact invoice and basket.
- **Grain/sources:** One row per posted invoice by business posting date; expandable detail at sale-line grain. Sale documents, lines, payment allocations, customer, stock movement link.
- **Dimensions/filters/grouping:** Date, invoice number, store, registered customer, cashier, product, payment method. No grouping beyond invoice; server search and paging.
- **Metrics/columns:** Number, business timestamp, customer/walk-in, cashier, line count, exact total, tender splits, refund state as separate related activity. Line view shows product/unit/quantity, applied unit price and line amount snapshots.
- **Sort/drill/compare:** Date/number/value; open Sales detail and linked returns; retain filter context on back navigation.
- **Visual/export:** Dense table and printable invoice list; export only authorized columns.
- **Permission/acceptance/dependency:** `reports.operational.view` + `sales.receipt.reprint`; fields sensitive to customer contact require `customers.contact.view`. Totals match Sales invoice search exactly. R2.

#### `SALE-003` — تحليل مرتجعات البيع / Sales Returns Analysis
- **Purpose/users:** Understand returned goods and refund handling.
- **Grain/sources:** One posted return document; child return-line grain. Sales return, original sale line, stock disposition/movement, CashFinancial refund movement.
- **Dimensions/filters/grouping:** Return business timestamp, store from original sale, original customer/walk-in, return actor, original product, disposition, refund/no-refund, reason (exact stored text only).
- **Metrics/columns:** Return count, returned commercial value derived as original sale-line unit price × exact returned quantity when exactly representable, actual refund amount from posted financial movement, returned quantity within the original unit, disposition counts. Never equate refund to returned commercial value.
- **Date/comparison:** Return activity by return posting timestamp; cohort return rate groups returns by original sale date and includes only returns posted by report `asOf`.
- **Drill/export/permission:** Original sale/line, stock movement, financial movement; `reports.operational.view` + Sales read; actual refund requires `reports.financial.view`.
- **Acceptance/dependency:** Reconcile return lines to original links; repeated partial returns count once per posted line and cannot exceed returned eligibility. If commercial value cannot be represented to approved precision, expose the amount unavailable and retain the exact quantity evidence. R2 and R5 for financial value.

#### `CUST-001` — تحليل العملاء / Customer Sales Analysis
- **Purpose/users:** Identify registered customer activity and retention; owner/manager/customer service.
- **Grain/sources:** Customer and customer-linked posted sale documents; Sales and Customers read facts.
- **Dimensions/filters/grouping:** Date, customer lifecycle, store, product/manufacturer/category when verified, purchase frequency cohort. Anonymous walk-ins are a separate, non-customer segment and never a fake customer.
- **Metrics/columns:** Invoices, commercial sales value, average invoice, last purchase date, days since last purchase, distinct product count, purchases in period; returns/discounts only when supported.
- **Drill/compare/visual:** Customer 360, invoice history and purchased products; period-over-period; optional Pareto only with visible cumulative basis.
- **Permission:** `reports.operational.view` + `customers.view`; financial balance requires `reports.financial.view` and `customers.financial.view`; contact columns additionally require `customers.contact.view`.
- **Acceptance/dependency:** Customer-linked totals plus explicit anonymous subtotal equal all scoped posted sales. No contact details in ordinary exports. R2.

#### `CUST-002` — كشف حساب العميل / Customer Statement & Receivables
- **Purpose/users:** Reconcile a customer’s opening amount, invoices, collections, adjustments, and closing due.
- **Grain/sources:** Ordered customer subledger entries and an as-of current balance; CustomerReceivable, sale, collection allocations, adjustments, approved opening balance.
- **Dimensions/filters:** Customer required, business date/as-of date, store if document-linked, entry kind, settled/open state. A missing due date is not assumed.
- **Metrics/columns:** Opening balance at start, debit/credit movement, allocation, adjustment, closing outstanding, amount paid, credit-limit utilization only if eligible and limit > 0. “Days outstanding since posting” may be shown; no overdue badge until due-date policy exists.
- **Drill/visual/export:** Source invoice/collection/adjustment/opening evidence; running balance; print and authorized sensitive export.
- **Permission:** `reports.financial.view` + `customers.financial.view`; collection detail also requires CashFinancial access.
- **Acceptance/dependency:** Opening + movements = closing to exact EGP precision; allocation sums equal collection; same customer statement equals customer detail/current receivable. R3/R5.

### 4.3 Suppliers and purchasing

#### `SUP-001` — تحليل شركات التوزيع / Supplier Performance
- **Purpose/users:** Compare actual supplier availability, prices, delivery and purchase activity.
- **Grain/sources:** Supplier-product and posted purchase invoice/receipt facts.
- **Dimensions/filters:** Date, supplier, product, store, verified manufacturer/category, lifecycle, invoice/receipt status.
- **Metrics/columns:** Purchase invoice count/value counted once per invoice; received quantity by approved unit; receipt completion time and completeness; supplier-product coverage; last verified acquisition quote. No raw imported `LastBuyPrice` presented as approved modern quote.
- **Drill/compare/visual/export:** Supplier 360, invoice and receipt, product price comparison; ranked table and trend only if enough dated comparable facts.
- **Permission/limits:** `reports.operational.view` + `purchases.view`/`suppliers.view`; cost/discount adds `purchases.financial.view` and `reports.financial.view`.
- **Acceptance/dependency:** Invoice and receipts are separate grains; no purchase total repeated by partial receipt. R3/R4.

#### `SUP-002` — كشف حساب المورد / Supplier Statement & Payables
- **Purpose/users:** Explain amount due, payments, credits, reversals, and account balance to finance/owner.
- **Grain/sources:** Supplier payable line and linked movement/allocation or opening balance; CashFinancial, Purchases.
- **Dimensions/filters:** Supplier, business date, document, entry kind, open/settled; due-date filter only after terms exist.
- **Metrics/columns:** Original amount, payment allocations, return credits, refunds, reversals, opening amount, positive payable, supplier credit, net due; age since invoice `BusinessDate` only, not overdue.
- **Drill/export/permission:** Purchase invoice/receipt, return, payment movement and verified legacy evidence; `reports.financial.view` + `purchases.financial.view`.
- **Acceptance/dependency:** Opening + payable creations − payments − return credits + reversals = current net payable; no legacy raw amount enters. R5.

#### `PUR-001` — تحليل الشراء والاستلام / Purchases & Receiving
- **Purpose/users:** Compare committed invoice value with what actually entered stock and remains to receive.
- **Grain/sources:** Invoice grain for commercial totals; receipt-line grain for received quantities; Purchases and Inventory movement linkage.
- **Dimensions/filters:** Invoice/receipt business date, supplier, product, store, employee, status, partial/full receipt.
- **Metrics/columns:** Invoice count/subtotal/discount/charges/tax/grand total from persisted fields; ordered/received/returned/remaining quantities by exact unit; receipt count/date; paid/remaining payable from allocation-backed finance facts.
- **Rules:** Never multiply invoice grand total by receipt count. No cross-unit sum; partial receipts only report received cost if receipt-level snapshot exists.
- **Drill/export/permission:** Invoice, individual receipts and stock movements; `purchases.view`; payments/amount detail add `reports.financial.view` and `purchases.financial.view`.
- **Acceptance/dependency:** Ordered − returned − received-open? Show separate remaining-to-receive as ordered minus cumulative accepted receipts; returns are a separate measure. Reconcile every row to source document/receipt lines. R3.

#### `PUR-002` — مقارنة أسعار الشراء / Purchase Price & Supplier Comparison
- **Purpose/users:** Find a supplier and compare recent comparable acquisition cost before creating a purchase.
- **Grain/sources:** Product × supplier × purchase unit × dated quote/received purchase line; modern PurchaseLine and approved supplier association.
- **Dimensions/filters:** Product, supplier, approved packaging/unit version, store, receipt date range.
- **Metrics/columns:** Quoted unit cost, net acquisition cost after explicit discounts/charges/bonus allocation, paid quantity, bonus quantity, effective cost per approved reference unit, latest/lowest/median only across comparable unit and policy.
- **Visual/drill/export:** Comparable quote table and unit-price trend; open purchase invoice/supplier association.
- **Permission/acceptance/dependency:** `reports.financial.view` + `purchases.financial.view` + supplier/product view. Do not compare incompatible units or source legacy price strings. Requires bonus per receipt and explicit discount/charge/tax data. R3 then R5.

#### `PUR-003` — تحليل مرتجعات المشتريات / Purchase Returns & Supplier Credits
- **Purpose/users:** Explain returned quantities, stock movement, and supplier credit/refund status.
- **Grain/sources:** Posted purchase-return line linked to original receipt line, payable adjustment and any refund movement.
- **Dimensions/filters:** Return date, supplier, original invoice, product, store, actor, stock disposition, financial status.
- **Metrics/columns:** Return count/value, quantity by unit, supplier credit amount, refund received, unresolved financial status. Distinguish stock return value from financial credit/refund.
- **Drill/export/permission:** Original purchase/receipt/line, stock movement, supplier statement; require purchase and finance permissions for each value.
- **Acceptance/dependency:** Return quantity ≤ posted received quantity less prior returns; original receipt pair reconciles. R3/R5.

### 4.4 Inventory and products

#### `INV-001` — أرصدة المخزون / Stock Availability by Store, Unit & Batch
- **Purpose/users:** Find what is physically available and where.
- **Grain/sources:** One product × store × stock identity × unit × expiry/batch position; Inventory read contract and product names.
- **Dimensions/filters:** Store, product, identifier, unit, batch status, expiry state, current balance state; stable search/paging.
- **Metrics/columns:** Exact on-hand and sellable available quantity kept in its stored unit; separate expired, quarantined, unknown, zero, and unestablished states; no all-unit sum.
- **Drill/export:** Inventory product detail/stock card/expiry review; export same permission and row ceiling.
- **Permission/acceptance:** `inventory.stock.view` + `reports.operational.view`, store scope required. Reconcile row-for-row with Inventory stock query and POS eligibility where applicable. R4.

#### `INV-002` — الصلاحية والتشغيلات / Expiry & Batch Risk
- **Purpose/users:** Prioritize expiry actions and isolate missing or uncertain expiry evidence.
- **Grain/sources:** Stock identity/batch plus its current position; Inventory owns sellability and expiry buckets.
- **Filters/dimensions:** As-of business date, horizon (default 90 days, configurable report filter), store, product, expiry status, batch state.
- **Metrics/columns:** Position count; quantity by a single selected unit; expired / within horizon / no expiry / unknown expiry. The default 90-day horizon is a report default, not a product-life assumption.
- **Drill/export/permission:** Exact stock identity to expiry page and stock movements; `inventory.stock.view` + `reports.operational.view`.
- **Acceptance/dependency:** As-of day uses pharmacy calendar; missing expiry is its own bucket; counts match Inventory's expiry workflow. R4.

#### `INV-003` — النواقص والتغطية / Reorder & Stock Coverage
- **Purpose/users:** Suggest what and how much to order without arbitrary global limits.
- **Grain/sources:** Product × store × approved reference unit, sales demand and current sellable stock plus expected receipts.
- **Filters/dimensions:** Store, product/category/manufacturer, policy date window, supplier availability; demand lookback and lead time.
- **Metrics/formula:** Average daily demand = eligible normalized net sold quantity / active calendar days. Days cover = sellable reference-unit stock / average daily demand. Reorder point = lead-time demand + approved safety stock. Suggested order = max(0, target stock − sellable stock − confirmed not-yet-received units). Preserve exact rational quantities.
- **Policy/dependencies:** Requires versioned per-product/store reorder settings (unit, lead time, safety stock/target) and approved packaging conversion. No hard-coded “low stock” count. Exclude expired/quarantined/unknown-unit stock. R4 after Inventory policy and Sales quantities.
- **Permission/acceptance:** Inventory read/manage plus Sales reporting. Verify calculation using test data with exact units, returns and open receipts.

#### `INV-004` — كارت الصنف وحركات المخزون / Stock Card, Counts & Reconciliation
- **Purpose/users:** Explain an inventory balance and detect adjustments, transfer variance, shrinkage, or count differences.
- **Grain/sources:** One immutable stock movement or count variance, scoped to one stock identity; Inventory movements, receipts, returns, sale lines.
- **Filters/dimensions:** Product/store/identity/batch/unit, effective business date, movement type/state, actor/source document.
- **Metrics/columns:** Opening balance only where a verified baseline exists; signed exact movement quantity in one unit; closing quantity derived from posted movements only if baseline completeness is verified; count expected/counted/variance; transfers paired and net to zero at pharmacy total.
- **Historical eligibility:** Legacy snapshot is a current opening snapshot, not an as-of history. Do not replay legacy purchases/sales or manufacture pre-baseline movement rows.
- **Permission/acceptance:** `inventory.history.view` and `inventory.count.view` as applicable. Sum of opening baseline + posted movements = current balance; reconciliation anomalies link to Inventory decisions. R4.

#### `PROD-001` — مراجعة دليل الأصناف والأسعار / Product Catalog Quality
- **Purpose/users:** Find catalog gaps that prevent safe search, sale, purchase or reporting.
- **Grain/sources:** Product, identifier, packaging definition, price and supplier association.
- **Dimensions/filters:** Lifecycle, missing Arabic name/identifier/approved packaging/current price, collision/review state, supplier availability, verified manufacturer/category.
- **Metrics/columns:** Active/draft/retired counts; unique vs ambiguous identifiers; products with current effective price by unit; approved packaging coverage; reference-mapping coverage. Product references remain candidate evidence until normalized.
- **Drill/export:** Existing product, identifier, packaging, supplier-association review pages.
- **Permission/acceptance:** `products.catalog.view`; sensitive source evidence additionally `legacy.staging.view`. Reconcile to owner-module product readiness endpoint. R4.

#### `PROD-002` — تحليل الصنف 360° / Product 360°
- **Purpose/users:** Single product workspace combining pricing, sales, purchasing, stock, expiry and identifiers.
- **Grain/sources:** Selected product summary with independent subpanels by documented grain: sale line, purchase line/receipt, stock identity, price version, supplier association.
- **Filters/dimensions:** Product fixed; date, store, supplier, unit, batch/expiry.
- **Metrics/columns:** Current approved price per unit, effective price history, comparable acquisition price, sales invoice/value and exact unit quantities, current stock per identity, returns, identifier/review gaps. Profit only when full cost coverage is available.
- **Drill/export:** Reuse product detail and owner pages; preserve report date/unit/store on return navigation.
- **Permission/acceptance:** Compose ProductsCatalog/Sales/Inventory/Purchases read permissions; never disclose cost without financial permission. No fan-out join that multiplies a sale by stock lots. R4.

### 4.5 Finance and profitability

#### `FIN-001` — حركة الحساب المالي / Account Movements & Balance
- **Purpose/users:** Explain an account’s book balance by signed posted movements.
- **Grain/sources:** Account movement; CashFinancial.
- **Filters/dimensions:** Account, store scope, movement type, source module/document, actor, business date, external reconciliation status.
- **Metrics/columns:** Opening book balance, signed inflow/outflow by movement type, reversals, transfer legs, closing balance; exact amount/currency; account active state visible.
- **Rules:** Transfers are shown as paired internal movements and excluded from consolidated external cash inflow/outflow. A movement’s sign is authoritative; type labels do not replace sign. Include non-zero inactive accounts in total position while displaying them separately.
- **Drill/export/permission:** Financial movement/source document; `reports.financial.view` + `cash.balances.view`; sensitive exports require `reports.export.sensitive` in addition to data permission.
- **Acceptance/dependency:** Sum of signed immutable movements plus approved opening movements equals account balance; paired transfer sum is zero. R5.

#### `FIN-002` — التدفق النقدي والمطابقة / Cash Flow & Reconciliation
- **Purpose/users:** Understand external cash movement, not sales revenue or profit; identify drawer differences.
- **Grain/sources:** Signed account movement by business date and account, with reconciliation records; CashFinancial.
- **Dimensions/filters:** Date, account/store, movement kind, external/internal, reconciliation status.
- **Metrics:** External receipts by sale tender/collection/other income/supplier refund/deposit, and external payments by sale refund/supplier payment/expense/withdrawal. Classify a `Reversal` by its linked original movement and apply its signed compensating effect in the opposite flow direction; reversals of internal transfers stay internal. Show unresolved `Adjustment` separately until its reason and external classification are approved. Net external cash movement; transfer amount separately; book vs counted balance and variance.
- **Visual/export:** Inflow/outflow trend with account reconciliation table; row drill to financial source document; print/export sensitive.
- **Permission/acceptance:** `reports.financial.view` + `cash.reconcile` for counted values. Never label cashflow as revenue or P&L. Reconcile to movement ledger and cash reconciliation records. R5.

#### `FIN-003` — كشف حساب الموردين والعملاء / Counterparty Balances & Opening Review
- **Purpose/users:** Review verified customer/supplier opening evidence, current balances and unresolved financial evidence.
- **Grain/sources:** Counterparty ledger line / opening request / classified legacy evidence; CashFinancial and parties.
- **Filters/dimensions:** party type/ID, source lineage/table/reference, evidence classification, review state, effective date.
- **Metrics/columns:** Confirmed current outstanding; pending/approved/rejected opening requests separately; evidence amount as raw source amount only; linked invoice/payment references and resolution state.
- **Rules:** Never compute a starting balance from `Gedo_Financial` codes before a verified interpretation. A pending opening balance is not a balance; confirmed zero differs from unconfirmed.
- **Permission/acceptance:** `reports.financial.view`, relevant party finance permission, and `reports.migration.view` for legacy evidence. Opening + posted activity reconciles to current balance. R5.

#### `PROF-001` — هامش الصنف والربحية التشغيلية / Product & Period Profitability
- **Purpose/users:** Estimate operational gross contribution only after reliable sale-time acquisition-cost attribution.
- **Grain/sources:** Sale line and its cost movement/layer, linked sale-return line and returned cost; Sales + Inventory costing.
- **Filters/dimensions:** Sale date, product, verified category/manufacturer, store, customer cohort, actor; cost coverage status.
- **Metrics:** Net commercial sales = posted commercial sale value − linked return commercial value; COGS = cost released at original sale posting − cost restored by linked sales return; gross contribution = net commercial sales − COGS; margin = contribution/net commercial sales when denominator > 0. Excludes operating expenses, tax and finance charges unless later approved. This is not statutory profit.
- **Eligibility:** Every included sale/return line must have a valid, same-unit, cost-layer valuation. Show coverage value/line count and suppress the headline gross margin if incomplete. Legacy opening cost without verified basis remains uncosted.
- **Permission/acceptance:** `reports.operational.view` + `reports.financial.view` + `reports.cost.view` (proposed dedicated permission) and appropriate product/store scopes. Reconcile to persisted cost movements, never today’s price. R5 after costing decision and migration.

### 4.6 Employees and migration quality

#### `OPS-001` — نشاط المستخدمين التشغيلي / Employee & Cashier Activity
- **Purpose/users:** Review accountable operational activity without scoring staff from partial facts.
- **Grain/sources:** Actor account × event family × business period; Sales, Purchases, Inventory, CashFinancial, Identity, Employees.
- **Metrics:** Posted sales/invoice count, return count, permitted discount/override actions if those facts are added, receipts, adjustments/counts, collections and reversals. Label “user/account” unless a verified Employee.UserAccountId exists.
- **Filters/drill:** Date, linked employee, store and action; audited source document/event. Avoid rankings without context and sufficient data.
- **Permissions:** `reports.employee.view`, plus financial or inventory permission for sensitive movement families; employee-sensitive fields additionally require `employees.sensitive.view`.
- **Acceptance/dependency:** No legacy password/private employee info; unassigned remains separate; all measures reconcile to source posting/audit IDs. R6.

#### `LEG-001` — تغطية ومطابقة النسخة القديمة / Legacy Coverage & Reconciliation
- **Purpose/users:** Owner/auditor sees what the accepted snapshot contains, what linked, what remains review-only, and source freshness.
- **Grain/sources:** Source lineage/table/record class and import execution/stage; LegacyImport, owner module evidence counts.
- **Dimensions/filters:** Snapshot, source table, domain, comparison state, mapping/review state, exception reason.
- **Metrics:** Source rows, staged rows, linked rows, rejected/unavailable rows, current-snapshot rows, last successful source date, execution duration. Amounts are raw evidence, never current financial totals.
- **Drill/export/permissions:** Source evidence detail and LegacyImport review; `reports.migration.view` + `legacy.staging.view`; sensitive raw fields remain under owning-module permission.
- **Acceptance:** Per-stage totals reconcile to exact source counts and source identity; no operational effect is implied. R6.

## 5. Metric dictionary contract

Every metric has a permanent ID, definition version, owner, grain, source, date basis, unit/currency, sign convention, included states, return/reversal treatment, opening treatment, aggregation, precision/null semantics, permission, and reconciliation test. The full initial set is in [03_METRIC_DICTIONARY.md](03_METRIC_DICTIONARY.md). A formula or eligibility change increments its metric definition version and updates all consumers together.

Metric responses must distinguish:
- **Known zero:** query completed and the authoritative population has no matching value.
- **Unknown/unavailable:** source or mapping cannot establish the value.
- **Partial:** some eligible rows have the metric and others do not; expose eligible and excluded counts/values.
- **Out of scope:** caller lacks permission or store scope; do not return restricted values, totals, chart bins, or labels.
- **Not applicable:** the metric does not apply to this document or event.

Never coalesce unknown source semantics to numeric zero. Exact monetary amount is invariant decimal text, currency EGP for current operations, and stored at the source contract’s supported precision. Exact quantity is decimal text or rational numerator/denominator with one explicit unit. The UI may format but may not calculate.

## 6. Costing, valuation, and profitability architecture

### 6.1 Decision recommendation

Use **receipt-layer costing per physical receipt/stock identity** for future operational stock. This is the best fit for pharmacy batch/expiry operations because sale lines and stock movements already retain a stock identity and purchase returns already link to the original receipt line. It makes cost attribution follow the selected physical lot and allows a sales return to reverse the original sale’s cost instead of today’s price. Physical FEFO/expiry choice remains an Inventory decision; the cost layer is an accounting attribute, not a picking rule.

Moving weighted average is simpler and less layer-heavy, but it blurs the cost of a specific expiry lot, makes a supplier return’s cost less traceable, and becomes sensitive to store transfers and mixed historical opening values. It remains an alternative only if measured single-store simplicity outweighs lot-level traceability.

### 6.2 Minimal domain extensions before profitability reports

1. Purchases must record the actual received bonus quantity on each `GoodsReceiptLine`, in its received unit, instead of only at purchase-line intent. Partial receipt allocation is otherwise unknowable. This capture is a prerequisite for new receipts and must precede profitability screens.
2. At posting, persist each receipt line’s cost basis snapshot and source values: purchase line, exact paid and free quantity, approved packaging version/conversion, allocated document discount and additional charges, source currency, and valuation state (`VERIFIED`, `PARTIAL`, `UNAVAILABLE`). Document discount/charges use proportional pre-adjustment line value; allocations round to four monetary decimals and the final line receives the exact residual. There is no tax field; do not synthesize tax.
3. Inventory owns an immutable cost-layer and valuation-movement contract linked to `StockMovement` and `GoodsReceiptLine`. Store source amount and exact normalized quantity; serialize updates with the existing stock identity row locks and deterministic lock ordering. Corrections are compensating entries, never edits to posted cost history.
4. Sales snapshots the exact cost value/status assigned to each posted sale line, with links to relieved layers. A missing verified cost does not block a valid sale; it makes that line ineligible for profitability and appears in coverage totals.
5. Sales returns restore cost from the original sale line, proportional to the exact accepted returned quantity. Purchase returns relieve the original receipt layer; any difference from supplier credit is shown as a purchase-return valuation variance, not hidden in gross profit.
6. Transfers move quantity and valuation layer identity/value together atomically. Count adjustments have explicit cost treatment; if no verified cost exists, create a quantity movement but leave valuation unavailable.
7. Legacy opening positions have cost status `UNKNOWN` unless the owner-approved mapping establishes the source amount, unit and date basis. Existing `LegacyStockSnapshot.RawBuyPriceText` is evidence only and is not itself a cost layer.

### 6.3 Cost formulas and tradeoffs

- Effective receipt cost per normalized reference unit = `(verified merchandise amount + allocated approved charges/tax − allocated discounts) / (received paid reference quantity + received bonus reference quantity)`. The denominator includes free units; do not multiply the free units by a second cost.
- Cost released on sale = cost assigned from the specific layer(s) relieved by the Inventory posting, in the line’s exact normalized quantity. Sale-time cost is immutable on the posted sale line.
- Cost restored on sale return = original sale-line cost × exact returned proportion, capped by the not-yet-returned cost quantity. It never uses current layer cost or current purchase price.
- Stock valuation = sum of remaining verified layer value by product/store; unknown layer value is reported as unknown coverage, not zero.
- Transfers preserve source-layer basis and carry cost to the destination; internal pharmacy movement does not create purchase value or profit.
- Layer costing gives stronger expiry/return traceability and purchase-cost history but increases receipt/sale transaction work and requires durable cost locks. Weighted average reduces layer state but weakens lot traceability. Both require exact concurrency control and immutable movements.

### 6.4 Adopted precision, rounding and boundary

Current authoritative transaction money remains EGP `numeric(20,4)` and rejects excess input precision. **Adopted cost policy:** retain exact source amount and rational quantity; calculate internal unit cost at scale 12 (`numeric(38,12)`) with midpoint ties rounded away from zero. Monetary cost movements and cost snapshots are recorded at the existing four-decimal money precision using the same explicit midpoint-away-from-zero rule. For a layer, compute each partial release from the unrounded high-precision balance; on complete depletion assign the exact remaining four-decimal layer value, so the final issue absorbs any accumulated rounding residual. Reversing a sale return restores the original sale-line cost proportionally; the final fully returned portion absorbs the remaining original issue residual. Layer selection is deterministic within the selected stock identity: receipt business posting time, receipt ID, receipt line number, then cost-layer ID. Persisted source/transaction amounts are never rewritten or silently rounded. Exact rational quantity conversion is retained. Default display is 2 decimal places, with an exact four-decimal value available in details; percentages default to 2 places. Analytical ratios may offer display precision choices without changing authoritative values. Until receipt layers and sale snapshots are implemented, COGS remains unavailable and coverage must say so. Operational gross contribution is not net profit, a tax return, or a statutory financial statement.

Worked example: a verified EGP 10.0000 receipt cost for 3 free/paid effective units yields internal unit cost `3.333333333333`. Three separate full-unit issues post EGP 3.3333, EGP 3.3333, and EGP 3.3334; their total is exactly EGP 10.0000. A full return of the last unit restores its original EGP 3.3334 cost even if a newer receipt has a different cost.

### 6.5 Forward-looking business capture policies

- Store pharmacy-level default expiry horizons (30/60/90/180 days) and slow-movement windows (30/60/90/180/365 days) as report presets. Default slow-movement definitions use only complete modern posted demand; never call opening snapshot stock “slow-moving” without a declared coverage start.
- Reorder defaults belong to pharmacy/product planning, with optional per-product/store overrides expressed in one approved reference unit. Supplier lead-time may refine the default. Missing threshold means unavailable, not zero.
- Customer and supplier payment terms are optional configuration, with an invoice-level due-date override. Aging without a captured due date remains “days since posting,” never “overdue.”
- Manufacturer, product classification, and supplier are distinct identities. User-owned favorites, recent reports and saved views store only report IDs plus validated filters/grouping/sort/columns and definition version; never results or query expressions.
- Standard display uses two decimal places for currency and percentages; authoritative four-decimal money remains retrievable. CSV, `.xlsx`, and print outputs share the same authorized report definition, filters and coverage notes.

## 7. Historical and operational data eligibility

| Population | Eligible use | Ineligible interpretation |
|---|---|---|
| Modern posted Sales, receipt, return, movement, account/party ledger | Current workflow reports using the owning module’s posted status/date and immutable snapshots. | Draft, failed, rejected, conflict or cancelled facts are not posted totals. |
| Current Inventory balance | Current as-of position if Inventory reports the scope, store, unit and status. | Not a historical daily balance; never replay old sales/purchases to reconstruct it. |
| Legacy product/customer/supplier references | Exact identity and relationship coverage where stable source ID and target mapping are verified; raw source fields are evidence. | Unverified lifecycle, category, financial status, or saleability. |
| Historical sales/returns | Document/line counts, verified product/customer/store/actor links, raw source values and review outcomes; source insertion time explicitly labeled as source chronology. | Sales trend by business date, revenue, tender, discount, cash, refund, or profit. Legacy `bill_date`/`bill_number` are absent; source arithmetic/payment evidence has discrepancies. |
| Historical purchases/returns | Header/line counts, source dates as named fields, stable supplier/product associations and raw amounts with provenance. | Posted inventory receipts, COGS, payable, settled amount, purchase unit or return link unless specifically verified. Legacy purchase arithmetic disagrees for 69/811 headers beyond 0.01. |
| Legacy financial | Searchable raw amount/type/date/reference, linked parties/documents when the exact link is verified, classification and review. | Opening balance, revenue, expense direction, cash balance, payable, receivable, or cash flow while codebook/direction is unknown. All current imported rows remain review-required. |
| Reconciled continuity | Use only explicit source-to-target relationship, accepted date basis, mapping version, and reviewer decision; show which part is source vs modern. | Silent union or double count of source evidence and operational postings. |

Legacy record counts and mappings are time-versioned to `source_lineage_id` and snapshot fingerprint. Refreshing a backup does not overwrite modern postings, manual corrections, or approved mapping history. A cutover policy blocks legacy mutation after PharmaCore is the source of truth.

## 8. Reporting product surfaces and navigation

The current compact neutral top navigation remains unchanged. Do not add every report to the header. `التقارير` opens the Reports Center; contextual `التقارير` links on Sales, Customers, Suppliers, Purchases, Inventory, Products, Finance and Employees open the same report ID with a typed entity/filter context. They do not create duplicate pages.

### A. Executive Dashboard
One configurable business-date view with a small sales trend, current inventory exceptions, due-balance summaries (permissioned), purchasing completion, reconciliation warnings, and “needs attention” actions. Each tile shows the value’s exact basis, previous-period context where meaningful, and direct drill-down. No chart without a question and destination.

### B. Reports Center
Searchable Arabic-first catalog grouped by business purpose/domain, with favorite and recent report IDs. The server returns only definitions the current user can execute; client hiding is convenience, not security. A saved view stores only the report ID, allowed filter values, grouping/sort/columns and a definition version. It cannot store SQL, permission, sensitive data or an arbitrary URL. Keep a small bounded number per user; “recent” stores report ID and last-used time only.

### C. Module reports
Reuse the same report route and definition. Entry context may prefill a product/customer/supplier/store/employee/account filter only after its permission and scope pass. Back navigation preserves the report’s date, filters and page.

### D. Entity 360°
Compose existing product/customer/supplier/employee/store/account detail routes with permissioned report panels and links. Do not build parallel CRUD screens. Each panel retains its source grain and query date; joining multiple panels cannot multiply counts or totals. Reuse public details and read contracts.

## 9. Shared Arabic RTL Report Workspace

### 9.1 Layout and interactions

```text
صفحة التقارير
  [عنوان + سؤال العمل + مصدر/تغطية البيانات]               [طباعة] [تصدير مصرح]
  [من تاريخ] [إلى تاريخ] [اليوم/أمس/7 أيام/30 يوم/الشهر] [المخزن] [الفلاتر]
  [شرائح الفلاتر النشطة] [مسح الفلاتر] [تجميع حسب] [ترتيب] [حفظ العرض] [مقارنة]
  [ملخص النتائج: إجمالي كامل النطاق | عدد الصفحات | أساس المؤشر]
  [مخطط واحد عند الحاجة] [جدول عالي الكثافة + مجموعات قابلة للفتح]
  [تنقل الصفحات + إجمالي النطاق منفصل عن إجمالي الصفحة]
  [مصدر البيانات | تاريخ آخر تحديث | حدود/سجلات غير داخلة | سبب عدم التوفر]
```

- Use existing `PageHeader`, `FilterBar`, `SearchField`, searchable `Combobox`, `DataTable`, `Pagination`, `MoneyDisplay`, `PackQuantityDisplay`, `BidiText`, `EmptyState`, `ErrorState`, `Dialog`, print styles and design tokens. Keep the established neutral panel color and teal interaction/active state.
- Date presets use `usePharmacyTime()` for today and business date. A report request sends `from`, `to`, and timezone/calendar contract; server computes UTC instants via `IPharmacyCalendar`. Display local dates and preserve the applied range when returning from a drill-down.
- Use searchable server-backed product/customer/supplier selectors. Reset only dependent filters when parent scope changes. Render applied filter chips and a one-click “مسح الفلاتر.”
- Grouping and sorting menus contain only the report’s declared dimensions. Do not present grouping that would mix units or reveal unauthorized data.
- Totals are server aggregates over the filtered result before pagination. A page total is labeled “إجمالي الصفحة” and never substituted for “إجمالي النتائج.”
- Expand grouped rows with stable cursor/page behavior; keep counts and subtotal at group grain. Product quantity aggregate must include its unit or use a verified exact packaging conversion.
- Column visibility is a presentation preference; it does not change server authorization or row totals. Saved views are user-bound and revalidated against current allowed filters on load.
- Export/print use the current authorized report definition, same filters, timezone and effective scope. Exports reject over-limit ranges with a precise message; they never silently omit rows. Print preview hides actions and shows date, store, filters, page, full-scope totals, source and generated time.
- Loading, no activity, no matching rows, error/retry, partial coverage, unavailable metric and forbidden/scope-blocked states are distinct. An empty result means known zero rows; it is not the same as unavailable data.

### 9.2 Representative report wireframes

**Sales analysis**: Page title “تحليل المبيعات”; business dates + store + customer/anonymous + product + employee + payment; chips; KPI strip (`الفواتير`, `قيمة البيع التجاري`, `متوسط الفاتورة`, `المرتجعات` separate); optional daily line; group selector (time/product/customer/store/actor/payment); table columns change by group; click opens invoices or entity analysis; filtered total is persistent across paging.

**Customer sales and statement**: Customer header and lifecycle/credit state; tabs `مشتريات العميل` and `كشف الحساب`. Sales tab shows invoices/products/returns and visit frequency. Statement tab shows opening, date-ordered invoice debit, collection allocation, adjustment, opening balance, and running closing balance; due/overdue badges absent until terms exist.

**Supplier purchasing and statement**: Supplier header and lifecycle. `المشتريات والاستلام` shows invoice total once and expandable receipt lines/status; `كشف المورد` shows payable opening, invoice payable, payment, return credit, refund and reversal. Received quantities remain per unit.

**Expiry and reorder**: Toggle `قربت تنتهي` / `النواقص` / `تغطية المخزون`; show store, product, batch, expiry, quantity in approved unit, and action. Missing/unverified expiry is a distinct row. Reorder view is disabled with a clear reason until per-product policy and normalized demand exist.

**Product 360**: Header (Arabic name, approved price by unit, lifecycle, identifier/packaging state); panels `البيع`, `الشراء والموردون`, `الرصيد والصلاحية`, `تغيّر الأسعار`, `مراجعة البيانات`; unit tabs preserve separate amounts. Links reuse product detail and module routes.

**Financial movement and profitability**: Financial account view starts with signed balance, date-range inflow/outflow excluding internal transfers, movement table and book-vs-count reconciliation. Profitability view is a separate permissioned subreport and remains unavailable/partial until cost layer coverage is verified; it never uses current product buy price as historical COGS.

**Executive dashboard**: One concise overview, period comparison, one trend, highest-priority inventory/finance/receipt/review exceptions, and links. Sensitive cards only load after permission. Each card title opens the exact filtered report ID.

## 10. Lightweight technical contracts

### 10.1 Registry and query boundary

- Reports owns static `ReportDefinition` metadata: stable ID/version, bilingual title, domain, purpose, route, required/all-of permissions, sensitive metric IDs, declared dimensions/metrics/filters/sorts, defaults, export cap, availability rules and drill-down allowlist.
- Domain owners expose small typed read contracts and response projections (`ISalesReportingReader`, `IInventoryReportingReader`, `ISuppliersPurchasesReportingReader`, `ICashFinancialReportingReader`, `IProductsCatalogReportingReader`, etc.). They own status eligibility and source joins. No controller reads `DbContext`; Reports may orchestrate public facts but may not reference private domain entities/services.
- Report family query handlers use typed request DTOs and explicit LINQ/parameterized SQL within PostgreSQL. A `groupBy` is an enum validated against that report definition. Add no arbitrary SQL, user formula, dynamic unbounded joins, or generic repository.
- All queries pass cancellation tokens, have deterministic sort with a unique tie-breaker, bounded page size, stable date/window behavior, and only select fields needed. Pre-aggregate one-to-many facts before joining to avoid multiplication. Count and totals use the same base filter/query scope as rows.

### 10.2 Common result metadata and filters

Every result includes `reportId`, `definitionVersion`, `generatedAtUtc`, `businessTimeZoneId`, `appliedFrom`, `appliedTo`, `appliedFilters`, optional entity/store scope, `dataPopulation` (`OPERATIONAL`, `HISTORICAL_EVIDENCE`, `RECONCILED_CONTINUITY`), `coverage` (included/excluded counts and reasons), `metrics` with status/value/unit/definitionVersion, `totalRows`, and a paged row collection. Amount and exact quantity values are strings; no JS number conversion. An endpoint that cannot establish required scope returns forbidden/scope-blocked, not a global result.

Common typed filters: inclusive business dates; store; product; customer (plus anonymous switch); supplier; employee/user; category/manufacturer only when normalized and authorized; document status; search; allowed dimension and sort; bounded page/page-size. Do not expose a universal “all filters” object unsupported by the report.

### 10.3 Ownership and lifecycle

- Reports read contracts are read-only and do not write operational tables. Domain modules remain transaction owners for sales, stock, purchase and financial postings.
- Static definitions ship with the API. Saved views/favorites/recent use a small user-owned Reports preference model only when R1 implements it; view filter JSON is schema-versioned, bounded, validated against the static registry, and holds no report result or sensitive field values.
- Query performance optimization follows measured PostgreSQL plans. Add B-tree/partial indexes in owning migration only for a measured filter/order path. Do not add materialized summaries before a query demonstrates need.
- Export handler calls the same report query/read contract under identical data and metric permissions, requires an additional export permission, audits metadata only, and applies a hard declared maximum. Start with bounded CSV; add XLSX only when repository dependency/operations justify it.

## 11. Security and permission model

Existing permissions include `reports.operational.view`, `reports.financial.view`, `reports.employee.view`, `reports.migration.view`, `reports.export.standard`, and `reports.export.sensitive`. Domain permissions include Sales, Inventory, Customers, Purchases, CashFinancial and Employees read scopes. Reports reuses Identity’s resolver; there is no Reports-specific grant store.

| Report data | Required permission composition |
|---|---|
| Operational summary | `reports.operational.view` plus owner-module read permission for rows/details. Dashboard aggregate may omit entity names when the user has no domain read permission. |
| Customer/supplier identity details | Report permission plus `customers.view` or `suppliers.view`; contact fields separately require contact permission. |
| Customer/supplier balance and statements | `reports.financial.view` plus `customers.financial.view` or `purchases.financial.view` and CashFinancial access. |
| Account movements/cash totals | `reports.financial.view` + `cash.balances.view`; cash count/variance requires `cash.reconcile`. |
| Cost/acquisition price/profit | Proposed `reports.cost.view` (sensitivity high) plus relevant purchase/finance and operational permissions. Cost must not leak through a lower-permission dashboard. |
| Employee accountability | `reports.employee.view`; staff PII/sensitive profile also `employees.sensitive.view`. Actor ID is not an employee match unless the verified employee-user link exists. |
| Legacy source evidence | `reports.migration.view` plus owning module’s archive/legacy evidence permission. Raw source fields remain allowlisted per DTO. |
| Standard export | Underlying report and row permission **and** `reports.export.standard`. |
| Sensitive export | Underlying report, all sensitive metric/domain permissions, **and** `reports.export.sensitive`; audit actor/report/date/scope/result count, never row contents. |

All-of permission composition is a required R1 contract; current single-attribute `RequirePermission` on export does not itself prove that the underlying report permission was also granted. Add service/policy composition and real PostgreSQL/API forbidden tests before enabling new report endpoints. Do not return unauthorized totals, grouped labels, chart aggregates, result counts, or saved-view definitions. `StoreLocation` is not branch scope. Until user-to-store scope is supported and verified, scoped requests fail closed; no implicit all-store behavior.

## 12. Performance, reconciliation, and acceptance

### 12.1 Provisional local targets

Targets are engineering goals, not measured guarantees. Measure on local Release build and representative `pharmacore_test_*` dataset at current observed volumes and at 10× row volume. Current `pharmacore_dev` has 33,551 products, 9,691 stock positions, 25,839 historical sales headers, 41,135 lines, and 26,904 financial evidence rows, but **zero modern operational sales/purchase/movement rows**; it cannot validate populated operational workloads alone.

| Workload | Target p95 / max | Bounds |
|---|---:|---|
| Dashboard, 30 business days | < 1.0 s / 2.0 s | 1 request; 10 concurrent readers |
| Search/filter page for a report | < 1.0 s / 2.0 s | 50 rows, stable ordering, 10 concurrent readers |
| Grouped report with totals | < 2.0 s / 4.0 s | 12 months, bounded dimensions/cardinality |
| Entity 360 | < 1.5 s / 3.0 s | 5 domain panels, no N+1 |
| Export at configured cap | < 10 s / 20 s | server stream or bounded memory; reject oversize |

Before raising caps or adding indexes, capture `EXPLAIN (ANALYZE, BUFFERS)` and application p50/p95/max. Expected query paths include `(status, posted_at_utc, store_location_id)`, document-to-line foreign key, `(customer_id, created_at_utc)`, `(supplier_id, business_date)`, `(account_id, created_at_utc)`, and stock identity `(store, product, expiry, unit)`; inspect existing indexes/plan before adding. Bound cancellation and page sizes. No silent truncation.

### 12.2 Reconciliation matrix

| Report fact | Independent reconciliation |
|---|---|
| Sales invoice count/value | Query exact scoped Posted sale documents and compare detail page totals; returned commercial value separately recomputes from original sale line price × exact linked return quantity. |
| Sales tender | Sum payment allocations by method and compare with document total; sale tender movements equal non-credit allocations; credit balance equals customer receivable source. |
| Customer/supplier statement | Opening + immutable subledger debits/credits/allocations/adjustments/reversals equals current balance; no historical source evidence is included. |
| Purchase and receipt | Invoice grand total counted once; received/returned quantities reconcile by exact purchase line, receipt line, unit and source movement; payable/payment allocation matches CashFinancial. |
| Inventory | Position query equals Inventory read service per store/product/stock identity/unit/expiry; baseline + complete modern movements equals current balance only for verified baseline lineage. |
| Transfers | Paired source/destination quantity/value are equal and opposite; consolidated pharmacy total excludes internal transfer flow. |
| Cash | Account balance equals signed immutable movement sum including reversals/opening movements; supplier and customer allocations sum to movement amount. Cash reconciliation variance does not change book balance. |
| Profitability | Sale-line costs equal linked layer valuation released less original-sale cost restored on returns; no use of current purchase price; excluded unknown-cost rows/counts reconcile. |
| Legacy coverage | Source table counts/fingerprints equal staged evidence; accepted target links are unique and explicit; unknown classifications stay review-only. |
| Export/print | Same report definition, timezone, filters, scope, totals and authorized metrics as screen; row cap returns explicit conflict, never partial export. |

### 12.3 Mandatory scenario tests

Use only verified disposable PostgreSQL databases named `pharmacore_test_*`. Cover partial receipt then completion; bonus quantities; discount/tax when introduced; multiple payments/collections and allocation; cash/credit/part-paid sale and purchase; return with and without refund; partial return and repeated return; movement reversal; paired internal transfer; opening balance and confirmed zero; count variance; unknown legacy amount/date; mixed packaging units and exact rational values; missing price/cost; Cairo day boundary; page totals vs full totals; unauthorized customer/finance/cost/employee rows and exports; empty vs zero vs unavailable; retry/idempotency; concurrent readers and posted movements. Do not run synthetic writes against `pharmacore_dev`.

## 13. Dependency-aware implementation roadmap

Implementation is delivered in integrated slices; a phase is complete only after a useful screen/API flow, permissions, PostgreSQL reconciliation tests and accessible Arabic RTL states are present.

### R1 — Shared Reporting Foundation
- **Outcome/scope:** Report center; static registry; common date/filter/group/sort/page/total/coverage/result contract; permission-aware discovery; saved favorites/recent/views; CSV/XLSX and print contract; domain read interfaces; audit metadata. Current implementation ships three reference reports and user-owned preferences.
- **Dependencies/migrations:** Implemented Reports-owned `user_report_preferences` with version/concurrency token and saved-view validation. Catalog search indexes and preference migration are applied to the verified local development database. Implemented report/export permissions compose with store access, and sales customer identity is redacted without customer permission. Remaining direct API forbidden tests and typed domain-owned readers are tracked as open R1 work.
- **Acceptance:** Known static report list only; inaccessible reports and metrics absent; date filters use Africa/Cairo; `totalRows` and totals cover all filtered rows; invalid saved views are rejected; export same query and audited.

**Delivery note (2026-12-18):** The three reference workspaces, server-owned preferences/saved views and default columns, sales trend grouping/comparison, contextual customer filter, full-result CSV/RTL XLSX, branded page print, and populated disposable-database browser workflow are implemented. R1 remains **in progress**: R1-C has delivered FIFO cost-layer capture/release, opening-cost review, cost correction evidence and classified-loss reporting, while dedicated valuation/COGS/profitability report verticals and parts of the acceptance matrix remain open. Do not describe the costing summary as a complete profitability report. See the R1 implementation status for exact evidence and limitations.

### R2 — Sales & Customer Intelligence
- **Outcome/reports:** `SALE-001..003`, `CUST-001..002`; invoice/product/customer/payment drilldowns; customer statement and current activity.
- **Dependencies/contracts:** Sales reporting read facts; nullable CustomerId walk-in segment; customer read/security scope; actual return commercial value separated from refunds. Add return business-date/discount fields only if needed and explicitly accepted.
- **Acceptance:** Modern Posted only; exact line-unit amounts; returns linked to original line; all invoices + anonymous/registered segments reconcile; privacy/permission tests.

### R3 — Purchasing & Supplier Intelligence
- **Outcome/reports:** `PUR-001..003`, `SUP-001..002`; supplier performance, invoice vs receipt, supplier statement.
- **Dependencies/contracts:** Typed purchase/receipt/return reporting reader; per-receipt bonus capture and cost snapshot are prerequisites for acquisition-cost comparisons; payment and payable link APIs.
- **Acceptance:** Partial receipts counted once at invoice grain; lines reconcile by exact unit; no imported historical payable; supplier credits/payments reconcile.

### R4 — Inventory & Product Intelligence
- **Outcome/reports:** `INV-001..004`, `PROD-001..002`; availability/expiry/stock card, catalog quality, product 360.
- **Dependencies/contracts:** Inventory owns sellability and stock query; verified category/manufacturer reference dictionaries and product link contracts; per-product/store reorder policy + approved unit for reorder/coverage.
- **Acceptance:** Position totals match Inventory API without mixed-unit aggregation; history is shown only after verified opening baseline; unknown expiry/unmapped category visible separately; reorder calculations exact and configurable.

### R5 — Financial & Profitability Intelligence
- **Outcome/reports:** `FIN-001..003`, `PROF-001`; cash movement/statement, counterparty balance, reconciliation, operational gross contribution when eligible.
- **Dependencies/contracts:** Apply the adopted precision/rounding policy in §6.4 when implementing receipt-layer cost postings, bonus allocation, sale cost snapshots, return cost reversal, transfer cost carry, and unknown opening-cost state; add cash-movement BusinessDate/opening-date reporting field if needed. Add explicit `reports.cost.view` and composed permissions.
- **Acceptance:** Reconcile signed movements and statement closing; no double-counted transfer; full/partial cost coverage honest; no historic ledger replay; profit never uses current price and is suppressed when incomplete.

### R6 — Management Dashboard & Operational Control
- **Outcome:** Replace current fixed KPI dashboard with decision-oriented configurable summary, cross-module actionable exceptions, dashboard drilldowns, module context links, availability/freshness.
- **Dependencies:** R1–R5 stable metrics, permissions and data-coverage contracts; use same report IDs/query services.
- **Acceptance:** Each KPI opens same report definition; missing permissions hide the full restricted aggregate; each exception links to owning review action; dashboard numbers reconcile to underlying reports.

### R7 — Reporting Acceptance & Performance
- **Outcome:** Full domain acceptance suite, query/performance review at current and 10× representative data, export/print verification, end-user validation of policy labels and accessibility.
- **Dependencies:** R1–R6 delivered; approved policy list complete.
- **Acceptance:** Scenario matrix in 12.3; p50/p95/max and plan evidence meet provisional targets or have a documented measured correction; application has no silent truncation, cross-scope leakage, unsupported metric, or historical/modern double count.

## 14. Genuine owner/business decisions

These do not block R0 or independent report work. The implementation recommendation is listed so the owner can make a concrete decision when that phase is scheduled.

1. **Inventory planning thresholds:** The product/store override model is approved; the initial pharmacy-wide numeric reorder point and target unit still require a pharmacist/owner value. A report may be built with the required state, but must not invent defaults.
2. **Slow-moving threshold:** Presets are approved; choose the default initial window (recommended 90 days) during operational acceptance. Until then the UI can offer the explicit preset choice and requires complete modern demand coverage.
3. **Payment terms:** Optional customer/supplier terms with invoice-level due-date override are approved. Actual terms and whether a customer/supplier profile should carry a default require owner configuration; no delinquency is inferred without dates.
4. **Verified category/manufacturer model:** Keep manufacturer/company, classification and distributor/supplier distinct. Stable IDs and non-destructive links are required; exact classification hierarchy/source evidence remains a mapping task.
5. **Legacy financial classifications:** Keep all 26,904 evidence rows review-only until source type, direction, reference family and balance meaning are verified against source behavior. No balance guess is required to complete modern finance reports.

## 15. Completion checklist

- [x] Current Reports code, owning-domain persisted contracts, permissions, existing docs/skills, and local database populations inspected.
- [x] Current target DB identity and read-only transaction asserted; no business records modified.
- [x] Stable report catalog and exact metric contract defined, with status of every required data capability.
- [x] Costing choice, alternatives, formula, links, concurrency, precision gap and migration implications documented.
- [x] Historical/operational populations separated, including actual imported coverage and unresolved evidence.
- [x] Shared report UX, security composition, performance targets, reconciliation tests, and R1–R7 dependencies specified.
- [ ] R1–R7 implementation and owner acceptance are follow-on work, not part of the R0 documentation phase.
