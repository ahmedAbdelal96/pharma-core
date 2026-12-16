# Security, Export, and Permissions

- Operational sales and inventory: `reports.operational.view`.
- Confirmed account and counterparty balances: `reports.financial.view`.
- Employee attribution: `reports.employee.view`.
- Legacy refresh/evidence coverage: `reports.migration.view`.
- Sales CSV export: `reports.export.standard`.

Backend permission checks are authoritative. Operational DTOs do not contain financial values. Employee endpoint returns current PharmaCore display names and posted-document aggregates only; it does not expose customer contact details, credentials, permission state, or legacy passwords.

Sales CSV is capped at 10,000 posted invoices and rejects a larger range with an actionable response. Fields are quoted and values that could be interpreted as spreadsheet formulas are prefixed safely. An allowlisted audit event records the actor, module/action, date range reason, and report resource; it does not record exported rows. CSV is standard UTF-8 with BOM and uses the same UTC date bounds as the report.

Historical legacy evidence remains permissioned by its owning modules and is not merged into live balances or sales totals.
