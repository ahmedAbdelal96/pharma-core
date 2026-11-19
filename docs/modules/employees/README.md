# Employees Module — Deep Discovery Package

**Status:** `IMPLEMENTED APPLICATION SLICE — MIGRATION IMPORT NOT YET AUTHORIZED`
**Evidence date:** 2026-11-18
**Owner:** Employees module
**Boundary:** Employees owns employment identity, job context, profile data, and employment lifecycle. Identity owns accounts, credentials, sessions, roles, and permissions.

This is a replacement-system discovery package. It is based on an aggregate-only, read-only LocalDB restore. The current assignment authorizes the Employees application slice only; it does not authorize importing the live legacy database, importing credentials, inventing job names, or automatic permission grants.

| Document | Purpose |
|---|---|
| [01 Legacy evidence and profiling](./01_LEGACY_EVIDENCE_AND_PROFILING.md) | Verified source counts, field presence, joins, and evidence classifications |
| [02 Identity, jobs, and lifecycle](./02_IDENTITY_JOBS_AND_LIFECYCLE.md) | Employee/account boundary and lifecycle decisions |
| [03 Product requirements and workflows](./03_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) | Pharmacy staff workflows and acceptance boundaries |
| [04 Identity and security integration](./04_IDENTITY_SECURITY_INTEGRATION.md) | Account, permission, session, and audit integration |
| [05 Sensitive data and financial boundaries](./05_SENSITIVE_DATA_AND_FINANCIAL_BOUNDARIES.md) | Field sensitivity and ownership of financial effects |
| [06 UX architecture](./06_UX_ARCHITECTURE.md) | RTL employee screens and complete UI states |
| [07 Backend, PostgreSQL, and contracts](./07_BACKEND_POSTGRESQL_AND_CONTRACTS.md) | Target contracts only; no implementation in this assignment |
| [08 Migration and reconciliation](./08_MIGRATION_AND_RECONCILIATION.md) | Deterministic migration, preservation, and reconciliation gates |
| [09 Risks, decisions, and readiness](./09_RISKS_DECISIONS_AND_READINESS.md) | Owner decisions and implementation gate |

## Implemented slice and compatibility decisions

- `employees` preserves the former `is_active` source flag as `legacy_is_active` through a forward `RenameColumn`; it is evidence only because legacy `active/deleted` operational meaning is `UNKNOWN`.
- `employment_status` is a separate controlled target lifecycle (`Active`, `Suspended`, `Retired`, `Deactivated`). The five profiled legacy employees are not auto-imported or auto-activated.
- `employment_status_source` distinguishes pre-existing rows (`Unknown`) from modern application-created rows (`Modern`); the status value on a pre-existing row is not interpreted as a verified legacy lifecycle mapping.
- `employee_jobs` preserves the legacy job identifier/code when a reviewed migration populates it. No synthetic job titles or rows are seeded because job-name semantics were not verified.
- Employees may exist without accounts. Account linking uses the Identity public summary/lifecycle contracts; passwords, hashes, sessions, roles, and permission rows are never exposed by Employees.
- Suspension, retirement, or deactivation of a linked employee suspends the Identity account and revokes its sessions in the same PostgreSQL transaction. Re-activating employment does not auto-reactivate the account or restore roles.
- Detail phone data is permission-gated and sensitive reads create audit events. Phone writes require the same sensitive permission and omitted update fields preserve their stored values; explicit null/empty values are intentional clears. History is read through the shared audit query boundary.

**Readiness verdict:** `APPLICATION SLICE IMPLEMENTED — LEGACY IMPORT AND STATUS MAPPING REMAIN OWNER-GATED`. Production import still requires a reviewed source-to-target run, staged raw flags/control data, reconciliation evidence, and explicit decisions for unresolved lifecycle semantics.
