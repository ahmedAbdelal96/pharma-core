# 07 — Identity & Access: Product Requirements & Security Workflows

**Document status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
**Owner:** Principal Identity & Product Architecture
**Date:** 2026-11-18
**Applies to:** PharmaCore Platform, System Settings, Employees, Sales/POS, Inventory, Purchases, Cash/Financial, Reports

---

## 1. Purpose and Product Philosophy

The **Identity and Access Management (IAM)** module of PharmaCore is the security foundation upon which all commercial pharmacy operations depend. In an operational Egyptian community pharmacy, a software system is used by diverse actors—from the pharmacy owner (صاحب الصيدلية) and supervising manager (مدير الصيدلية) to shifts of clinical pharmacists (صيادلة الوردية), front-desk cashiers (كاشير), and stock controllers (أمين المخزن)—often sharing physical computer workstations across 12-hour or 24-hour schedules.

The product philosophy enforces four immutable principles:
1. **Security Without Operational Paralysis:** Security boundaries must be impenetrable (enforced server-side in ASP.NET Core), but day-to-day user interactions must remain fast, intuitive, and natural in Arabic (RTL).
2. **Explicit Capability-Based Authority:** Roles are human-readable job templates, but enforcement is strictly capability-based using the reviewed machine-readable permission strings (`module.resource.action` or compact `module.action`).
3. **Uncompromising Historical Attribution:** An employee may leave, resign, or be dismissed, and their login account deactivated, but every receipt, stock adjustment, purchasing invoice, and cash movement they ever created remains permanently and immutably attributed to their historical record.
4. **Zero Guesswork from Legacy Artifacts:** No administrative or financial authority is ever inferred from legacy flags (`EMP_CONTROL`) or legacy passwords (`Employee.pass`). All permissions in PharmaCore are explicitly granted and version-controlled.

---

## 2. User Personas & Operational Roles

| Persona | Arabic Title | Primary Responsibilities | Risk Level |
|---|---|---|---|
| **Pharmacy Owner / Principal** | صاحب الصيدلية / المالك | Legal owner, financial capital, strategic direction, ultimate authority. Requires total visibility, profit analysis, capital withdrawals, and system administration. | CRITICAL |
| **Pharmacy Manager** | مدير الصيدلية | Senior supervising pharmacist. Manages staff schedules, inventory reconciliation, purchase approvals, supplier agreements, and operational settings. | HIGH |
| **Shift Pharmacist** | صيدلي الوردية | Dispenses medications, consults patients, issues OTC and prescription sales at POS, checks batches and expiries, requests shortages (نواقص). | MEDIUM |
| **Cashier** | كاشير / مسؤول نقطة البيع | Front-desk cash collection, sales invoice confirmation, basic receipt reprinting, standard discount application. No clinical or financial adjustment powers. | MEDIUM |
| **Purchasing Officer** | مسؤول المشتريات والتوريدات | Logs supplier invoices, verifies receiving quantities, manages purchase returns, tracks supplier delivery notes. | MEDIUM-HIGH |
| **Inventory Controller** | أمين المخزن / مراقب المخزون | Physical stock counts (جرد), batch audits, stock transfers between stores/shelves, damage write-offs. | HIGH |
| **Accountant / Finance Officer** | محاسب الصيدلية / المدير المالي | Cash drawer closing (تقفيل الوردية), bank deposits, supplier disbursements, expense logging, financial reporting. | HIGH |
| **System Operator / Deployer** | المشغل الفني / مسؤول النظام | Local workstation maintenance, network administration, database backups, initial server bootstrap. | CRITICAL |

---

## 3. Comprehensive User Stories & Acceptance Criteria

### US-01: Secure Shift Login
* **As a** pharmacy employee starting my shift,
* **I want to** authenticate securely with my username and password,
* **So that** I access only the features and sensitive data authorized for my duties.
* **Acceptance Criteria:**
  1. The login form accepts `username` (case-insensitive normalized) and `password`.
  2. In case of authentication failure, a generic error message is returned: `"اسم المستخدم أو كلمة المرور غير صحيحة"`. No account enumeration is possible.
  3. Five (5) consecutive failed attempts within 15 minutes trigger an automatic 15-minute temporary lockout (`locked_until_utc`).
  4. On successful login, a cryptographically secure session is created in `user_sessions`, and an `HttpOnly`, `SameSite=Strict`, `Secure` cookie is issued.
  5. The event is written to `security_audit_log` (`event_type: LOGIN_SUCCESS` or `LOGIN_FAILED`). Password text is NEVER logged.
  6. If `must_change_on_next_login` is true, the user is immediately routed to the forced password change screen before any other API can be called.

---

### US-02: Initial System Administrator Bootstrap
* **As a** system deployer setting up a fresh PharmaCore installation,
* **I want to** initialize the first administrative user via a dedicated CLI command on the server,
* **So that** the system is secured immediately without exposing an unauthenticated setup endpoint on the network.
* **Acceptance Criteria:**
  1. First-install provisioning is an authenticated, out-of-band server operation protected by an advisory lock, serializable transaction, and installation marker; it is not an anonymous HTTP setup endpoint.
  2. A populated database, including a restored database, fails closed. Recovery never deletes identities, credentials, sessions, role assignments, or audit history.
  3. Any temporary secret is generated and disclosed only through an approved operator handoff after the transaction commits; it is never placed in logs, arguments, or process-manager output.
  4. Assigns the user the built-in system role `OWNER`.
  5. Sets `must_change_on_next_login = true`.
  6. Logs the bootstrap action to `security_audit_log` (`event_type: BOOTSTRAP_ADMIN_CREATED`). Password text is NEVER stored in log files.

---

### US-03: Self-Service Password Change
* **As an** authenticated pharmacy employee,
* **I want to** change my account password,
* **So that** I maintain confidentiality, especially after receiving a temporary initial password.
* **Acceptance Criteria:**
  1. User must provide their current valid password to authorize the change.
  2. New password must meet complexity rules: minimum 8 characters, at least one letter and one number.
  3. New password cannot be identical to the current password.
  4. On successful update, `user_credentials.password_hash` is replaced with a fresh official ASP.NET Core PasswordHasher hash using the approved configuration.
  5. All *other* active sessions for this user across all workstations are immediately revoked in `user_sessions`. The current session remains valid.
  6. An audit record (`PASSWORD_CHANGED`) is logged.

---

### US-04: User Account Provisioning & Employee Association
* **As an** authorized pharmacy manager or owner (`identity.users.create`),
* **I want to** create a new system account and optionally associate it with an existing employee record,
* **So that** staff members can access the software while keeping HR data synchronized.
* **Acceptance Criteria:**
  1. The form validates unique `username` (alphanumeric, periods, underscores; min 3, max 50 chars).
  2. Requires Arabic `display_name` (e.g. "د. سارة محمود").
  3. Optionally links to an `Employee` record via `user_account_id`. One employee cannot be linked to multiple active accounts.
  4. Generates an initial temporary password with `must_change_on_next_login = true`. The temporary password is displayed on-screen once to the administrator to deliver out-of-band.
  5. The creator must assign at least one valid system or custom role.
  6. The transaction is logged with the creator's actor ID in `security_audit_log`.

---

### US-05: Role Assignment & Privilege Escalation Prevention
* **As an** authorized administrator (`identity.roles.assign`),
* **I want to** assign or revoke roles from a user account,
* **So that** staff capabilities reflect organizational promotions, transfers, or duties.
* **Acceptance Criteria:**
  1. **Anti-Escalation Check:** The acting administrator CANNOT assign any role containing permissions that the administrator does not personally possess, unless the administrator holds the `OWNER` role.
  2. Direct user permission overrides (`user_permission_overrides`) can explicitly GRANT or DENY a specific capability. Direct DENY strictly overrides any role-based GRANT.
  3. The `legacy.cutover.authorize` permission CANNOT be granted via any role; it requires an explicit, audited direct assignment.
  4. Role assignment changes take effect immediately on subsequent API requests (session reads updated permissions from database/cache).
  5. Audit entry (`ROLE_ASSIGNED` or `ROLE_REVOKED`) is created with actor ID, target user ID, role code, and timestamp.

---

### US-06: Account Disabling & Immediate Session Revocation
* **As a** pharmacy owner or manager (`identity.users.disable`),
* **I want to** disable a user account when an employee leaves or is suspended,
* **So that** they can no longer access system data or perform any pharmacy transactions.
* **Acceptance Criteria:**
  1. Setting the approved account lifecycle status to `Suspended` or `Deactivated` immediately marks all active rows in `user_sessions` as revoked with an auditable reason.
  2. Any subsequent HTTP request with an existing session cookie from that user fails with `401 Unauthorized`.
  3. **Last Owner Protection:** The system strictly rejects disabling or deleting the last active account holding the `OWNER` role with error: `"لا يمكن تعطيل حساب المالك الوحيد النشط في النظام."`
  4. Disabling a user account NEVER modifies, deletes, or anonymizes historical transactions, receipts, or audit records associated with that user ID.
  5. Associated `Employee` HR record remains intact in the Employees module.

---

### US-07: Active Workstation Session Monitoring
* **As a** pharmacy manager (`identity.sessions.view`),
* **I want to** view a list of all currently active sessions across pharmacy workstations,
* **So that** I can spot abandoned terminals, unauthorized logins, or ghost sessions.
* **Acceptance Criteria:**
  1. Lists active sessions displaying: Username, Employee Name, Workstation Identifier, IP Address, Login Time, and Last Active Timestamp.
  2. Highlights idle sessions (last activity > 2 hours ago).
  3. Does not display session token hashes or any sensitive cookie data.

---

### US-08: Administrative Session Revocation (Force Logout)
* **As a** pharmacy manager (`identity.sessions.revoke`),
* **I want to** terminate a specific workstation session remotely,
* **So that** I can close an abandoned cashier terminal without walking over to it.
* **Acceptance Criteria:**
  1. Clicking "إنهاء الجلسة" (Revoke Session) prompts for confirmation.
  2. Updates `user_sessions.is_revoked = true`, `revoked_at_utc = NOW()`, `revoked_by_user_id = actor.Id`.
  3. The next API request from that workstation immediately receives `401 Unauthorized` and the UI redirects to `/login`.
  4. Audit entry (`SESSION_REVOKED`) is recorded.

---

### US-09: Security Audit Log Review
* **As an** auditor or pharmacy owner (`identity.audit.view`),
* **I want to** inspect a tamper-evident log of all security events,
* **So that** I can investigate security incidents, privilege modifications, or failed login spikes.
* **Acceptance Criteria:**
  1. Paginated table filterable by Date Range, Event Type (Login, Logout, Role Assigned, Password Changed, etc.), Actor, and Target User.
  2. Event details are stored as JSONB and rendered in clear Arabic descriptions.
  3. The database role used by PharmaCore has `INSERT` and `SELECT` rights only on `security_audit_log`; `UPDATE` and `DELETE` privileges are strictly denied at the database engine level.
  4. Exporting the audit log requires the specialized permission `reports.export.sensitive`.

---

### US-10: Account Lockout & Administrative Unlock
* **As an** administrator (`identity.users.unlock`),
* **I want to** unlock an account that was locked due to repeated mistyped passwords,
* **So that** a legitimate employee can resume their work without waiting for the timeout.
* **Acceptance Criteria:**
  1. Displays locked badge on user list with remaining lockout time.
  2. "إلغاء الحظر" (Unlock Account) resets `failed_login_count = 0` and `locked_until_utc = NULL`.
  3. Action is logged in the audit trail (`ACCOUNT_UNLOCKED`).

---

### US-11: Administrative Password Reset
* **As an** authorized administrator (`identity.passwords.reset`),
* **I want to** reset an employee's password when they have forgotten it,
* **So that** they can regain access securely.
* **Acceptance Criteria:**
  1. System generates a new temporary random password.
  2. Administrator cannot see or specify a custom plaintext password; the generated secret is shown once on screen to hand over directly to the employee.
  3. Sets `must_change_on_next_login = true`.
  4. All existing sessions for that user are immediately revoked.
  5. Audit entry (`PASSWORD_RESET_BY_ADMIN`) is written.

---

### US-12: High-Impact Transaction Escalation & Supervisor Override
* **As a** cashier encountering a transaction requiring supervisor authority (e.g. exceptional discount > 15%, invoice cancellation after print),
* **I want to** request an on-screen supervisor authorization,
* **So that** the customer is served without switching workstation logins.
* **Acceptance Criteria:**
  1. A modal dialog prompts for the credentials (username + password) of a user possessing `sales.discount.privileged` or `sales.cancel`.
  2. Backend endpoint `/api/identity/authorize-action` validates the supervisor credentials and required permission in-process.
  3. Does NOT issue a session cookie for the supervisor; returns a short-lived (60 seconds) single-use authorization token (`action_token`) tied to that specific transaction ID.
  4. The sales invoice stores both `cashier_user_id` and `authorized_by_user_id`.

---

## 4. Security & Operational Workflows

```mermaid
sequenceDiagram
    autonumber
    actor Staff as صيدلي / كاشير
    participant UI as React Frontend (RTL)
    participant AuthMW as ASP.NET Core Middleware
    participant AuthSvc as AuthService
    participant DB as PostgreSQL 17

    Staff->>UI: إدخال اسم المستخدم وكلمة المرور
    UI->>AuthMW: POST /api/auth/login (JSON Body)
    AuthMW->>AuthSvc: ValidateCredentials(username, pass)
    AuthSvc->>DB: Query UserAccount + UserCredential
    alt حساب محظور (Locked)
        AuthSvc-->>UI: 423 Locked (الحساب محظور مؤقتاً)
    else كلمة المرور خاطئة
        AuthSvc->>DB: Increment failed_login_count
        AuthSvc->>DB: Log LOGIN_FAILED
        AuthSvc-->>UI: 401 Unauthorized ("اسم المستخدم أو كلمة المرور غير صحيحة")
    else بيانات صحيحة
        AuthSvc->>DB: Reset failed_login_count, Update last_authenticated
        AuthSvc->>DB: Insert UserSession (token_hash, workstation, expires_at)
        AuthSvc->>DB: Log LOGIN_SUCCESS
        AuthSvc-->>UI: 200 OK + Set-Cookie: pharma_session (HttpOnly, SameSite=Strict)
        alt يجب تغيير كلمة المرور (must_change = true)
            UI->>Staff: توجيه إجباري لشاشة /identity/me/password
        else مستخدم عادي
            UI->>Staff: توجيه للشاشة الرئيسية / وردية نقطة البيع
        end
    end
```

---

## 5. Non-Negotiable Business & Security Invariants

1. **The Last Owner Invariant:** The database must never contain zero active users assigned the `OWNER` role. Any API request or migration that would deactivate, delete, or remove the `OWNER` role from the sole remaining owner account must be aborted with a domain validation exception.
2. **Strict Server-Side Enforcement:** Frontend route protection, button disabling, and menu filtering are purely ergonomic user-interface aids. The server-side API enforces authorization on 100% of non-public endpoints via policies.
3. **Privilege Escalation Wall:** An administrator cannot grant a role or a direct permission override containing any permission code that the administrator does not personally possess. Only users holding `OWNER` can grant arbitrary permissions.
4. **Permanent Audit Immutability:** Historical transaction headers in Sales, Purchases, Inventory, and Cash must store the `user_account_id` (UUID). Deactivating, renaming, or unlinking an employee NEVER cascades or alters historical records.
5. **No Password Export or Re-hashing:** Passwords from legacy `Employee.pass` are never exported, viewed, or converted. All migrated accounts undergo mandatory reset.
6. **No Opaque Flag Interpretation:** Zero permissions are automatically derived from legacy `EMP_CONTROL` columns (A, B1, G31, etc.) without explicit, documented, per-flag owner sign-off.
7. **Session Token Secrecy:** Session tokens are stored in the database exclusively as cryptographic hashes (SHA-256). Plaintext tokens exist only in transit within the client's `HttpOnly` cookie.

---

## 6. Cross-Module Operational Gates

Before other modules can execute sensitive operations, Identity evaluates the following authoritative gates:

| Module | Operation | Enforced Permission | Fallback on Denial |
|---|---|---|---|
| **System Settings** | Update pharmacy profile / printing configs | `settings.profile.edit`, `settings.printing.edit` | `403 Forbidden` + Notification |
| **Sales / POS** | Open POS cashier terminal | `sales.pos.access` | POS route blocked |
| **Sales / POS** | Apply discount exceeding employee limit | `sales.discount.privileged` | Trigger Supervisor Override Modal |
| **Sales / POS** | Void or cancel printed invoice | `sales.cancel` | Trigger Supervisor Override Modal |
| **Purchases** | Post received supplier bill | `purchases.post` | Bill saved as draft only |
| **Inventory** | Manual inventory count or adjustment | `inventory.stock.adjust`, `inventory.count.perform` | Read-only inventory screen |
| **Cash / Financial** | Close cash register shift (تقفيل الوردية) | `cash.shift.close` | Cannot lock shift totals |
| **Reports** | Export customer/supplier financial balances | `reports.export.sensitive` | Export buttons disabled & blocked |
| **Legacy Import** | Final migration cutover | `legacy.cutover.authorize` | Operation strictly blocked |
