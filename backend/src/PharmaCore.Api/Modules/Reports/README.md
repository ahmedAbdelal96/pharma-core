# Reports module

Reports owns read-only dashboard projections over the PostgreSQL facts held by Sales, Inventory, SuppliersPurchases, CashFinancial, Identity, and LegacyImport. Controllers only bind requests and apply endpoint permissions; `ReportsService` aggregates in PostgreSQL and emits explicit DTOs. Reports never writes operational facts.

Use the central metric dictionary at `docs/modules/reports-analytics/03_METRIC_DICTIONARY.md` before changing formulas or labels. Keep operational, historical source-evidence, and reconciled continuity populations distinct. Leave unsupported metrics unavailable rather than inferring accounting rules.

Permission boundaries: operational, finance, employee, migration evidence, and export each use their dedicated report permission. New queries must have bounded period/row limits, exact decimal outputs, stable ordering, audit export metadata, and integration coverage on disposable PostgreSQL.
