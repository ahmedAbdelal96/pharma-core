# Identity Foundation Implementation and Verification

**Evidence date:** 2026-11-18
**Scope:** Identity, roles, permissions, employee-account link, sessions, bootstrap, audit
**Source of truth:** PostgreSQL target plus the dated legacy evidence package; no live legacy connection was used.

## Implemented contracts

- `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me`, password change, session listing/revocation.
- First-install `IBootstrapService` and `--bootstrap` command; initial OWNER is forced to change the temporary credential.
- `RequirePermission` policy attributes and dynamic permission policy provider. Missing permission denies; direct deny beats direct grant and roles.
- User administration, role/permission catalog, direct override editor, and paged audit query APIs.
- React Identity module with typed API services, cookie credentials, route guards, account/password/session/user/role/audit screens.

## Legacy-to-target decision evidence

| Legacy evidence | Classification | Target decision | Preservation/reconciliation rule |
|---|---|---|---|
| `user_login` username/login identity | VERIFIED as an existing identity source in the isolated profile | `user_accounts.username` plus normalized unique key | Preserve source username as a migration candidate; collisions are rejects, never silent merges. |
| `Employee`/employee identifier | VERIFIED for the reviewed employee evidence | `employees.legacy_employee_id`; optional `employees.user_account_id` | Employee identity is preserved independently; account linking is explicit and reversible. |
| `Jobs` job titles | VERIFIED as organizational data, not authorization | Employees job reference remains separate from Identity roles | No automatic role grant from a legacy job title. |
| `EMP_CONTROL` flags | VERIFIED as opaque legacy control fields; meaning is not proven per flag | Evidence-only JSON/staging disposition | No permission is granted from a flag. Field-level mapping requires future owner evidence. |
| Legacy password/pass values | UNKNOWN/untrusted security semantics | Not migrated; new ASP.NET PasswordHasher credential | Controlled enrollment/reset only; no hash compatibility shortcut. |
| Legacy historical actor references | INFERRED where joins are present in the reviewed relationship evidence | Preserve source actor/employee identifiers in migration evidence and audit lineage | Unmatched or ambiguous actors remain visible rejects/deferred records. |
| Legacy sessions | UNKNOWN as a safe credential/session format | No session reuse; new opaque session token hashes only | Historical session counts may be evidence, never active authentication. |

## Reconciliation evidence

The real PostgreSQL integration suite verifies: forward migration chain; legacy employee source-key preservation; user/role/permission/employee relationships; unique identity constraints; one-time bootstrap; forced password change; permission grant/deny precedence; session cookie authentication; logout replay rejection; and security audit presence without password material. The test database is isolated UTF-8 PostgreSQL and contains synthetic records only.

No real pharmacy records, database backups, passwords, tokens, or production connection strings are part of the repository or test evidence.

## Remaining decisions

The foundation does not decide which of the legacy employees receive active accounts, how future supervisor POS override tokens work, or when a final legacy cutover is authorized. Those decisions remain owned by the product/security/migration review and are not represented as normal user permissions.
