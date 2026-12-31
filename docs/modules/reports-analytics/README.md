# Reports & Analytics

The R5 slow-moving inventory report reads current sellable positions from Inventory and posted operational sale lines from Sales. It separates no verified operational sales history from products with prior sales but none during the selected 30/60/90-day period. Legacy sales evidence is not operational demand.

**Architecture status:** R0 specification approved; implemented in slices R1–R17 (R8 owner dashboard, R9 sales, R10 customers, R11 suppliers/purchases, R12 products, R13 inventory, R14 finance, R15 profitability/operating/bridge, R16 employees/audit/quality, R17 acceptance parity/reconciliation/performance).
**Runtime status:** 47 registered reports, each with route, endpoint, CSV/XLSX/PDF/print, URL filters and saved views — see [report catalog](04_REPORT_CATALOG.md).

## Authoritative documents

- [R0 reporting architecture and business metrics](R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md) — original product decisions and architecture (its 23-report catalog and R1–R7 roadmap are superseded by the 47-report catalog and R8–R17 slices).
- [Central metric dictionary](03_METRIC_DICTIONARY.md) — stable metric IDs, formulas, grain, date, unit, sign, permission, precision, availability and examples.
- [Report catalog (R17)](04_REPORT_CATALOG.md) — every registered report, route, permissions, formats and sensitive-export rule.
- [Legacy reporting evidence](01_LEGACY_REPORTING_EVIDENCE.md) — dated read-only source populations and their verified/inferred/unknown semantics.

The R0 specification supersedes the former separate discovery, UX, security, performance and acceptance notes. Implementation agents should not repeat discovery or adopt obsolete “wait for report approval” language. Missing domain facts stay unavailable individually and do not block independent verified reports.

## Current runtime slice

`/reports` is the reports center organized by owner questions; `/reports/dashboard` is the owner dashboard and `/reports/alerts` the owner alert center, both drilling into the same detail reports with the same numbers. Historical records remain read-only source evidence, never operating numbers.

Report formula changes must update the metric dictionary, source-domain contract, reconciliation tests and all consumer surfaces together. R0 was the architecture/documentation phase; R1–R17 implemented the workflows.

Salary facts remain separated: an agreed monthly employee obligation is not paid expense or cash flow. Salary reporting sources approved obligations from Employees and actual posted/reversed salary expenses from CashFinancial, reconciles the two by employee/month, and never counts the obligation and payment as two expenses.
