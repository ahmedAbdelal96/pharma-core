# 04 — Employee Identity and Security Integration

**Status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED

## Contract

Employees may consume a typed, read-only Identity contract exposing account-link state and permitted status summary. Identity remains the only owner of credentials, login, sessions, roles, direct grants, and permission evaluation. Employees must not duplicate permission tables or call the database directly for authorization.

On employment suspension/deactivation, the owning service requests Identity to suspend/deactivate the linked account according to the approved lifecycle policy and revoke active sessions. The operation is idempotent and audited. A failed Identity transition blocks the final state change unless an explicitly designed pending state is approved.

Account provisioning is a handoff, not an Employees write-through: Employees supplies the selected employee identity and receives a typed result containing the linked account ID/status. Identity owns username normalization, credential enrollment, password reset, role assignment, direct grants/denials, and session revocation. Employees never receives a password hash or session token.

Historical transactions retain their original legacy actor ID and resolved target account when one exists. An employee's later account change cannot change historical authorship. `EMP_CONTROL` is evidence only; it cannot seed roles or direct grants.

Security-sensitive screens use the canonical catalog, including `employees.list.view`, `employees.detail.view`, `employees.sensitive.view`, and `identity.users.disable`. Unknown or unmapped permission-like labels are reconciled centrally and are not runtime capabilities.
