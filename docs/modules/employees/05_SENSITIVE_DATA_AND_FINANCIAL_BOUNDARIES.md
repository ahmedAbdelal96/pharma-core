# 05 — Sensitive Data and Financial Boundaries

**Status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED

## Sensitive source fields

Salary/basic salary, additional salary, absence money, cash advance, commission values, discount limits, national identity/card fields, private contact/address fields, and raw credential-related fields are sensitive. Lists return only the minimum operational fields. Detail and export require field-level authorization; omitted fields are not replaced with fake or unexplained defaults.

The target Employees module may expose approved read projections for sensitive fields under `employees.sensitive.view`. It does not own cash balances, customer debt, payables, ledger effects, or payroll posting. Employees cannot modify CashFinancial balances or interpret the zero-population legacy payroll tables as proof that a payroll feature exists.

Legacy `Employee.pass` is never migrated. Raw sensitive values belong only in protected, access-controlled migration staging when a documented preservation decision requires them; this profiler selected no such values.

## Boundary checks

- Sensitive reads are server-authorized and audited.
- Exports require an explicit sensitive-export capability and scope.
- Logs, URLs, errors, and client state never contain passwords or unnecessary personal data.
- Compensation semantics remain UNKNOWN until the responsible product/finance owner approves them.
