# Reports & Analytics

Status: implemented read-only reporting slice (2026-12-16).

The Reports module projects approved PostgreSQL facts from the owning Sales, Inventory, SuppliersPurchases, CashFinancial, Identity, and LegacyImport tables. It does not post movements or change domain records. Its scope and formulas live in [the metric dictionary](03_METRIC_DICTIONARY.md).

## Operator experience

Open **التقارير** at `/reports`. The page supports custom periods up to 367 inclusive days, daily/weekly/monthly sales grouping, previous equal-length period comparison, product line activity, posted purchase receipt and sales return counts, current inventory by store/unit/expiry, safe CSV export, and browser printing. Financial balances and employee activity load only when the signed-in user has their corresponding permission. Legacy evidence is a separate section and links to the read-only source history.

## API

- `GET /api/reports/dashboard?from=YYYY-MM-DD&to=YYYY-MM-DD&bucket=day|week|month` (`reports.operational.view`)
- `GET /api/reports/inventory?storeId=&search=&limit=` (`reports.operational.view`, limit capped at 250)
- `GET /api/reports/financial-summary`, `accounts`, `suppliers/outstanding`, `customers/outstanding` (`reports.financial.view`)
- `GET /api/reports/migration-summary` (`reports.migration.view`)
- `GET /api/reports/employees?from=&to=` (`reports.employee.view`)
- `GET /api/reports/sales/export.csv?from=&to=` (`reports.export.standard`, at most 10,000 rows)

Date filters are UTC: `from` is inclusive and `to` includes the full UTC day. Sales use `PostedAtUtc`; purchases use goods receipt `PostedAtUtc`; return counts use return creation/posting time (`CreatedAtUtc`). Legacy source insertion dates are not treated as business dates.

## Reconciliation and limits

Sales totals sum posted SaleDocument totals. Return documents are counted separately and are not subtracted from sales. Purchase activity counts posted goods receipts; invoice GrandTotal is intentionally not added per receipt because partial receipts can repeat a document. Inventory counts are stock positions, not units or distinct products. Near expiry means an established position with expiry from today through 90 days inclusive; dates without expiry are excluded. Cash balances sum immutable posted account movements (paired transfers net to zero across all accounts); counterparty balances sum outstanding receivable/payable rows.

Profit, margin, COGS, stock valuation, reorder/low-stock, discounts, legacy net sales by business date, and legacy financial balances are not presented: current approved facts do not establish their complete formulas. Product popularity is ranked by sale-line count, not mixed-unit quantity. Employee activity attributes only modern posted documents to the recorded PharmaCore user; it does not import or infer legacy permissions.

Historical sales, purchase, and financial source evidence remains a separate read-only population and can be opened through its owning module. The dashboard does not combine its values with operational totals.
