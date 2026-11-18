# 06 — Employee & Actor Integration: Identity ↔ Employees Boundary

**Document status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
**Authors:** product-ux agent
**Date:** 2026-11-18
**Applies to:** PharmaCore Identity Module + Employees Module

---

## 1. Purpose

This document defines the ownership boundary between the **Identity module** and the **Employees module**, specifies the single allowed cross-module link, enumerates every valid lifecycle scenario, and establishes the invariants for historical actor attribution in business transaction records.

---

## 2. Module Ownership Summary

### 2.1 Employees Module — Owns

| Concern | Entity / Field |
|---|---|
| Employee master data | name (AR/EN), gender, birth date, contact details, address, national ID |
| Employment metadata | hire_date, work_date, departure_date, employment status (active/inactive/retired) |
| Organisational position | job_id → Jobs table (FK within Employees domain) |
| Payroll parameters | salary_type, basic_salary, additional_salary, advance, absence_deduction |
| Display profile | emp_code, emp_name_ar, emp_name_en |
| Operational flags | (migrated from legacy) max_disc_per, max_disc_money, numof_customer |
| Link to system account | `user_account_id` (UUID, nullable FK → `user_accounts.id`) |

### 2.2 Identity Module — Owns

| Concern | Entity / Field |
|---|---|
| Login credential holder | `user_accounts` (id, username, display_name, status) |
| Credential storage | `user_credentials` (password_hash, algorithm, change flag, changed_at) |
| Authentication decisions | login attempt validation, lockout policy enforcement |
| Sessions | `user_sessions` (id, user_account_id, token_hash, workstation, created_at, last_seen_at, revoked_at) |
| Roles | `roles` (system/custom) |
| Permission assignments | `user_role_assignments`, `role_permissions` |
| Authorization decisions | permission resolution, privilege escalation checks |
| Legacy traceability | Preserved on the Employees/LegacyImport mapping (`legacy_employee_id` `bigint`); it is not a UserAccount column |

### 2.3 What Employees Module May NOT Read

The Employees module **must never** directly query or join to:

- `user_credentials` — password hashes, algorithms
- `user_sessions` — session tokens, last-seen timestamps
- `user_role_assignments` — permission data
- `role_permissions` — permission data
- Any Identity internal table beyond the public read contract (§4)

---

## 3. The Cross-Module Link

```
employees.user_account_id  ──nullable FK──▶  user_accounts.id
legacy_import.employee_mapping.legacy_employee_id  ──mapping evidence──▶  employees.legacy_employee_id
```

### Direction

**Employee is the dependent.** The FK lives in the `employees` table, pointing into Identity.
Identity does NOT hold a FK back to Employees (dependency inversion — Identity is upstream).

### Nullability

| Scenario | `employees.user_account_id` | Meaning |
|---|---|---|
| Employee with account | UUID | Active or historic system access |
| Employee without account | NULL | Valid — HR record only |
| UserAccount (no employee) | — | No FK in employees → standalone technical/admin account |

---

## 4. Public Cross-Module Read Contract

The Employees module may resolve display information about a linked account via a **public read-only contract** exposed by the Identity module. This is never a direct table join in production code.

```csharp
// Identity module exposes (IIdentityPublicReadService):
public record UserAccountSummary(
    Guid Id,
    string Username,
    string DisplayName,
    string Status // Active | Suspended | Deactivated; authentication lockout is separate
);

Task<UserAccountSummary?> GetUserAccountSummaryAsync(Guid userAccountId);
```

- Registered via Identity's `DependencyInjection.cs`.
- Employees module depends on `IIdentityPublicReadService`, not on any Identity internal service or DbSet.
- Returns only: `id`, `username`, `display_name`, canonical `status`.
- **Never returns:** password hash, session token, permission list, role assignments.

---

## 5. Lifecycle Scenarios

### Scenario 1 — Employee Without UserAccount (Valid)

```
employees.id = 7
employees.emp_name_ar = "أحمد رضا"
employees.user_account_id = NULL
```

- Employee can be created, updated, and appear in HR reports.
- No login is possible.
- Transaction records for this employee that pre-date system migration reference `legacy_employee_id` only.
- **No action required in Identity module.**

---

### Scenario 2 — UserAccount Without Linked Employee (Valid)

```
user_accounts.id = "a1b2..."
user_accounts.username = "it_admin"
```

- Exists for technical administrators, IT accounts, automated service accounts.
- No entry in `employees` table.
- Fully valid and must be supported.
- Authorization operates solely on roles and permissions — no employee context required.

---

### Scenario 3 — Employee Retirement → UserAccount Suspended

```
Trigger: Employees module marks employees.status = 'retired'
         (or departure_date set + admin action)

Required outcome:
1. Employees module raises domain event EmployeeRetired { EmployeeId, UserId? }
   (if user_account_id is not null)
2. Employees calls the approved Identity lifecycle contract → sets the linked account status to 'Suspended'
3. Identity module revokes all active sessions for that account
4. Identity module writes audit log: "account disabled — employee retirement"
5. Historical transaction records referencing this user_account.id are PRESERVED
   (FK not cascaded, no nulling, no substitution)
```

> [!IMPORTANT]
> The disable is triggered by admin action or event — **never automatically** without an audit trail entry. Historical records are immutable.

---

### Scenario 4 — UserAccount Suspended → Employee Record Unaffected

```
Admin suspends user_accounts.id = "a1b2..." via Identity admin UI.
Result:
  - user_accounts.status = 'Suspended'
  - All sessions revoked
  - employees.id = 7 record: UNCHANGED
  - employees.employment_status still 'active' (HR data independent)
  - employees.user_account_id still = "a1b2..." (link preserved for history)
```

HR and payroll operations continue unaffected. Only system login is blocked.

---

### Scenario 5 — Employee Re-hire

```
Employee previously had: employees.user_account_id = "old-uuid"
  → user_accounts{old-uuid}.status = 'Suspended' (from retirement)

Re-hire process:
1. Employees module: departure_date cleared, status = 'active'
2. Admin creates NEW UserAccount via Identity admin UI
3. Employees module: user_account_id updated to new UUID
4. OLD user_account preserved in user_accounts with status = 'Suspended' or 'Deactivated' according to the approved closure decision (audit trail)
5. OLD user_account NOT reactivated — ever
```

> [!CAUTION]
> Re-activating an old account bypasses the full re-hire security review (new temp password, role reassignment, fresh session). The old account must remain disabled. A new UUID is the correct record.

---

### Scenario 6 — Job Change → No Automatic Role Change

```
employees.job_id changed from 3 (Pharmacist) to 5 (Cashier)
Result in Identity module: NOTHING automatic
```

- Roles in Identity are **not derived** from job_id. They are explicitly assigned.
- A job change must trigger a **manual admin review** of role assignments.
- The system may raise a notification to the admin, but it must not auto-modify permissions.
- **Rationale:** Auto-role changes create audit gaps and privilege escalation risks. Pharmacy regulatory compliance requires deliberate authorization.

---

## 6. Historical Transaction Attribution

### 6.1 Legacy Transactions (Pre-migration)

| Legacy field | Type | Meaning |
|---|---|---|
| `insert_uid` | varchar(20) | String representation of `emp_id` decimal |
| `update_uid` | varchar(20) | String representation of `emp_id` decimal |
| Decimal emp_id in bill headers | decimal | Direct employee reference |

**Migration mapping:**
- `insert_uid` / `update_uid` → preserved in staging as `legacy_employee_id_str`
- Resolved to PharmaCore `user_account_id` only where a confident mapping exists
- Unresolved entries preserved with `legacy_employee_id_str` and `resolved_user_account_id = NULL`

### 6.2 New PharmaCore Transactions

```sql
-- Pattern applied in ALL business modules (Sales, Purchases, Inventory, Cash):
created_by_user_id  UUID  NOT NULL  REFERENCES user_accounts(id)
  ON DELETE RESTRICT
  ON UPDATE CASCADE
  -- NO ON DELETE CASCADE — actor UUID must survive account lifecycle events

updated_by_user_id  UUID  NOT NULL  REFERENCES user_accounts(id)
  ON DELETE RESTRICT
  ON UPDATE CASCADE
```

### 6.3 Invariants for Actor References

| Rule | Enforcement |
|---|---|
| Actor UUID is NEVER nulled after account disable | FK ON DELETE RESTRICT |
| Actor UUID is NEVER replaced with a sentinel ("deleted", "unknown") | Application-level invariant |
| Actor UUID is NEVER removed from historical records | No cascade delete; migrations must not null these |
| Suspended/deactivated account's UUID still resolves for display | `IIdentityPublicReadService` returns canonical `Status` + `DisplayName` |

### 6.4 Display Resolution for Disabled Accounts

When a business module displays a transaction actor and the account is disabled:

```
Display: "محمد عادل (حساب موقوف)"
         [display_name] + badge: "موقوف"
```

Do NOT display: "مستخدم محذوف" or "غير معروف" — the account exists, it is disabled, its identity is auditable.

---

## 7. Lifecycle Contract (Employees → Identity)

The Employees module invokes a narrow in-process lifecycle contract owned by Identity. No queue, broker, or speculative event infrastructure is required for this boundary.

```csharp
// Invoked by Employees module after an authorized lifecycle change:
public record EmployeeStatusChangedContract(
    Guid EmployeeId,
    long? LegacyEmployeeId,
    Guid? LinkedUserAccountId,
    EmployeeStatusChange Change  // Retired | Suspended | Reactivated
);

// Handled by Identity module:
// If Change == Retired || Change == Suspended:
//   → set linked user_account status to Suspended/Deactivated (if linked)
//   → revoke all sessions
//   → write audit log
// If Change == Reactivated:
//   → NO automatic account re-enable (must be manual admin action)
```

> [!NOTE]
> Identity never calls back into Employees for lifecycle changes. The Employees module is upstream of Identity for HR events, but Identity is upstream for authentication decisions. There is no circular dependency.

---

## 8. Summary Table

| Situation | Employees Action | Identity Action |
|---|---|---|
| New hire (account needed) | Set `user_account_id` after account created | Create UserAccount, assign role, set temp password |
| New hire (no account needed) | `user_account_id = NULL` | Nothing |
| Retirement | Mark retired → raise event | Disable account, revoke sessions, audit log |
| Account disabled by admin | No change | Disable account, revoke sessions, audit log |
| Re-hire | Update `user_account_id` to new UUID | Create new UserAccount |
| Job change | Update `job_id` | No automatic action — admin notified |
| Password reset | No involvement | Reset credential, set must_change_on_next_login |
| Session revoke | No involvement | Revoke session(s) |
