# Report catalog (R17)

Generated from `ReportRegistry` — the single allow-list. Every report below has a frontend route, a backend endpoint, CSV/XLSX/PDF/print output (full filtered+sorted result, 10,000-record cap rejected loudly, never truncated), server sort/filter/pagination with page-size choice, URL filters and saved views (filters+columns). Numbers use one definition/source per metric (see `03_METRIC_DICTIONARY.md`), Africa/Cairo business dates, and the same totals on dashboard, center, detail, alerts, print, CSV, XLSX and PDF.

Sensitive export: every report except `sales.analysis`, `inventory.availability`, `products.catalog-quality` and `products.price-changes` additionally requires `reports.export.sensitive` for CSV/XLSX/PDF/print output (cost, profit, party balances, owner, employee and audit data). FINANCE and AUDITOR hold it; MANAGER does not. AUDITOR intentionally cannot open owner-capital or salaries.

| Report | Title (Arabic) | Route | Category | Required permissions | Formats |
|---|---|---|---|---|---|
| `owner.dashboard` v1 | لوحة متابعة الصيدلية | `/reports/dashboard` | management | `reports.operational.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `sales.analysis` v1 | تحليل المبيعات | `/reports/sales` | sales | `reports.operational.view`, `sales.receipt.reprint`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `inventory.availability` v1 | الأرصدة والصلاحية | `/reports/stock` | inventory | `reports.operational.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `inventory.expiry` v1 | تقرير الصلاحية والتشغيلات | `/reports/expiry` | inventory | `reports.operational.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `inventory.slow-moving` v1 | الأصناف بطيئة الحركة | `/reports/slow-moving` | inventory | `reports.operational.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `inventory.stock-movements` v1 | كارت حركة الصنف | `/reports/stock-movements` | inventory | `reports.operational.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `inventory.stocktake-variances` v1 | فروق الجرد | `/reports/stocktake-variances` | inventory | `reports.operational.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `inventory.shortages` v1 | النواقص واقتراح الطلب | `/reports/shortages` | inventory | `reports.operational.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `sales.legacy-activity` v1 | نشاط المبيعات القديمة | `/reports/history` | history | `reports.migration.view`, `sales.receipt.reprint`, `employees.list.view`, `customers.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `inventory.losses` v1 | هالك المخزون | `/reports/inventory-losses` | inventory | `reports.cost.view`, `reports.operational.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `inventory.valuation` v1 | تقييم المخزون الحالي | `/reports/inventory-valuation` | inventory | `reports.cost.view`, `reports.operational.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `sales.cogs` v1 | تكلفة البضاعة المباعة | `/reports/cost-of-sales` | sales | `reports.cost.view`, `reports.financial.view`, `reports.operational.view`, `sales.receipt.reprint`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `sales.profitability` v2 | الربحية | `/reports/profitability` | sales | `reports.operational.view`, `reports.financial.view`, `sales.receipt.reprint`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.operating-result` v2 | نتيجة تشغيل الفترة | `/reports/operating-result` | financial | `reports.operational.view`, `reports.financial.view`, `sales.receipt.reprint`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.profit-cash-bridge` v1 | من نتيجة التشغيل إلى النقدية | `/reports/profit-cash-bridge` | financial | `reports.operational.view`, `reports.financial.view`, `sales.receipt.reprint`, `inventory.stock.view`, `inventory.stores.view`, `cash.summary.view`, `cash.balances.view` | CSV, XLSX, PDF, PRINT |
| `financial.cash-position` v1 | مركز النقدية وتقفيل الحسابات | `/reports/cash-position` | financial | `reports.financial.view`, `cash.summary.view`, `cash.balances.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.cashflow` v1 | التدفق النقدي | `/reports/cashflow` | financial | `reports.financial.view`, `cash.summary.view`, `cash.balances.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.account-statement` v1 | كشف حسابات النقدية | `/reports/account-statement` | financial | `reports.financial.view`, `cash.summary.view`, `cash.balances.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.expenses-income` v1 | المصروفات والإيرادات الأخرى | `/reports/expenses-income` | financial | `reports.financial.view`, `cash.summary.view`, `cash.balances.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.salaries` v1 | المرتبات: استحقاق ومدفوع ومتبقي | `/reports/salaries` | financial | `reports.financial.view`, `employees.salary.view`, `employees.list.view` | CSV, XLSX, PDF, PRINT |
| `financial.activity` v1 | حركة الحسابات المالية | `/reports/financial-activity` | financial | `reports.financial.view`, `cash.summary.view`, `cash.balances.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.owner-capital` v1 | مساهمات المالك وسحوباته | `/reports/owner-capital` | financial | `reports.financial.view`, `cash.summary.view`, `cash.balances.view`, `cash.owner-capital.manage`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.categories` v1 | المصروفات والإيرادات حسب التصنيف | `/reports/financial-categories` | financial | `reports.financial.view`, `cash.summary.view`, `cash.balances.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.cashier-shifts` v1 | ورديات الكاشير وفروق الدرج | `/reports/financial-shifts` | financial | `reports.financial.view`, `cash.balances.view`, `cash.shift.review`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `financial.payment-fees` v1 | رسوم الدفع على المبيعات | `/reports/payment-fees` | financial | `reports.financial.view`, `cash.summary.view`, `cash.payment-fee.manage`, `sales.receipt.reprint`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `sales.discounts-overrides` v1 | الخصومات وتجاوزات السعر | `/reports/sales-discounts-overrides` | sales | `reports.financial.view`, `reports.operational.view`, `reports.employee.view`, `sales.receipt.reprint`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `sales.detail` v1 | تفاصيل المبيعات | `/reports/sales-detail` | sales | `reports.operational.view`, `sales.receipt.reprint`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `sales.returns` v1 | مرتجعات البيع | `/reports/sales-returns` | sales | `reports.operational.view`, `sales.receipt.reprint`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `sales.payment-mix` v1 | طرق الدفع ورسومها | `/reports/payment-mix` | financial | `reports.financial.view`, `cash.summary.view`, `cash.payment-fee.manage`, `sales.receipt.reprint`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `customers.balances` v1 | العملاء وأرصدتهم | `/reports/customers` | customers | `reports.operational.view`, `customers.view` | CSV, XLSX, PDF, PRINT |
| `customers.statement` v1 | كشف حساب عميل | `/reports/customer-statement` | customers | `reports.operational.view`, `customers.view` | CSV, XLSX, PDF, PRINT |
| `customers.aging` v1 | أعمار أرصدة العملاء | `/reports/customer-aging` | customers | `reports.operational.view`, `customers.view` | CSV, XLSX, PDF, PRINT |
| `customers.collections` v1 | تحصيلات وتوريدات العملاء | `/reports/customer-collections` | customers | `reports.operational.view`, `customers.view` | CSV, XLSX, PDF, PRINT |
| `sales.held` v1 | الفواتير المعلقة | `/reports/held-sales` | sales | `reports.operational.view`, `sales.receipt.reprint`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `suppliers.balances` v1 | الموردون وأرصدتهم | `/reports/suppliers` | suppliers | `reports.operational.view`, `suppliers.view` | CSV, XLSX, PDF, PRINT |
| `suppliers.statement` v1 | كشف حساب مورد | `/reports/supplier-statement` | suppliers | `reports.operational.view`, `suppliers.view` | CSV, XLSX, PDF, PRINT |
| `suppliers.aging` v1 | أعمار أرصدة الموردين | `/reports/supplier-aging` | suppliers | `reports.operational.view`, `suppliers.view` | CSV, XLSX, PDF, PRINT |
| `purchases.analysis` v1 | تحليل المشتريات | `/reports/purchases-analysis` | purchases | `reports.operational.view`, `purchases.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `purchases.orders` v1 | طلبيات الشراء وتنفيذ الموردين | `/reports/purchase-orders` | purchases | `reports.operational.view`, `purchases.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `purchases.returns` v1 | مرتجعات المشتريات | `/reports/purchase-returns` | purchases | `reports.operational.view`, `purchases.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `purchases.price-comparison` v1 | مقارنة أسعار وخصومات الموردين | `/reports/price-comparison` | purchases | `reports.operational.view`, `purchases.view` | CSV, XLSX, PDF, PRINT |
| `products.360` v1 | ملف الصنف 360 | `/reports/product-360` | products | `reports.operational.view`, `products.catalog.view`, `inventory.stock.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `products.catalog-quality` v1 | جودة بيانات الأصناف | `/reports/catalog-quality` | products | `reports.operational.view`, `products.catalog.view` | CSV, XLSX, PDF, PRINT |
| `employees.activity` v1 | نشاط الموظفين والمستخدمين | `/reports/employee-activity` | management | `reports.operational.view`, `reports.employee.view`, `inventory.stores.view` | CSV, XLSX, PDF, PRINT |
| `audit.exceptions` v1 | استثناءات التدقيق | `/reports/audit-exceptions` | management | `reports.operational.view`, `identity.audit.view` | CSV, XLSX, PDF, PRINT |
| `quality.data` v1 | المكررات وجودة البيانات ومطابقة القديم | `/reports/data-quality` | management | `reports.operational.view`, `duplicates.review` | CSV, XLSX, PDF, PRINT |
| `products.price-changes` v1 | تغيرات أسعار الجمهور | `/reports/price-changes` | products | `reports.operational.view`, `products.catalog.view` | CSV, XLSX, PDF, PRINT |

Owner alerts (`/reports/alerts`, `reports.owner-alerts.view`) and the reports center (`/reports`) are not registry reports; alerts reuse the same report numbers and drill into the reports above.
