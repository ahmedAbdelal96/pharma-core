# 10 — Identity & Access: Legacy Migration, Attribution & Reconciliation Strategy

**Document status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
**Owner:** Senior PostgreSQL Architect & Legacy SQL Server Analyst
**Date:** 2026-11-18
**Applies to:** PharmaCore Identity Module, Employees Module, LegacyImport Staging, Sales, Purchases, Inventory, CashFinancial

---

## 1. Executive Summary & Migration Principles

The modernization of the existing pharmacy management system requires handling historical identity, employee records, session logs, and transaction attributions safely. Because the legacy database (`PharmaCoreLegacyAnalysis_20261117`) operated without declared foreign keys or modern cryptographic standards, migration must adhere to five strict rules:

1. **Zero Credential Reuse (Absolute Rule):** Passwords stored in legacy `Employee.pass` (varchar 50) are **never exported, converted, or reused**. Every active user in PharmaCore must be provisioned with a fresh credential via the secure out-of-band bootstrap or administrative enrollment process with `must_change_on_next_login = true`.
2. **`user_login` is Historical Audit, Not an Account Store:** The 2,065 rows in `user_login` represent historical workstation login sessions from past years. They do NOT represent active users, passwords, or current sessions. They migrate into a read-only historical staging table (`legacy_login_sessions`).
3. **No Automatic Authority from `EMP_CONTROL`:** `EMP_CONTROL` has 197 columns: one key, 194 non-key `char(1)` flags, and two non-key `char(10)` outliers (`f26`, `f27`). The raw values are preserved in staging as historical evidence. **Zero permissions in PharmaCore are granted based on these fields** without documented, line-by-line owner approval.
4. **Permanent Transaction Attribution:** When sales invoices, purchase orders, inventory counts, or cash receipts reference legacy actor IDs (`insert_uid`, `update_uid`, `emp_id`), those historical relationships must resolve cleanly to a preserved `legacy_employee_id` so that audit integrity is never compromised.
5. **Separation of HR Identity from Application Account:** The 5 legacy employee records represent staff members (human beings). Application login accounts (`user_accounts`) are created separately and linked via foreign keys.

---

## 2. Legacy Evidence & Inventory Analysis

Exact verified source counts from the isolated read-only restore (`PharmaCoreLegacyAnalysis_20261117`):

| Legacy Table | Exact Row Count | Primary Key | Key Columns Analyzed | Semantic Classification |
|---|---|---|---|---|
| `Employee` | 5 | `emp_id` (decimal identity) | `emp_name_ar`, `emp_code`, `job_id`, `active`, `username`, `pass`, inline flags | Staff master data + embedded credentials & inline permissions |
| `EMP_CONTROL` | 5 | `emp_id` (decimal) | `emp_id`, 196 non-key columns: 194 `char(1)` plus `f26`/`f27` `char(10)` | Legacy permission-like control flags (opaque) |
| `user_login` | 2,065 | `lu_id` (decimal identity) | `u_id`, `start_time`, `end_time`, `compu_name` | Historical workstation login/logout audit trail |
| `Jobs` | 8 | `job_id` (decimal identity) | `job_id`, `job_name_ar` | Organizational job classifications (HR) |
| Transaction Tables | > 100,000 | Various | `insert_uid`, `update_uid`, `insert_date` | Historical actor stamps across operations |

### 2.1 The `Employee.pass` Dilemma
* Legacy `Employee.pass` is defined as `varchar(50), nullable`.
* A 50-character field cannot hold a modern BCrypt hash (60 characters) or Argon2 hash (90+ characters).
* It could be a truncated hash (MD5 = 32 hex chars, SHA-1 = 40 hex chars) or plain text.
* Because the legacy Windows executable is unavailable, the hash algorithm is unverifiable.
* **Architectural Decision:** To guarantee zero credential leakage or vulnerability to pre-computed rainbow table attacks, `Employee.pass` is **permanently excluded** from all migration queries and staging tables.

### 2.2 The `user_login` Profile
* Records date back to 2010.
* Schema:
  - `lu_id`: Unique session identifier (identity).
  - `u_id`: Candidate link to `Employee.emp_id`.
  - `start_time`: Session start timestamp.
  - `end_time`: Session termination timestamp (may be null if workstation was powered down abruptly).
  - `compu_name`: Workstation NetBIOS name (e.g. `CASHIER-PC`, `SERVER`).
* **Conclusion:** This table is an event log. It contains zero passwords and zero access tokens.

---

## 3. Four-Phase Migration Architecture

```mermaid
flowchart TD
    subgraph S1["Phase 1: Raw Staging Import (LegacyImport Module)"]
        L_EMP["Legacy Employee (5 rows)"] --> S_EMP["legacy_employee_staging"]
        L_CTRL["Legacy EMP_CONTROL (5 rows, 196 non-key fields)"] --> S_FLAGS["JSONB Serialization (legacy_control_flags)"]
        L_LOG["Legacy user_login (2,065 rows)"] --> S_LOG["legacy_login_sessions (Read-Only Audit)"]
        L_JOBS["Legacy Jobs (8 rows)"] --> S_JOBS["legacy_jobs_staging"]
    end

    subgraph S2["Phase 2: Administrative Review & Account Provisioning"]
        S_EMP --> REV["Admin Review & Matching Screen"]
        REV -->|1:1 Create| T_ACC["user_accounts (Target)"]
        REV -->|Generate Temp Secret| T_CRED["user_credentials (official PasswordHasher)"]
        REV -->|Assign System Role| T_ROLE["user_roles (Target)"]
    end

    subgraph S3["Phase 3: Flag Review (Gated on Owner Approval)"]
        S_FLAGS -.->|Blocked pending owner mapping decision| DEC["Owner Mapping Decision"]
        DEC -.->|Explicit Approval Only| T_OVR["user_permission_overrides"]
    end

    subgraph S4["Phase 4: Historical Transaction Attribution"]
        T_ACC --> MAP["Map legacy_employee_id"]
        MAP --> HIST["Historical Invoices, Returns & Cash Vouchers"]
    end
```

---

## 4. Detailed Migration Specifications

### 4.1 Phase 1: Staging Tables Design (PostgreSQL)

#### Table: `legacy_login_sessions`
```sql
CREATE TABLE legacy_import.legacy_login_sessions (
    legacy_lu_id decimal(18,0) PRIMARY KEY,
    legacy_employee_id bigint NULL,
    start_time timestamptz NULL,
    end_time timestamptz NULL,
    workstation_name varchar(100) NULL,
    session_duration_minutes int NULL,
    imported_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX idx_legacy_login_emp ON legacy_import.legacy_login_sessions(legacy_employee_id);
```

#### Table: `legacy_identity_staging`
```sql
CREATE TABLE legacy_import.legacy_identity_staging (
    legacy_emp_id bigint PRIMARY KEY,
    emp_code varchar(20) NULL,
    name_ar varchar(100) NOT NULL,
    name_en varchar(100) NULL,
    username varchar(50) NULL, -- Excluded pass column!
    legacy_job_id decimal(18,0) NULL,
    legacy_active char(1) NULL,
    legacy_deleted char(1) NULL,
    control_flags jsonb NOT NULL DEFAULT '{}'::jsonb,
    target_user_account_id uuid NULL,
    target_employee_id uuid NULL,
    migration_status varchar(30) NOT NULL DEFAULT 'PENDING_REVIEW',
    migration_notes text NULL,
    created_at_utc timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);
```

### 4.2 Safe Extraction Query (SQL Server)
The extraction script executed against the isolated analysis database explicitly suppresses `pass`:

```sql
-- Safe Extraction Script - PASS COLUMN STRICTLY EXCLUDED
SELECT
    e.emp_id,
    e.emp_code,
    e.emp_name_ar,
    e.emp_name_en,
    e.job_id,
    e.active AS legacy_active,
    e.deleted AS legacy_deleted,
    e.username, -- Imported as candidate username only
    -- NO 'pass' SELECTED HERE
    e.mobile,
    e.hire_date,
    e.max_disc_per,
    e.max_disc_money
FROM dbo.Employee e;
```

### 4.3 Staging JSONB Serialization for `EMP_CONTROL`
All 196 flags are converted into a structured JSONB object per employee:
```json
{
  "A": "0", "A1": "0", "A2": "0", "A3": "0", "A4": "0", "A5": "0", "A6": "0", "A7": "0", "A8": "0", "A9": "0", "A10": "0",
  "B": "0", "B0": "0", "B1": "0", "B2": "0", "B3": "0", ..., "B35": "0",
  "C": "0", "C1": "0", ..., "C7": "0",
  "D": "0", "D1": "0", ..., "D11": "0",
  "E": "0", "E1": "0", ..., "E8": "0",
  "F": "0", "F1": "0", ..., "F28": "0",
  "G": "0", "G1": "0", ..., "G31": "0",
  "I": "0", "I1": "0", ..., "I21": "0",
  "J": "0", "J1": "0", ..., "J25": "0",
  "f26": "0", "f27": "0"
}
```

---

## 5. Phase 2: User Account & Role Provisioning Procedure

Because there are only **5 employee rows** in the legacy system, provisioning is handled via an assisted administrative workflow rather than an uncontrolled batch script:

1. **Review & Disambiguation:**
   - The pharmacy owner or administrator inspects the 5 staged records in the Legacy Import UI.
   - For each employee selected for software access, the administrator confirms or updates their proposed `username` (normalized lowercase) and explicitly resolves the raw lifecycle values.
2. **Account Creation:**
   - A corresponding `Employee` entity is created in the Employees module with `legacy_employee_id = staged.emp_id`.
   - If the owner selects the employee for access, a `UserAccount` is created separately and the Employee row is linked via `user_account_id`.
3. **Credential Enrollment:**
   - A random temporary password (12 characters, alphanumeric) is generated.
   - Hashed with the official ASP.NET Core `PasswordHasher<TUser>` using the owner-approved configuration and stored in `user_credentials`.
   - `must_change_on_next_login` is set to `true`.
   - Printed/displayed once to the administrator to hand over directly.
4. **Role Assignment:**
   - The administrator selects one of the 8 canonical system roles (`OWNER`, `MANAGER`, `PHARMACIST`, `CASHIER`, etc.) based on current operational duty, NOT based on legacy flags.

---

## 6. Phase 4: Historical Transaction Attribution Mapping

Across historical transactions, actor references exist in various legacy forms:
* In `Sales_header`: `insert_uid` (varchar) contains the numeric employee ID (e.g. `'1'`, `'2'`).
* In `Purchase_header`: `insert_uid` (varchar).
* In `Gedo_Financial`: `insert_uid` (varchar) or `emp_id` (decimal).
* In `Product_amount_edit`: `insert_uid` (varchar).

### Reconciliation Mapping View
PharmaCore creates an authoritative mapping view in PostgreSQL:

```sql
CREATE OR REPLACE VIEW legacy_import.v_historical_actor_map AS
SELECT
    e.emp_id AS legacy_employee_id,
    e.emp_name_ar AS historical_display_name,
    u.id AS current_user_account_id,
    emp.id AS current_employee_id,
    CASE
        WHEN u.id IS NOT NULL THEN 'ACTIVE_ACCOUNT'
        WHEN emp.id IS NOT NULL THEN 'EMPLOYEE_ONLY'
        ELSE 'HISTORICAL_REFERENCE_ONLY'
    END AS resolution_status
FROM legacy_import.legacy_identity_staging e
LEFT JOIN public.employees emp ON emp.legacy_employee_id = e.emp_id
LEFT JOIN public.user_accounts u ON u.id = emp.user_account_id;
```

When importing historical sales or cash receipts:
* If `insert_uid` converts to a decimal matching `legacy_employee_id`, the transaction stores `created_by_user_id = v_historical_actor_map.current_user_account_id` (if an account was created) OR retains `legacy_actor_id = insert_uid` in an audit field.
* Under no circumstances is an unknown historical ID mapped to the administrator. If an ID cannot be resolved (e.g. `insert_uid = '0'` or `NULL`), it is recorded as `legacy_actor_id = 'UNKNOWN_ACTOR_0'` with an explicit reconciliation exception flag.

---

## 7. Migration Reconciliation & Quality Gates

Before declaring legacy identity migration complete, the following reconciliation gates must pass with 100% compliance:

| Gate ID | Check Description | Acceptance Threshold | Failure Action |
|---|---|---|---|
| **GATE-ID-01** | Exact `Employee` staging row count | Exactly 5 rows in staging | Abort Phase 1 |
| **GATE-ID-02** | Exact `EMP_CONTROL` staging row count | Exactly 5 rows in staging | Abort Phase 1 |
| **GATE-ID-03** | Exact `user_login` staging row count | Exactly 2,065 rows in staging | Abort Phase 1 |
| **GATE-ID-04** | Zero plaintext password presence | 0 occurrences of legacy `pass` in staging or target | Critical Security Stop |
| **GATE-ID-05** | Credential enrollment verification | 100% of newly created accounts have `must_change_on_next_login = true` | Block user login |
| **GATE-ID-06** | Historical actor join integrity | 100% of historical `insert_uid` values resolved or flagged as exceptions | Log reconciliation report |
| **GATE-ID-07** | Owner sign-off on unmapped flags | Written confirmation that 196 `EMP_CONTROL` flags are archived without default privileges | Enforce Default Deny |
