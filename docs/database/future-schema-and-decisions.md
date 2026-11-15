# Proposed Future Schema and Unresolved Decisions

These are proposals and questions, not implemented tables or approved workflows.

## System Settings

1. Decide which operational settings are global installation settings versus future branch/store settings.
2. Define a typed setting catalog with owner, data type, validation, default, edit permission, effective date, and audit policy before adding any setting-value storage.
3. Decide whether pharmacy profile changes need an append-only change history or a general audit stream; do not create a generic audit table without a concrete event contract.
4. Confirm which `co_inf` fields are identity data, printer/configuration data, licensing data, or obsolete application flags.

## Users, roles, and permissions

1. Approve the permission naming convention and resource/action vocabulary.
2. Decide whether roles are global installation roles or scoped to a future store/branch; no branch scope is implemented now.
3. Choose the approved password hasher and authentication/token architecture later. Legacy `Employee.pass` values are never reusable credentials.
4. Define account lifecycle states, lockout policy, MFA requirements, session revocation, and security audit retention.
5. Decide whether a user can be linked to more than one employee over time; the current model allows at most one current employee link and preserves the employee if detached.

## Employees

1. Confirm whether employee code is mandatory for every new employee and whether it can change.
2. Decide whether names are stored as one display name or separate Arabic/Latin fields; the current foundation uses one display name to avoid inventing localization semantics.
3. Define privacy classification and retention for phone numbers and future sensitive identifiers.
4. Decide whether job/position is a controlled catalog. The legacy `Jobs` join is verified, but job meaning and lifecycle are not approved for this migration.
5. Keep payroll, attendance, salary, contract, commission, custody, and HR workflows in separate approved requirements.

## Legacy import

- No source rows are imported by this phase.
- Each future import source requires an approved target, source identifier mapping, duplicate policy, invalid-value policy, historical preservation rule, and reconciliation threshold.
- Product, stock, purchase, sales, customer, supplier, and financial data require separate domain approvals and should not be attached to the foundation migration.
