# Central Metric Dictionary

This is the single authoritative catalog for report metric names and definitions. A metric may not be implemented under another name with a different formula. `Source fact` entries describe evidence already observed; `proposed` entries require owner approval and authoritative domain contracts; `blocked` entries must not be exposed as if they were facts.

## Verified source facts

| ID | Arabic name | Grain | Definition / scope | Date basis | Status |
|---|---|---|---|---|---|
| `legacy.sales.headers.count` | عدد فواتير البيع المصدرية | Sales header | Exact count of `Sales_header` rows | None; snapshot evidence | VERIFIED |
| `legacy.sales.lines.count` | عدد أصناف البيع المصدرية | Sales detail | Exact count of `Sales_details` rows | None; snapshot evidence | VERIFIED |
| `legacy.sales.returns.headers.count` | عدد مرتجعات البيع المصدرية | Return header | Exact count of `Back_sales_header` rows | None; snapshot evidence | VERIFIED |
| `legacy.sales.returns.lines.count` | عدد أصناف مرتجع البيع المصدرية | Return detail | Exact count of `Back_Sales_details` rows | None; snapshot evidence | VERIFIED |
| `legacy.sales.walk_in_headers.count` | مبيعات العميل النقدي/الافتراضي | Sales header | Raw `customer_id=0`; not a Customer count | Source row snapshot | VERIFIED |
| `legacy.sales.registered_headers.count` | مبيعات العملاء المسجلين | Sales header | Raw customer reference matching `Customer` | Source row snapshot | VERIFIED |
| `legacy.purchases.headers.count` | عدد فواتير الشراء المصدرية | Purchase header | Exact count of `Purchase_header` rows | Source snapshot | VERIFIED |
| `legacy.purchases.lines.count` | عدد أصناف الشراء المصدرية | Purchase detail | Exact count of `Purchase_details` rows | Source snapshot | VERIFIED |
| `legacy.purchase_returns.headers.count` | عدد مرتجعات الشراء المصدرية | Return header | Exact count of `Back_purchase_header` rows | Source snapshot | VERIFIED |
| `legacy.purchase_returns.lines.count` | عدد أصناف مرتجع الشراء المصدرية | Return detail | Exact count of `Back_purchase_details` rows | Source snapshot | VERIFIED |
| `legacy.inventory.snapshot_rows.count` | سجلات لقطة المخزون المصدرية | Snapshot row | Exact count of `Product_Amount` rows; not a historical balance | Snapshot capture date only | VERIFIED |
| `legacy.inventory.change_rows.count` | سجلات تغييرات المخزون المصدرية | Change row | Counts across `Product_amount_*`; not a complete ledger | Source insert date where present | VERIFIED |
| `legacy.shortcomings.rows.count` | سجلات النواقص المصدرية | Shortcoming row | Exact `Shortcoming` count; matching is incomplete | Source date only after approval | VERIFIED |
| `legacy.customers.registered.count` | العملاء المسجلون في المصدر | Customer | Exact count of `Customer` rows | Source snapshot | VERIFIED |
| `legacy.employees.rows.count` | الموظفون/المستخدمون المرشحون | Employee | Exact count of `Employee` rows; no credential data | Source snapshot | VERIFIED |
| `legacy.financial.rows.count` | السجلات المالية المصدرية غير المصنفة | Financial row | Exact `Gedo_Financial` count; not a ledger | Source snapshot | VERIFIED |
| `legacy.financial.sales_reference.coverage` | تغطية مرجع البيع المالي | Sales header | Sales headers whose non-zero `gf_id` matches `Gedo_Financial` | Source snapshot | VERIFIED |
| `legacy.financial.purchase_reference.coverage` | تغطية مرجع الشراء المالي | Purchase header | Purchase headers whose non-zero `gf_id` matches `Gedo_Financial` | Source snapshot | VERIFIED |

## Proposed operational metrics — blocked pending contracts

| ID | Arabic name | Required authority and formula gate | Status |
|---|---|---|---|
| `ops.sales.posted.count` | عدد فواتير البيع المرحّلة | Sales posting status, exclusion/return policy, date basis | PROPOSED |
| `ops.sales.posted.value` | قيمة المبيعات المرحّلة | Sales commercial total and decimal/rounding contract | PROPOSED |
| `ops.purchases.received.count` | عدد فواتير الشراء المستلمة | Purchases receiving/posting state | PROPOSED |
| `ops.inventory.current.quantity` | الكمية الحالية بالمخزون | Inventory balance source, unit, store, and batch policy | PROPOSED |
| `ops.inventory.low_stock.count` | عدد الأصناف الناقصة | Approved minimum/reorder policy and unit | PROPOSED |
| `ops.expiry.expired.count` | عدد الأصناف المنتهية | Inventory expiry precision and as-of timezone | PROPOSED |
| `ops.expiry.near.count` | عدد الأصناف قرب انتهاء الصلاحية | Owner-approved horizon and batch/quantity grain | PROPOSED |
| `ops.returns.count` | عدد المرتجعات | Separate return family and idempotent linkage policy | PROPOSED |
| `ops.reconciliation.exceptions.count` | عدد فروق التسوية | Versioned reconciliation rules and exception states | PROPOSED |
| `ops.cash.confirmed.inflows` | المقبوضات المؤكدة | CashFinancial posted tender facts only | PROPOSED |
| `ops.cash.confirmed.outflows` | المدفوعات المؤكدة | CashFinancial posted effects only | PROPOSED |
| `ops.customer.balance.confirmed` | رصيد العميل المؤكد | CashFinancial balance contract; never source customer money alone | PROPOSED |
| `ops.supplier.balance.confirmed` | رصيد المورد المؤكد | CashFinancial payable contract; never purchase row alone | PROPOSED |

## Explicitly blocked metrics

| ID | Arabic name | Blocking evidence |
|---|---|---|
| `finance.net_revenue` | صافي المبيعات | Sales dates, totals, returns, and posting semantics unresolved |
| `finance.cogs` | تكلفة المبيعات | Unit/cost/bonus/valuation semantics unresolved |
| `finance.gross_margin` / `finance.gross_profit` | هامش/مجمل الربح | Depends on blocked revenue and COGS |
| `finance.net_profit` | صافي الربح | No approved accounting scope or expense source |
| `finance.cash_collected_legacy` | المقبوضات التاريخية | `gf_id`, types, tender, and direction lack codebook |
| `finance.customer_receivable_legacy` | مديونية العملاء التاريخية | Source money fields and financial directions are unverified |
| `finance.supplier_payable_legacy` | مديونية الموردين التاريخية | Purchase `gf_id` coverage is 1/811 and semantics are unverified |
| `inventory.stock_as_of_legacy` | مخزون تاريخي في تاريخ محدد | No complete movement ledger or approved baseline |
| `inventory.stock_valuation_legacy` | قيمة المخزون التاريخية | Cost/units/valuation policy unresolved |
| `inventory.turnover_legacy` | معدل دوران المخزون التاريخي | Requires approved stock-as-of and COGS |
| `sales.historical_business_date` | تاريخ البيع التاريخي المعتمد | `bill_date` is missing for all exact sales headers |

## Deferred metrics

`ops.external_card_tender`, `ops.full_ledger_trial_balance`, `ops.multi_branch_consolidation`, and `ops.budget_forecast` are deferred until their owning domain, data source, security, and product requirements are approved.
