# Reports and analytics reference

Use `docs/modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md` and `03_METRIC_DICTIONARY.md` as the approved report catalog, UX, formula, permission, date, and availability contracts. `/reports` currently contains an initial dashboard only; implement the R1–R7 roadmap without treating the existing screen as full coverage. Keep the Reports Center separate from the compact neutral top navigation; contextual module links open the same report definition with authorized filters.

The operational dashboard is permissioned separately from financial balances, employee attribution, migration evidence, cost, and export. Do not load restricted queries until the user's effective permission is present; backend authorization remains authoritative. Apply owner-domain access and store scope to every report, total, chart, export and drilldown.

Use `usePharmacyTime()` for business-date defaults and show the configured pharmacy timezone. Send inclusive business-date filters; the backend converts them through `IPharmacyCalendar`. Preserve exact decimal/rational values as strings and format them with shared display components; never convert report money or quantities to JavaScript `Number` or recompute totals in the browser. Chart geometry may use server-provided percentages only as presentation data.

Keep operational transactions, source legacy evidence, and reconciled continuity visibly separate. Show known zero, unknown, partial, unavailable, and forbidden as different states. Do not show cost/COGS/profit, discounts, overdue, reorder, valuation, or mixed-unit sales quantities unless the metric dictionary and owning-domain contract establish them.

Compose the shared report workspace from `PageHeader`, `FilterBar`, searchable `Combobox`, `DataTable`, `Pagination`, `MoneyDisplay`, `PackQuantityDisplay`, `EmptyState`, `ErrorState`, and standard tokens. Show whole-filter totals separately from current-page totals. Preserve report ID, filters and date through entity drilldown/back navigation. Saved views contain only revalidated report filters and presentation choices, never result data or arbitrary query logic.

CSV export uses `apiClient.download` with user activity and the underlying report/data permissions plus explicit export permission. Keep file handling in the service; do not issue raw fetch in components. The API audits export metadata, guards spreadsheet formulas, uses the same filters and scope as the screen, and rejects oversize ranges rather than truncating.
