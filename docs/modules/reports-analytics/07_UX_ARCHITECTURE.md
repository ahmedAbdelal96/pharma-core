# Reports UX

The Arabic RTL `/reports` route uses the existing top navigation, shared KPI cards, cards, DataTable, search, and date inputs. It offers a custom UTC date range and daily/weekly/monthly sales grouping. Dashboard states distinguish query error, no activity, and loaded measures. Printing uses the browser print layout; sales CSV is an explicit user action.

Financial and migration panels load only when the matching effective permission exists. Employee activity requires `reports.employee.view`. Labels state position counts and source/date distinctions. Unavailable profit, reorder thresholds, and legacy business dates are explained rather than replaced with decorative chart values.

Drill-down links open existing invoice, legacy-sales, inventory, and migration screens. The dashboard does not expose raw legacy JSON or convert legacy insertion timestamps into business dates.
