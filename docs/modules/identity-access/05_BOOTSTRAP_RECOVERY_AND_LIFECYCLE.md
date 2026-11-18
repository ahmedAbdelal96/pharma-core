# 05 — Bootstrap, Recovery & Account Lifecycle

**Module:** Identity & Access Management
**Document status:** APPROVED DESIGN
**Authors:** Security Bootstrap & Lifecycle Architect (swarm)
**Last updated:** 2026-11-18

---

## 1. Purpose

This document specifies:

1. How the first administrator account is created securely (bootstrap).
2. How the system recovers from lost credentials or catastrophic failure.
3. The full lifecycle states for every `UserAccount`.
4. How `UserAccount` lifecycle integrates with the `Employee` entity.

---

## 2. Administrator Bootstrap — Option B: CLI Seed (SELECTED)

### 2.1 Rationale for CLI Seed

| Concern | Web-endpoint approach | CLI Seed (selected) |
|---|---|---|
| Exposure surface | Public HTTP endpoint | Server console only |
| Credential in transit | Yes (over network) | No — printed to console |
| Accidental re-trigger | High (endpoint always present) | Low — table-empty guard |
| Auditability | Depends on logging config | Console-only; audit entry written |
| Physical access requirement | No | Yes (server room / RDP) |

CLI Seed requires the Windows operator to have physical or authenticated remote access to the server console — the same level of trust required to start the application at all.

---

### 2.2 Invocation

```
# Minimal (normal first run)
dotnet run -- --seed-admin --username <name>

# Production binary
dotnet PharmaCore.Api.dll --seed-admin --username <name>

# Force reinstallation (data loss)
dotnet PharmaCore.Api.dll --seed-admin --username <name> --force --confirm-data-loss
```

> [!IMPORTANT]
> `--seed-admin` is a **startup argument**, not a web API endpoint. It is processed during application startup, before the HTTP listener is opened, and the process exits after completion.

---

### 2.3 Guard Condition — Table-Empty Check

```
IF COUNT(*) IN user_accounts = 0
    → Proceed with bootstrap
ELSE
    → EXIT with error:
      "نظام الهوية مهيأ بالفعل. استخدم إدارة المستخدمين لإضافة حسابات جديدة."
      (exit code 1)
```

**Force flag (`--force --confirm-data-loss`):**
- Requires BOTH flags to be present simultaneously.
- If `--force` appears alone: exits with error "أضف --confirm-data-loss لتأكيد حذف البيانات."
- When both flags present on non-empty DB: truncates `user_accounts`, `user_sessions`, `user_credentials`, and `role_assignments` tables (not audit log — preserved), then proceeds with fresh bootstrap.
- Use case: reinstallation / disaster recovery on a known-empty-but-not-actually-empty database.

> [!CAUTION]
> `--force --confirm-data-loss` is **destructive**. It is documented only in the operations manual. It must never be run on a live production database with real pharmacy transactions. Confirm with a database backup before use.

---

### 2.4 Generated Output

| Step | Action |
|---|---|
| 1 | Open PostgreSQL transaction with **SERIALIZABLE** isolation |
| 2 | Acquire **advisory lock** `pg_advisory_xact_lock(pharmacore_bootstrap_lock_id)` |
| 3 | Re-check `COUNT(*) = 0` inside the transaction |
| 4 | Generate a **cryptographically random 12-character temporary password** |
| 5 | Hash password with **BCrypt, work factor 12** |
| 6 | Insert `UserAccount` row with `role = OWNER`, `must_change_on_next_login = true`, `status = Active` |
| 7 | Insert `UserCredential` row with BCrypt hash |
| 8 | Write audit log entry (no password in log — see §2.6) |
| 9 | **Print to console ONCE** (stdout): |

```
=============================================================
  PharmaCore — إعداد المدير الأول
=============================================================
  اسم المستخدم   : <username>
  كلمة المرور المؤقتة: <GENERATED_PASSWORD>

  احتفظ بكلمة المرور في مكان آمن الآن.
  لن تُعرض مرة أخرى ولن تُحفظ في أي سجل.
  يجب تغيير كلمة المرور عند أول تسجيل دخول.
=============================================================
```

| 10 | Commit transaction |
| 11 | Process exits with code 0 |

**Password generation constraints:**

- 12 characters minimum
- At least 1 uppercase letter (A–Z)
- At least 1 lowercase letter (a–z)
- At least 1 digit (0–9)
- Source: `RandomNumberGenerator.GetBytes()` (cryptographically secure, .NET BCL)
- Character pool: `A-Z a-z 0-9` (deliberately excludes ambiguous/special chars for legibility at first login)

> [!NOTE]
> The temporary password is printed **exactly once** to `stdout`. It is **not** written to any log file, any application log sink (Serilog, file, database), or any audit record. The audit entry records only "Bootstrap admin created by console operator" with the username and timestamp.

---

### 2.5 Race Condition Protection

Two concurrent bootstrap executions are impossible in practice (single console), but the implementation defends against it anyway:

1. **PostgreSQL advisory lock** (`pg_advisory_xact_lock`) is acquired at step 2. Only one transaction holds it at a time.
2. **Serializable isolation** ensures no phantom reads between the guard check and the INSERT.
3. **UNIQUE constraint** on `user_accounts(username)` provides a final hard stop — if two transactions somehow both passed the guard, the second INSERT fails with a unique constraint violation and the transaction rolls back.

The advisory lock ID must be a stable constant declared in the codebase:

```csharp
// Infrastructure/Database/BootstrapConstants.cs
public static class BootstrapConstants
{
    /// <summary>
    /// Stable PostgreSQL advisory lock ID for the admin bootstrap operation.
    /// Must never change between deployments.
    /// Value derived from: SELECT hashtext('pharmacore.bootstrap.seed_admin')
    /// </summary>
    public const long SeedAdminAdvisoryLockId = 1_234_567_891L; // replace with actual hashtext result
}
```

---

### 2.6 Audit Entry (Bootstrap)

```
security_audit_log INSERT:
  event_type    = 'BOOTSTRAP_ADMIN_CREATED'
  actor         = 'SYSTEM:console-operator'
  target_type   = 'UserAccount'
  target_id     = <new user_account_id>
  details       = { "username": "<name>", "role": "OWNER", "source": "cli-seed" }
  password_data = NOT PRESENT (never logged)
  created_at    = UTC now
```

---

### 2.7 Post-Bootstrap State

After bootstrap completes:

- `--seed-admin` flag on a **non-empty** `user_accounts` table is permanently inert — it exits with the guard error.
- No web endpoint for admin creation exists. Users are created via the Identity module UI by an authenticated OWNER or ADMIN.
- The first-run flow is: **CLI seed → login → forced password change → configure System Settings → create other users**.

---

## 3. Recovery Scenarios

### 3.1 Lost Administrator Password

**Precondition:** Server console access, database backup available.

```
Procedure:
1. Take a full database backup BEFORE proceeding.
2. Confirm with the pharmacy owner that all active sessions may be terminated.
3. Run: dotnet PharmaCore.Api.dll --seed-admin --username <name> --force --confirm-data-loss
4. Record new temporary password immediately.
5. Log in; complete forced password change.
6. Recreate other user accounts via Identity module UI.
7. Document incident in operations log.
```

> [!WARNING]
> `--force --confirm-data-loss` deletes all user accounts, sessions, and role assignments. It does **not** delete pharmacy transaction data, product records, inventory, sales, or the security audit log. Historical audit records are preserved.

### 3.2 Corrupted Database + Restore

```
Procedure:
1. Restore PostgreSQL from last good backup.
2. If user_accounts table is empty after restore:
   → Run normal seed: dotnet PharmaCore.Api.dll --seed-admin --username <name>
3. If user_accounts table is populated after restore:
   → System is operational; no seed needed.
   → If password unknown: use 3.1 procedure.
```

### 3.3 Multiple Administrators Required

The second administrator is created via the Identity module UI by the first (OWNER) account. No CLI seeding is used for subsequent accounts.

### 3.4 Hardware Failure / Disaster Recovery

Full disaster recovery procedure is documented in `docs/operations/DISASTER_RECOVERY.md` (to be authored by Operations team). Key identity-specific steps:

1. Restore PostgreSQL from off-site backup.
2. Verify `user_accounts` row count matches last-known state.
3. If table is empty (backup predates bootstrap): run CLI seed per §2.2.
4. If table is populated: system is operational; notify users to change passwords as a precaution.

---

## 4. System Settings Bootstrap Dependency

System Settings (permissions: `settings.profile.edit`, `settings.system.edit`) require an authenticated account with appropriate permissions to write.

**Ordering constraint:**

```
CLI seed → Login → Forced password change → Configure System Settings → Create other users
```

- No anonymous writes to System Settings are permitted in Production (System Settings study Option B confirmed).
- The admin account created by CLI seed has OWNER role, which grants all `settings.*` permissions.
- System Settings defaults (before first admin configures them) must be **safe/minimal** — no open permissions, no anonymous write windows.

---

## 5. Account Lifecycle States

### 5.1 State Machine

```
              [CLI seed / Admin creates account]
                            │
                            ▼
                        ┌────────┐
                        │ ACTIVE │◄─────────────────────────────────────────┐
                        └────────┘                                           │
                 │ Failed logins ≥ N    │ Admin action                       │ Admin unlocks
                 ▼                      ▼                                    │
           ┌──────────┐          ┌─────────────┐                            │
           │  LOCKED  │──────────│  SUSPENDED  │                            │
           └──────────┘  (not    └─────────────┘                            │
                │        same)         │ Admin reactivates ─────────────────┘
                │ Auto-unlock          │ Admin deactivates
                │ after timeout        ▼
                │ OR admin unlock  ┌─────────────┐
                └─────────────────│ DEACTIVATED │
                                  └─────────────┘
                                  (terminal — cannot authenticate)
```

### 5.2 State Definitions

#### ACTIVE
- **Description:** Normal operating state. The account can authenticate and act.
- **Sessions:** Valid and usable.
- **Transitions out:** → LOCKED (automatic, N failed logins) | → SUSPENDED (admin action) | → DEACTIVATED (admin action)

#### LOCKED
- **Description:** Temporary automatic lock triggered by repeated failed login attempts.
- **Trigger:** `failed_login_count ≥ 5` (configurable via System Settings).
- **Sessions:** Existing sessions remain valid (user is already logged in elsewhere). New authentications blocked.
- **Auto-unlock:** After 15-minute timeout (`locked_until` timestamp clears). OR explicit admin unlock.
- **User-visible message:** "تم تعليق حسابك مؤقتاً بسبب محاولات دخول متكررة. أعد المحاولة بعد 15 دقيقة أو تواصل مع المدير."
- **Transitions out:** → ACTIVE (timeout or admin unlock)

> [!NOTE]
> LOCKED is a protective automatic state, not a punitive one. It does NOT revoke existing sessions. An operator logged in at a POS terminal is not suddenly kicked out because someone tried to brute-force their account from another machine.

#### SUSPENDED
- **Description:** Admin-initiated disable. Immediate full revocation.
- **Trigger:** Admin action via Identity module UI (requires `identity.accounts.suspend` permission).
- **Sessions:** ALL active sessions revoked immediately upon suspension. `user_sessions` rows marked `revoked_at = now()`, `revoke_reason = 'account_suspended'`.
- **Authentication:** Blocked. Returns 401 with reason code `ACCOUNT_SUSPENDED`.
- **User-visible message:** "حسابك موقوف. تواصل مع مدير النظام."
- **Historical records:** Fully preserved. The account row remains. Audit trail intact.
- **Transitions out:** → ACTIVE (admin reactivation) | → DEACTIVATED (admin action)
- **Requires audit entry:** Yes — suspension event with actor and reason logged.

#### DEACTIVATED
- **Description:** Soft-delete equivalent. Terminal state for departed employees or permanently closed accounts.
- **Trigger:** Admin action (requires `identity.accounts.deactivate` permission).
- **Sessions:** ALL active sessions revoked immediately (same as SUSPENDED).
- **Authentication:** Permanently blocked. Returns 401 with reason code `ACCOUNT_DEACTIVATED`.
- **Username:** Reserved. Cannot be reused by a new account.
- **Historical records:** Fully preserved. The account row remains with `status = 'Deactivated'` and `deactivated_at` timestamp. All audit events, role assignment history, and transaction actor references remain intact.
- **Transitions out:** None. DEACTIVATED is a terminal state. It cannot be re-activated. (If a departed employee returns, a new UserAccount is created.)
- **Requires audit entry:** Yes — deactivation event with actor, reason, and timestamp logged.

### 5.3 State Database Columns

```sql
-- On user_accounts table
status               VARCHAR(20) NOT NULL DEFAULT 'Active'
                     -- CHECK (status IN ('Active', 'Locked', 'Suspended', 'Deactivated'))
failed_login_count   INT NOT NULL DEFAULT 0
locked_until         TIMESTAMPTZ NULL     -- NULL = not locked / lock has expired
suspended_at         TIMESTAMPTZ NULL
suspended_by         UUID NULL REFERENCES user_accounts(id)
suspended_reason     TEXT NULL
deactivated_at       TIMESTAMPTZ NULL
deactivated_by       UUID NULL REFERENCES user_accounts(id)
must_change_on_next_login BOOLEAN NOT NULL DEFAULT FALSE
```

### 5.4 Failed Login Counter Reset

| Event | Counter action |
|---|---|
| Successful login | Reset `failed_login_count = 0` |
| Account locked | `failed_login_count` frozen at trigger value |
| Account unlocked (timeout or admin) | Reset `failed_login_count = 0`, clear `locked_until` |
| Account suspended | `failed_login_count` preserved (informational) |

---

## 6. Employee ↔ UserAccount Lifecycle Integration

### 6.1 Relationship Cardinality

```
Employee (1) ──────────────── (0..1) UserAccount
```

- Not every Employee has a UserAccount (e.g., warehouse staff with no system access).
- Every UserAccount must reference an Employee (UserAccounts are not abstract system accounts — except the initial OWNER, which may reference a placeholder employee record or a distinguished system employee).
- The link is `user_accounts.employee_id → employees.id` (nullable for bootstrap OWNER).

### 6.2 Employee Retirement → UserAccount Suspension

When an employee is retired (HR action):

```
1. HR marks Employee.status = 'Retired' (or 'Inactive') in Employees module.
2. Identity module listener (or explicit HR→Identity API call) finds associated UserAccount.
3. If UserAccount.status = 'Active' or 'Locked':
   → Transition to SUSPENDED
   → Revoke all active sessions immediately
   → Write audit entry: 'Account suspended due to employee retirement'
4. UserAccount is NOT deleted. NOT deactivated (unless explicitly decided).
5. Employee record is preserved for HR/payroll history.
```

> [!NOTE]
> SUSPEND (not DEACTIVATE) is the right action for retirement, because the employee may need to be briefly reinstated, their historical records need intact actor references, and their account may need to be reviewed before final closure.

### 6.3 Employee Record Preservation

| Data | Preservation requirement |
|---|---|
| Employee row | NEVER deleted. Soft-delete only (`deleted = '1'` from legacy, or `status = 'Inactive'`). |
| UserAccount row | NEVER hard-deleted. Suspended or Deactivated. |
| Session history | Preserved in `user_sessions` with `revoked_at` timestamps. |
| Role assignment history | Preserved with `revoked_at` timestamps. Active roles removed on suspension. |
| Audit log entries | Preserved permanently. Append-only. |
| Transaction actor references | Preserved. `insert_uid`, `update_uid`, sale headers, purchase headers retain original employee IDs. |

### 6.4 Legacy Employee ID in Migrated Records

Historical transaction records migrated from the legacy SQL Server database use `legacy_employee_id` (the original `emp_id` decimal PK) as their actor reference — preserved as a migration-time annotation on transaction rows. The new UUID-based `user_account_id` is used for all PharmaCore-originated transactions. Cross-referencing is possible via:

```sql
-- Example: find all legacy sales attributed to a specific employee
SELECT s.*
FROM sale_headers s
WHERE s.legacy_insert_uid = :legacy_emp_id;

-- Find the modern UserAccount that corresponds (if migrated)
SELECT ua.*
FROM user_accounts ua
WHERE ua.legacy_employee_id = :legacy_emp_id;
```

### 6.5 Role Removal on Suspension

When a UserAccount is suspended:

1. All **active** `role_assignments` are soft-revoked: `revoked_at = now()`, `revoke_reason = 'account_suspended'`.
2. The role assignment history rows are **not deleted** — they remain for audit.
3. All **active** `user_sessions` are revoked immediately (§5.2 SUSPENDED).
4. If the account is later reactivated, roles must be **explicitly re-granted** by an admin — they are not automatically restored. This is intentional: the admin must consciously confirm the restored access scope.

---

## 7. Summary

| Topic | Decision |
|---|---|
| Bootstrap mechanism | CLI Seed (`--seed-admin`) — SELECTED |
| Bootstrap guard | Table-empty check inside serializable TX + advisory lock |
| Temp password delivery | Printed once to stdout; never logged |
| Temp password format | 12-char, uppercase + lowercase + digits, CSPRNG |
| Account states | Active → Locked → Suspended → Deactivated |
| Locked | Auto (5 failures, 15-min), sessions preserved |
| Suspended | Admin-manual, sessions revoked immediately, reversible |
| Deactivated | Terminal, sessions revoked, username reserved |
| Employee retirement | → Suspend UserAccount (not delete, not deactivate) |
| Historical records | Preserved at all lifecycle stages |
| Legacy transaction attribution | `legacy_employee_id` column on migrated rows |
