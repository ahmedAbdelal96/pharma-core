# Legacy Identity Evidence — PharmaCore Identity Module

**Status:** VERIFIED AGGREGATE EVIDENCE — implementation blocked pending owner decisions
**Evidence date:** 2026-11-18 (restore: `PharmaCoreLegacyAnalysis_20261117`)
**Analyst:** legacy-analyst (swarm)
**Authority:** `docs/database/legacy-schema-inventory.md`

> [!IMPORTANT]
> This document corrects a documentation error in the previous `README.md`: `user_login` is **NOT** a credential store. It is a **login session history table**. See §3 below.

The safe profiler [`scripts/profile-legacy-identity.sql`](../../../scripts/profile-legacy-identity.sql) completed successfully against the exact LocalDB restore with 18 aggregate result sets. The database was `ONLINE` and `READ_ONLY`; no names, usernames, passwords, contacts, national IDs, workstation names, session identifiers, or individual transaction rows were selected.

---

## 1. Source Evidence Summary

### 1.1 Employee Table

| Attribute | Value |
|---|---|
| Row count (verified) | 5 |
| Column count | 55 |
| Primary key | `emp_id` (identity decimal) |
| Created | 2024-06-30 |
| Last modified | 2025-09-29 |

**Column inventory (55 columns, grouped by function):**

| Group | Columns |
|---|---|
| **Identity** | `emp_id` (PK, identity decimal), `emp_code` (varchar), `emp_name_ar` (varchar), `emp_name_en` (varchar), `emp_gender` (char, default '1') |
| **Employment** | `job_id` (decimal, FK-candidate → Jobs.job_id), `hire_date` (datetime), `work_date` (datetime), `birth_date` (datetime) |
| **Contact** | `mobile` (varchar), `home_tel` (varchar), `address` (varchar), `card_id` (varchar), `card_date` (datetime), `card_place` (varchar) |
| **Lifecycle** | `active` (char(1), default '1'), `deleted` (char, default '0') |
| **Credentials** ⚠️ | `username` (varchar(50), nullable), `pass` (varchar(50), nullable) |
| **Audit** | `insert_date` (datetime), `insert_uid` (varchar), `update_uid` (varchar), `update_date` (datetime) |
| **Compensation** | `salary_typ` (default 'month'), `basic_salary`, `more_salary`, `absence_money`, `cash_advance`, `emp_commission1` (float), `emp_commission2` (float) |
| **Discount limits** | `max_disc_per` (decimal), `max_disc_money` (money) |
| **Inline permission flags** | 20 columns — see §4 |
| **Sales / customer** | `emp_r_sale_date`, `emp_r_sale_bill_num` (int), `numof_customer` (int) |

**Key observations:**
- `emp_id` is a decimal identity — not an integer. Candidate FK in `user_login.u_id` and `EMP_CONTROL.emp_id` are both decimal.
- `username` and `pass` on the Employee row are the **only credential fields in the entire legacy database**. They are nullable, meaning some employees may have no login capability.
- The exact profile observed raw `active='0'` for all 5 rows and raw `deleted='0'` for all 5 rows. Their business meaning is **UNKNOWN**; they must not be decoded as active employment or imported into a boolean default.
- No declared foreign keys anywhere in the legacy database (0 FK constraints per schema inventory).

---

### 1.2 user_login Table

| Attribute | Value |
|---|---|
| Row count (verified) | 2,065 |
| Column count | 5 |
| Primary key | `lu_id` (identity decimal) |
| Created | 2010-12-27 |
| Last modified | 2010-12-27 (table structure unchanged since creation) |

**Column inventory:**

| Column | Type | Nullable | Notes |
|---|---|---|---|
| `lu_id` | decimal (identity) | NOT NULL | Session PK |
| `u_id` | decimal | nullable | Candidate FK → Employee.emp_id |
| `start_time` | datetime | nullable | Session start |
| `end_time` | datetime | nullable | Session end (NULL = session may be incomplete) |
| `compu_name` | varchar(50) | nullable | Workstation/computer name |

> [!CAUTION]
> **DOCUMENTATION ERROR CORRECTED:** The `README.md` previously described `user_login` as a "legacy credential/employee linkage source." This is **incorrect**. `user_login` contains **no credentials** — no username, no password, no hash of any kind. It is a **login session history** table: each row records one login event (which employee, on which workstation, from when to when). The only connection to identity is `u_id` referencing the employee who logged in.

**Structural interpretation:**
- `lu_id` = session record PK
- `u_id` = actor reference (which employee; nullable → some sessions may be unattributed or the employee was later deleted)
- `start_time` / `end_time` = session window (end_time NULL = session closed abnormally or still open at snapshot time)
- `compu_name` = workstation label (Windows machine name)

---

### 1.3 EMP_CONTROL Table

| Attribute | Value |
|---|---|
| Row count (verified) | 5 |
| Column count | 197 (1 key + 196 non-key columns) |
| Primary key | `emp_id` (decimal, NOT NULL) |
| Created | 2024-02-01 |
| Last modified | 2024-12-29 |

**EMP_CONTROL schema shape verified by the safe profiler:**

| Shape | Exact result |
|---|---:|
| Total columns | 197 |
| Key columns | 1: `emp_id` (`decimal(18,0)`, not null) |
| Non-key columns | 196 |
| Non-key `char(1)` columns | 194 |
| Non-key non-`char(1)` columns | 2: `f26`, `f27` (`char(10)`) |
| Nullable columns | 196 |

The profiler emits complete column metadata without selecting cell values. The previous approximate `H1–H?` grouping is removed because it was not evidence.

**Outlier columns — special handling required:**

| Column | Type | Classification |
|---|---|---|
| `f26` | char(10) | NOT a flag — likely stores a code, text value, or date fragment |
| `f27` | char(10) | NOT a flag — likely stores a code, text value, or date fragment |

Default constraints and cell-value distributions require a separate safe aggregate review. No column is promoted to a permission from its name, type, default, or observed value.

**Key observations:**
- Naming is entirely opaque — no column in EMP_CONTROL has a human-readable name describing what permission it represents.
- Letter groups are opaque source names; any UI/function grouping remains UNKNOWN.
- EMP_CONTROL row count (5) matches Employee row count (5) — one row per employee, though no FK constraint enforces this.
- `f26` and `f27` (char(10)) must NOT be treated as single-bit flags.

---

### 1.4 Jobs Table

| Attribute | Value |
|---|---|
| Row count (verified) | 8 |
| Column count | 8 |
| Primary key | `job_id` (decimal, identity) |
| Created | 2010-11-08 |

**Column inventory (VERIFIED from legacy-schema-inventory.md):**

| Column | Type | Nullable | Notes |
|---|---|---|---|
| `job_id` | decimal (identity) | NOT NULL | PK |
| `job_code` | varchar(50) | nullable | Short code |
| `job_name_ar` | varchar(50) | nullable | Arabic job title |
| `job_name_en` | varchar(50) | nullable | English job title |
| `insert_date` | datetime | nullable | Record creation time |
| `insert_uid` | varchar(20) | nullable | Author reference |
| `update_date` | datetime | nullable | Last modification time |
| `update_uid` | varchar(20) | nullable | Last editor reference |

**Classification:** `VERIFIED` — columns confirmed from legacy-schema-inventory.md.

**Key observation:** `Employee.job_id` → `Jobs.job_id` is a **candidate FK only** (no declared FK in schema). Job assignment is an organisational descriptor — it is **not a security role** and must not be mapped to PharmaCore permissions.

---

### 1.5 Transaction Actor References

Across the legacy database, actor attribution follows two patterns:

| Pattern | Tables | Type | Semantic |
|---|---|---|---|
| `insert_uid` / `update_uid` | Account_Tree, Branches, most lookup tables | varchar(9–20) | Historical author reference — text, not a FK |
| `insert_uid` / `update_uid` | Sales_header, Purchase_header, Back_* tables | decimal | Decimal employee ID reference |

These fields are **historical attribution** — they record who performed an action. They are **not authentication** and must not be treated as session identifiers.

---

## 2. Critical Finding: user_login Is a Session History Table — NOT a Credential Store

> [!CAUTION]
> **NEVER** treat `user_login` as a source of credentials, passwords, or account state. It contains no credential data.

**Evidence:**

```
user_login (5 columns):
  lu_id       — session identity (not user identity)
  u_id        — employee reference (nullable!)
  start_time  — when the session started
  end_time    — when the session ended (NULL = did not close cleanly)
  compu_name  — Windows machine name
```

**Correct classification:** Login session history / audit log.

**Verified aggregate result:** 2,065 history rows, 5 distinct actor references, 0 null actor references, 1,571 rows with an end time, 494 rows with `end_time IS NULL`, and 3 workstation candidates. The 494 incomplete/abrupt rows are historical evidence only; none is a current PharmaCore session.

**What it does NOT tell us:**
- Any password or hash
- Whether an account is active or disabled
- Any credential lifecycle information

**README.md correction required:**
> **Old text (incorrect):** "`user_login` (2,065 rows) is a legacy credential/employee linkage source; its password representation and account state require security review."
>
> **Correct text:** "`user_login` (2,065 rows) is a **login session history table** — each row records one login event (employee, workstation, start/end time). It contains **no credentials** and is not a credential store."

---

## 3. Employee.username and Employee.pass — The Actual Credential Fields

The **only credential storage in the entire legacy database** is on the Employee record itself:

| Column | Type | Nullable | Classification |
|---|---|---|---|
| `username` | varchar(50) | nullable | Login username |
| `pass` | varchar(50) | nullable | Password — encoding UNKNOWN |

### Password Encoding Analysis

> [!CAUTION]
> The encoding of `Employee.pass` is **UNKNOWN**. It must never be reused, imported, or treated as secure.

| Hypothesis | Max length | Fits varchar(50)? | Assessment |
|---|---|---|---|
| Plaintext | varies | Yes | Possible — legacy Windows desktop apps frequently stored plaintext |
| MD5 hex | 32 chars | Yes | Possible — common in older PHP/VB.NET era |
| SHA-1 hex | 40 chars | Yes | Possible |
| SHA-256 hex | 64 chars | **No** | Ruled out — too long for varchar(50) |
| BCrypt | 60 chars | **No** | Ruled out — 60 chars does not reliably fit varchar(50) |
| Custom encoding | — | — | Cannot be excluded |

**Conclusion:** `pass` is likely plaintext, MD5, or SHA-1. All three are cryptographically unacceptable. Regardless of the actual encoding:

1. **NEVER import legacy `pass` values into PharmaCore as credentials.**
2. **NEVER expose legacy `pass` values in any log, API response, or migration output.**
3. On migration, all accounts must receive `must_change_on_next_login = true` and a temporary password issued out-of-band.

---

## 4. Employee Inline Permission Flags (emp_*, allaw_*, show_*)

The Employee table carries **20 inline permission/capability flags** directly on the employee record. These are distinct from (and partially overlapping with) EMP_CONTROL.

| Column | Type | Default | Semantic |
|---|---|---|---|
| `show_buy` | char(1) | '0' | Can see purchase/buy price |
| `show_cash_disk_history` | char(1) | '0' | Can view cash drawer shift history |
| `show_total_sales_report` | char(1) | '0' | Can view total sales report |
| `use_compu` | char(1) | '0' | Can use the system (computer access) |
| `emp_cust_max_money` | (money?) | — | Maximum credit allowed for customers |
| `emp_add_product` | char(1) | — | Can add products |
| `emp_edit_product` | char(1) | — | Can edit products |
| `emp_edit_sell_price` | char(1) | — | Can edit selling price |
| `emp_add_cust` | char(1) | — | Can add customers |
| `emp_edit_cust` | char(1) | — | Can edit customers |
| `emp_del_cust` | char(1) | — | Can delete customers |
| `allaw_r_sale` | char(1) | — | Allowed to perform return sales |
| `emp_show_money` | char(1) | — | Can see money/financial figures |
| `emp_change_cash_disk` | char(1) | — | Can change cash drawer assignment |
| `allaw_sale_credit` | char(1) | '1' | Allowed to sell on credit |
| `allaw_un_sale` | char(1) | '1' | Allowed to cancel/void sales |
| `allaw_sale_delivery` | char(1) | '1' | Allowed to sell on delivery |
| `allaw_save_cash_credit` | char(1) | — | Allowed to save cash credit |
| `emp_del_vendor` | char(1) | '1' | Can delete vendors |
| `emp_del_product` | char(1) | '1' | Can delete products |

**Classification:** `INFERRED` — the column names are readable but the exact business semantics are inferred from naming conventions. No legacy documentation confirms these interpretations.

**Migration decision:** These flags must be preserved in the staging area alongside EMP_CONTROL flags. They must NOT be automatically mapped to PharmaCore permissions. Each flag requires explicit architect + owner approval and mapping decision.

**Overlap with EMP_CONTROL:** Some of these flags (e.g., product add/edit/delete, customer management) almost certainly duplicate flags in EMP_CONTROL group columns. The relationship and precedence between Employee inline flags and EMP_CONTROL flags is **UNKNOWN** — the legacy application may have used one, the other, or a logical AND/OR combination.

---

## 5. EMP_CONTROL Migration Strategy

> [!IMPORTANT]
> Do NOT map any EMP_CONTROL flag to a PharmaCore permission without an explicit, approved, per-flag mapping decision. Default posture: **no permission is granted from any legacy flag**.

### Strategy: Preserve All Flags as JSONB in Staging

Create a staging table `legacy_identity_evidence` with:

```sql
CREATE TABLE legacy_identity_staging (
    id                    SERIAL PRIMARY KEY,
    legacy_employee_id    BIGINT NOT NULL,           -- Employee.emp_id; target preservation type
    legacy_username       VARCHAR(50),               -- Employee.username (preserved for traceability, never used as credential)
    -- NOTE: legacy pass is intentionally NOT staged — it must never be persisted in PharmaCore
    legacy_active         CHAR(1),                   -- Employee.active
    legacy_deleted        CHAR(1),                   -- Employee.deleted
    legacy_job_id         NUMERIC,                   -- Employee.job_id (organisational, not security role)
    inline_permission_flags JSONB,                   -- All emp_*/allaw_*/show_* flags from Employee
    control_flags         JSONB,                     -- All 196 flags from EMP_CONTROL (raw column_name: value)
    control_outlier_f26   VARCHAR(10),               -- EMP_CONTROL.f26 (non-flag char(10))
    control_outlier_f27   VARCHAR(10),               -- EMP_CONTROL.f27 (non-flag char(10))
    migrated_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    migration_notes       TEXT
);
```

**Rules:**
- `legacy_pass` from `Employee.pass` is **intentionally excluded** from staging — it must never be stored in PharmaCore in any form.
- `control_flags` stores the full 196-column flag set as `{"A": "0", "A1": "0", ..., "J25": null}` preserving exact legacy values.
- `f26` and `f27` are stored separately as text, not in the flags JSONB, because they are not single-bit flags.
- Columns with no default constraint store their actual value (which may be NULL).
- One row per Employee; `legacy_employee_id` is the join key.

**Approval gate:** No flag in `control_flags` or `inline_permission_flags` may be used to grant a PharmaCore permission until a named architect and product owner have signed off on a written per-flag mapping in `docs/modules/identity-access/EMP_CONTROL_FLAG_MAPPING.md` (file does not yet exist — must be created before implementation).

---

## 6. user_login Migration Strategy

Preserve 2,065 session history rows in a staging table for audit purposes:

```sql
CREATE TABLE legacy_login_sessions (
    id                    SERIAL PRIMARY KEY,
    legacy_lu_id          NUMERIC NOT NULL UNIQUE,   -- user_login.lu_id
    legacy_employee_id    BIGINT,                    -- user_login.u_id (nullable)
    session_start         TIMESTAMPTZ,               -- user_login.start_time
    session_end           TIMESTAMPTZ,               -- user_login.end_time (NULL = incomplete)
    workstation_name      VARCHAR(50),               -- user_login.compu_name
    migrated_at           TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
```

**Classification:** These are **historical audit records**, not active sessions. No row in this table implies any active session in PharmaCore.

**Linkage:** `legacy_employee_id` is a reference to `legacy_employee_id` in `legacy_identity_staging` — it is **not** a FK to `user_accounts`.

---

## 7. Separation of Concepts — Mandatory

The following distinctions MUST be maintained throughout all design, implementation, and documentation:

| Legacy concept | ≠ | Modern concept |
|---|---|---|
| `Employee` record | ≠ | `UserAccount` (user identity) |
| `Employee.username` / `.pass` | ≠ | `UserCredential` (official ASP.NET Core PasswordHasher output) |
| `user_login` row | ≠ | Active session / credential store |
| EMP_CONTROL flag | ≠ | PharmaCore permission |
| `Jobs.job_id` / `Employee.job_id` | ≠ | Security role |
| `insert_uid` / `update_uid` | ≠ | Authentication identity |

Violation of any of these separations in code, schema, or documentation is a correctness defect.

---

## 8. Executed aggregate evidence — 2026-11-18

The profiler was executed through an ADO.NET `SqlClient` reader rather than `sqlcmd`, proving that the study is not dependent on `sqlcmd` availability. Results include: `Employee=5`, `Jobs=8`, `EMP_CONTROL=5`, `user_login=2,065`, `Employee_daily_time=10`, all listed salary/commission/absence/advance/work-time auxiliary tables `0` except `Employee_daily_time`, and `Gedo_employee=0`.

The profile also verified: all 5 employee IDs and codes are non-null/distinct; usernames and password fields are populated on 5/5 rows but values were never selected; `Employee.job_id` matches Jobs for 5/5 rows across 3 distinct jobs; `Employee_daily_time` matches 10/10 rows across 5 employees; all 2,065 login actor references match Employee; EMP_CONTROL has 197 columns, 196 non-key columns, 194 `char(1)` columns, 2 `char(10)` outliers, and 5/5 employee-key matches; Sales, Purchase, and Gedo_Financial actor references are populated and match Employee for 24,656/24,656, 811/811, and 25,866/25,866 rows respectively.

The raw `active='0'` and `deleted='0'` distributions are preserved as source evidence, not decoded lifecycle decisions.

---

## 9. README.md Correction

The file `docs/modules/identity-access/README.md` contains an error in the **Legacy evidence** section:

| | Text |
|---|---|
| **Current (incorrect)** | "`user_login` (2,065 rows) is a legacy credential/employee linkage source; its password representation and account state require security review." |
| **Correct** | "`user_login` (2,065 rows) is a **login session history table** — each row records one login event (which employee, on which workstation, session start and end time). It contains **no credentials whatsoever** and is not a credential or account store. The actual legacy credentials are `Employee.username` and `Employee.pass`." |

> [!NOTE]
> This correction must be applied to README.md in the same PR that lands this evidence document, so the two files are never simultaneously inconsistent.
