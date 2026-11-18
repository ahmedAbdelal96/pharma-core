# 02 — Identity, Jobs, and Lifecycle

**Status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED

## Ownership boundary

Employees owns the human employment record, job reference, display/profile fields, and employment lifecycle. Identity owns `UserAccount`, credentials, sessions, roles, permission grants, and security audit. A legacy job is not a role and never grants access automatically.

The actual scaffolded relationship is the canonical relationship:

`employees.user_account_id -> user_accounts.id`, optional one-to-one, unique when present, `ON DELETE SET NULL`.

An employee may be HR-only. An account may exist without an employee (for example, a controlled system/admin account). There is no second current reverse foreign key. Historical actor links belong in immutable audit/migration evidence.

## Target lifecycle

Use one explicit employee status contract: `Active`, `Locked`, `Suspended`, or `Deactivated`. The meaning of legacy `active`/`deleted` is not yet verified; preserve both raw values and require an owner-approved mapping. Employment retirement does not erase the employee or rewrite historical attribution.

Retirement calls an Identity-owned contract to suspend the linked account and revoke its sessions. A job change does not automatically add, remove, or escalate roles. Rehire requires a new account or explicit owner-approved review; it must never rewrite old actor history.

## Open decisions

- Which five legacy employees receive accounts (D-ID-07).
- Meaning and target mapping of raw lifecycle flags.
- Whether `Locked` is an employment state or only an account state; the two must not be conflated in implementation.
