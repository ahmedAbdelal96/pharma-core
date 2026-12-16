# Central Metric Dictionary

This dictionary is the contract for the implemented reports. Operational totals are sourced from modern PharmaCore documents/ledgers; legacy rows stay separate evidence. Amounts remain exact decimal text and authoritative numeric values are summed in PostgreSQL.

| ID | Display | Formula / grain | Owner and date basis | State / reconciliation |
|---|---|---|---|---|
| `ops.sales.posted.count` | فواتير البيع المرحلة | Count SaleDocument where Posted | Sales, PostedAtUtc; UTC [from, to+1d) | Implemented; compare with posted invoice list |
| `ops.sales.posted.value` | إجمالي الفواتير المرحلة | Sum SaleDocument.Total | Sales, PostedAtUtc | Implemented; equals selected invoice totals; commercial value, not net revenue |
| `ops.sales.lines.count` | سطور البيع | Count SaleLine for in-period posted documents | Sales, parent PostedAtUtc | Implemented; source line/document joins |
| `ops.sales.comparison` | مقارنة الفترة السابقة | Same count/value over preceding equal-length UTC period | Sales, PostedAtUtc | Implemented; same population and interval length |
| `ops.sales.daily.weekly.monthly` | اتجاه البيع | Sum posted invoice total and invoice count per selected period bucket; weeks start Monday | Sales, PostedAtUtc UTC | Implemented; server aggregates days before coarser bucket aggregation |
| `ops.sales.product.line_activity` | الأصناف الأكثر ظهورًا | Count sale lines grouped by product snapshot, order by line count | Sales, parent PostedAtUtc | Implemented; this is not a unit quantity ranking |
| `ops.sales.returns.count` | مرتجعات البيع المرحلة | Count posted SaleReturn | Sales, CreatedAtUtc (posting time in current contract) | Implemented separately; not netted against sales |
| `ops.purchases.receipts.count` | استلامات المشتريات | Count posted GoodsReceipt | SuppliersPurchases, PostedAtUtc | Implemented; receipt/document totals not added because documents may have partial receipts |
| `ops.inventory.positions.available` | مراكز مخزون متاحة | Count StockBalance rows with Available and established quantity | Inventory, current snapshot | Implemented; rows preserve product/store/unit/expiry grain |
| `ops.inventory.positions.zero` | مراكز مثبتة بصفر | Count EstablishedZero balances | Inventory, current snapshot | Implemented; distinguished from unknown/unestablished |
| `ops.inventory.expiry.expired` | مراكز منتهية | Available stock positions with expiry before UTC current date | Inventory, as-of current UTC date | Implemented; count of positions, not products or units |
| `ops.inventory.expiry.near_90d` | مراكز قرب انتهاء الصلاحية | Available positions expiring today through today + 90 days inclusive | Inventory, current UTC date | Implemented; horizon explicitly defined here |
| `ops.cash.confirmed.balance` | رصيد الحسابات المالية | Sum immutable AccountMovement.Amount for active accounts | CashFinancial, current ledger | Implemented under financial permission; transfers cancel when aggregating all accounts |
| `ops.customer.receivable.confirmed` | مديونية العملاء المؤكدة | Sum CustomerReceivable.OutstandingAmount | CashFinancial current balances | Implemented under financial permission; opening balance posts through domain service |
| `ops.supplier.payable.confirmed` | صافي رصيد الموردين | Sum SupplierPayable.OutstandingAmount including negative credits | CashFinancial current balances | Implemented under financial permission; no raw legacy balance evidence included |
| `ops.opening_balance.pending` | أرصدة بداية تنتظر الاعتماد | Count PendingApproval financial opening balance requests | CashFinancial current workflow | Implemented under financial permission; excluded from operational balances |
| `ops.cash.reconciliation.variance_count` | فروق المطابقة | Count recorded cash reconciliations with nonzero variance | CashFinancial current workflow | Implemented under financial permission; not a P&L measure |
| `ops.employee.sales_activity` | نشاط الكاشيرين | Posted invoice count/value and posted return count grouped by recorded ActorUserId | Sales + Identity, UTC posting/creation time | Implemented under `reports.employee.view`; null attribution stays unassigned |
| `ops.legacy.evidence.coverage` | تغطية دليل الاستيراد | Count preserved legacy sales/purchase/financial evidence and latest successful unified refresh | LegacyImport/Sales/Purchases/CashFinancial | Implemented under migration permission; not combined with modern totals |

## Verified source snapshot counts (legacy only)

Counts from the dated, isolated source evidence in `01_LEGACY_REPORTING_EVIDENCE.md`: Sales_header 24,656; Sales_details 39,747; Back_sales_header 1,183; Back_Sales_details 1,388; Purchase_header 811; Purchase_details 13,555; Back_purchase_header 3; Back_purchase_details 61; Product_Amount 9,692; Gedo_Financial 25,866. These are source snapshot counts, not operational report totals.

## Explicitly unavailable

| ID | Metric | Why unavailable |
|---|---|---|
| `finance.net_revenue` | صافي المبيعات | Returns are shown separately; a cross-document net-sales policy is not approved |
| `finance.cogs`, `finance.gross_margin`, `finance.net_profit` | تكلفة/هامش/صافي الربح | No supported cost flow, valuation and expense scope that establishes a consistent formula |
| `inventory.low_stock.count` | النواقص | No approved per-product/store reorder threshold and unit |
| `inventory.stock.valuation` | قيمة المخزون | Not all positions have an approved cost/unit valuation basis |
| `inventory.slow_moving` | الرواكد | Snapshot inventory has no established as-of movement history; modern sales-only policy not approved for this category |
| `sales.discount.value` | الخصومات | Sale line contract does not retain a supported discount amount |
| `sales.product.quantity_rank` | كمية البيع حسب الصنف | Sale lines can use different units; quantity cannot be safely summed across packaging levels |
| `sales.category` | المبيعات حسب التصنيف | Classification mapping is not an operational report dimension |
| `legacy.sales.business_date` | تاريخ البيع التاريخي | Source `bill_date` is missing; source insert time is not a verified sale date |
| `finance.legacy.opening_balances` | أرصدة المصدر القديمة | Legacy financial type/direction/balance meanings remain unresolved; evidence is never posted or called a balance |

All unavailable metrics must remain labeled unavailable until a versioned domain policy and reconciliation test supports them.
