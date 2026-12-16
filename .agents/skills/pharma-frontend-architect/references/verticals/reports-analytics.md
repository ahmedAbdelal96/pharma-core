# Reports and analytics reference

Use `docs/modules/reports-analytics/03_METRIC_DICTIONARY.md` as the implemented formula and label contract. The Reports page is Arabic-first RTL at `/reports` and composes shared `KpiCard`, `DataTable`, `MoneyDisplay`, `SearchField`, Card, and standard controls.

The operational dashboard is permissioned separately from financial balances, employee attribution, migration evidence, and export. Do not load restricted summaries until the current user's effective permission is present; the backend remains authoritative.

Keep dates from the API and filters in UTC semantics. Preserve exact decimal values as strings and format them using `MoneyDisplay`; never convert report money to JavaScript `Number` or recompute totals in the browser. Chart height may use a server-provided percentage; it is presentation-only.

Keep operational transactions, source legacy evidence, and reconciled continuity visibly separate. A missing measure is unavailable with its reason, never a fabricated zero. Do not show profit, cost, discount, reorder, valuation, or mixed-unit sales quantity unless the metric dictionary gains a verified formula and tests.

CSV export uses `apiClient.download` with user activity and an explicit report export permission. Keep filename/content handling local to the service/page; do not issue raw fetch in the component. The API audits export metadata, guards spreadsheet formulas, applies the same date filters as the report, and returns an error when the row ceiling is exceeded.
