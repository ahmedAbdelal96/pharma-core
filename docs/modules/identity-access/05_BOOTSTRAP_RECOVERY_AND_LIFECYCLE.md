# 05 — Bootstrap, Recovery, and Account Lifecycle

**Document status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
**Last reviewed:** 2026-11-18
**Scope:** safe first-install bootstrap, non-destructive account recovery, lifecycle terminology, and Employee linkage

This document supersedes the previous recovery procedure. No normal recovery path may delete accounts, credentials, sessions, roles, permission history, employee links, or transaction attribution.

## 1. First-install bootstrap

Bootstrap is an out-of-band, one-time operational command executed before the HTTP listener opens. It is not account recovery and it is never available as a web endpoint.

Required guards:

1. Connect only to the configured PharmaCore PostgreSQL database; never to the legacy SQL Server database.
2. Acquire a stable PostgreSQL advisory transaction lock and use a serializable transaction.
3. Re-check the installation/bootstrap marker and the existence of any account inside the transaction.
4. Proceed only when the database is a genuinely uninitialized installation. A populated database, including one restored from backup, must fail closed.
5. Create exactly one initial OWNER account and its credential, audit the event, commit, and then make a temporary credential available through the approved operator channel.
6. Never print or log a temporary secret before commit. Do not put it in command-line arguments, environment variables, process titles, deployment output, or structured logs.
7. If the transaction fails, do not disclose a credential and do not claim bootstrap succeeded.

Bootstrap must not truncate or delete data. Database restore and disaster recovery must restore the existing identity state or stop for an explicit recovery procedure.

## 2. Administrator recovery — recommended procedure

### Recommendation: verified out-of-band recovery ticket with one-account credential reset

For the Windows pharmacy deployment, use a local operator procedure protected by verified owner/supervisor authority and a one-time recovery authorization file or code delivered through a separate trusted channel. The application process validates the authorization, resets only the named account credential, revokes that account's sessions, sets `must_change_on_next_login`, writes an audit event, and expires the authorization. It does not create an account, change roles, change employee links, or touch other users.

The procedure must require:

- verified operator identity and pharmacy-owner/supervisor approval;
- an explicit reason and target account;
- a pre-operation database backup or verified restore point without altering the live data;
- an advisory lock and transaction-level concurrency check;
- last-OWNER protection: the target cannot be the sole active OWNER for a destructive lifecycle action, and recovery cannot remove its OWNER role;
- synchronous revocation of all target-account sessions;
- append-only audit events for authorization, reset, session revocation, and completion/failure;
- one-time expiry and replay protection for the recovery authorization;
- no password or reset token in logs, arguments, process managers, screenshots, or output visible to unrelated operators.

The temporary credential is delivered only after a successful commit through the approved local operator handoff. If a secure handoff is unavailable, the operation fails closed and the owner follows the documented physical recovery runbook. A database administrator must not be able to silently reinitialize a populated database by starting the application with a flag.

### Rejected alternatives

| Alternative | Decision | Reason |
|---|---|---|
| `--seed-admin --force --confirm-data-loss` | REJECTED and removed | Deletes identities and security history and can destroy attribution |
| Public/anonymous reset endpoint | REJECTED | Becomes an account-takeover path on a pharmacy LAN |
| Reuse legacy password or hash | REJECTED | Encoding and security are unverified; violates migration security |
| Manual direct SQL password update | REJECTED as normal procedure | Bypasses authorization, audit, concurrency, and secret-handling controls |
| Restore an empty database then bootstrap | REJECTED for recovery | Can silently discard current users, roles, sessions, and history |

## 3. Lifecycle terminology

Use one explicit account lifecycle status, not a boolean plus an independent string that can disagree. Authentication lockout is a separate temporary guard:

| State/guard | Meaning | Authentication | Sessions |
|---|---|---|---|
| `Active` | Account may authenticate and act if authorized | Allowed | Valid until expiry/revocation |
| `Suspended` | Reversible administrative/security suspension | Blocked | All active sessions revoked synchronously |
| `Deactivated` | Terminal administrative closure | Permanently blocked | All active sessions revoked; record retained |

| `AuthenticationLockout` | Temporary automated brute-force protection represented by `failed_login_count` and `locked_until_utc` | Blocked until timeout or authorized unlock | Existing sessions remain unless a security response explicitly revokes them |

`Suspended` and `Deactivated` are account lifecycle states. `AuthenticationLockout` is not an employment state and is not a durable account lifecycle status. `must_change_on_next_login` is a credential policy, not an account state. Lockout fields must not be used to represent suspension.

The only permitted state transitions are:

- `Active → AuthenticationLockout` after the approved failed-login threshold;
- `AuthenticationLockout → Active` after timeout or authorized unlock;
- `Active → Suspended` after an audited authorized action;
- `Suspended → Active` after an audited reactivation review;
- `Active/Suspended → Deactivated` after an audited terminal closure;
- no transition out of `Deactivated`.

Thresholds and idle timeout remain owner decisions. Do not hardcode pharmacy policy from the discovery document.

## 4. Canonical Employee–Account relationship

The actual EF model already places the nullable unique FK on the Employees entity:

`employees.user_account_id → user_accounts.id ON DELETE SET NULL`

This remains the canonical current relationship because it matches the existing architecture and avoids adding a second live cross-module FK on `user_accounts`.

| Property | Decision |
|---|---|
| Direction | `Employee` owns the optional current link to `UserAccount` |
| Cardinality | Employee `0..1` current account; account `0..1` current employee through the unique FK |
| Nullability | `employees.user_account_id` nullable |
| Uniqueness | Partial unique index on non-null `user_account_id` |
| Employee without account | Valid; HR-only staff and historical employees remain usable |
| Administrative/system account | Valid without an Employee; no placeholder employee is fabricated |
| Retirement | Employee lifecycle and account lifecycle are separate; an approved operation may suspend/revoke the linked account |
| Replacement account | Current link changes only after audit and review; old account and its actor history remain retained |
| Rehire | Reuse employee identity only after duplicate review; account reactivation or a new account is an explicit Identity decision |
| Legacy mapping | Preserve `Employee.emp_id` separately as source identity; never infer an account from a legacy password or permission flag |

Historical account/employee associations are audit evidence, not a second current relationship. The eventual Identity history record stores account ID, employee ID snapshot, source/correlation ID, validity interval, actor, reason, and replacement decision. It is append-only and is not used to authorize the current request. Existing transaction actor references are never rewritten.

## 5. Last OWNER and concurrency invariants

- A transaction cannot disable, deactivate, or remove the OWNER role from the sole remaining active OWNER.
- Bootstrap and recovery acquire the same stable advisory lock and re-check state inside the transaction.
- Administrative edits use the Npgsql-supported `xmin` mapping described in document 09; no user-defined `xmin` column is created.
- An EF `DbUpdateConcurrencyException` becomes an explicit conflict response and requires the operator to reload; it is never silently overwritten.
- Account recovery affects only the named account and its sessions. Role assignments, employee links, security history, and transaction attribution are preserved.

## 6. System Settings dependency

First-install order remains: safe bootstrap → login → forced credential change → protected System Settings setup → authorized account provisioning. System Settings has no anonymous write window. Recovery does not bypass this authorization boundary.

## 7. Cutover approval trust anchor

The first cutover authorization does not use a special anonymous administrator or a permanent permission grant. The trust anchor is the one-time OWNER account created by the guarded out-of-band bootstrap in Section 1. A verified OWNER creates a run-bound approval artifact under the proposed cutover contract in the permission catalog; a distinct migration operator consumes it. The artifact is single-use, expiring, revocable, manifest-bound, and fully audited. Role assignment, direct overrides, account recovery, and database emptiness cannot create or extend it.

**Readiness:** READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED.
