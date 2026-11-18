# Employees Module — Deep Discovery Package

**Status:** `READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`
**Evidence date:** 2026-11-18
**Owner:** Employees module
**Boundary:** Employees owns employment identity, job context, profile data, and employment lifecycle. Identity owns accounts, credentials, sessions, roles, and permissions.

This is a replacement-system discovery package. It is based on an aggregate-only, read-only LocalDB restore and does not authorize implementation, invented defaults, or automatic permission grants.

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

**Readiness verdict:** `READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`. No Employees APIs, entities, migrations, or UI are approved by this package.
