# Reports & Analytics

The R5 slow-moving inventory report reads current sellable positions from Inventory and posted operational sale lines from Sales. It separates no verified operational sales history from products with prior sales but none during the selected 30/60/90-day period. Legacy sales evidence is not operational demand.

**Architecture status:** R0 implementation specification approved.
**Runtime status:** Initial dashboard/read-only endpoints exist; the complete catalog/workspaces are planned in R1–R7.

## Authoritative documents

- [R0 reporting architecture and business metrics](R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md) — product decisions, current data capability, 23-report catalog, architecture, UX, security, reconciliation and roadmap.
- [Central metric dictionary](03_METRIC_DICTIONARY.md) — stable metric IDs, formulas, grain, date, unit, sign, permission, precision, availability and examples.
- [Legacy reporting evidence](01_LEGACY_REPORTING_EVIDENCE.md) — dated read-only source populations and their verified/inferred/unknown semantics.

The R0 specification supersedes the former separate discovery, UX, security, performance and acceptance notes. Implementation agents should not repeat discovery or adopt obsolete “wait for report approval” language. Missing domain facts stay unavailable individually and do not block independent verified reports.

## Current runtime slice

The existing `/reports` route is one operational dashboard with server-owned sales/receipt/return and inventory summaries plus permissioned financial, employee, migration and CSV endpoints. The live database baseline has no modern sale/purchase/receipt/movement rows; historical records remain read-only source evidence. See the R0 data baseline before interpreting empty dashboards.

Report formula changes must update the metric dictionary, source-domain contract, reconciliation tests and all consumer surfaces together. R0 is an architecture/documentation phase; R1–R7 implement the specified workflows.

R3 salary facts remain separated: an agreed monthly employee obligation is not paid expense or cash flow. Future salary reporting must source approved obligations from Employees and actual posted/reversed salary expenses from CashFinancial, reconcile the two by employee/month, and never count the obligation and payment as two expenses.
