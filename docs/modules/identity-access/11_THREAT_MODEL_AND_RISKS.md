# 11 — Threat Model & Risk Register

**Module:** Identity & Access Management
**Document status:** APPROVED DESIGN
**Authors:** Security Threat Model Architect (swarm)
**Last updated:** 2026-11-18
**Methodology:** STRIDE-influenced, documentation-first threat model
**Scope:** PharmaCore Identity module — authentication, authorization, session management, bootstrap, audit, PII

---

## 1. Purpose & Scope

This document records all identified security threats against the PharmaCore Identity & Access Management system, their mitigations, verification requirements, and residual risks. It is a living document — each threat must be revisited at implementation review and updated when the residual risk changes.

**In scope:**
- Credential storage and verification
- Authentication (login, failed attempts, lockout)
- Session management (creation, validation, revocation)
- Authorization (role/permission checks, privilege escalation)
- Bootstrap / first-admin creation
- Audit log integrity
- Sensitive data exposure (PII, financial)
- Legacy migration credential handling

**Out of scope:**
- Network-layer attacks (TLS configuration, firewall rules) — handled by infrastructure/ops
- Physical server security — handled by pharmacy owner / hosting provider
- Operating system vulnerabilities — handled by patching policy

---

## 2. Threat Rating Scale

| Rating | Meaning |
|---|---|
| **LOW** | Mitigation is implemented and verified. Residual attack surface is minimal. |
| **MEDIUM** | Mitigation exists but requires consistent coverage, ongoing test discipline, or manual review. |
| **HIGH** | Mitigation depends on an unresolved external decision or is not yet implemented. Active open risk. |
| **CRITICAL** | Unmitigated threat with potential for catastrophic impact. Blocks release. |

---

## 3. Threat Catalog

### CRED-01 — Credential Theft via Password Storage Breach

| Field | Detail |
|---|---|
| **Threat ID** | CRED-01 |
| **Name** | Credential theft via password storage breach |
| **Category** | Information Disclosure |
| **Entry Point** | Direct database access (breach, compromised DBA account, SQL injection) |
| **Impact** | All user account passwords compromised if storage is weak |
| **Mitigation** | BCrypt with work factor 12 applied to every password before storage. Passwords stored in a separate `user_credentials` table (not on `user_accounts`). Plaintext passwords **never** stored, logged, or transmitted. BCrypt's adaptive cost factor survives hardware speed improvements by raising work factor at migration time. |
| **Verification** | Code review: confirm `BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12)` is the only password hashing path. Confirm no raw password column exists in any table. Run a migration assertion: SELECT any `credential_hash` → verify it begins with `$2a$12$`. |
| **Residual Risk** | **LOW** — if BCrypt implementation is correct and work factor is not reduced |
| **Implementation Gate** | CRED-01-GATE: Code review sign-off on BCrypt implementation before Identity module ships |

---

### CRED-02 — Legacy Password Exposure

| Field | Detail |
|---|---|
| **Threat ID** | CRED-02 |
| **Name** | Legacy password exposure via migration |
| **Category** | Information Disclosure |
| **Entry Point** | Legacy SQL Server `Employee.pass` column; migration code; code inspection |
| **Impact** | Real pharmacy employee credentials exposed — varchar(50) may contain plaintext, MD5, or SHA1 (all trivially reversible). Employees likely reuse passwords on personal accounts. |
| **Mitigation** | **DO NOT** import `Employee.pass` into any PharmaCore table. Migration SQL must never include `SELECT pass` or `INSERT INTO user_credentials ... (pass)`. All migrated employee accounts receive `must_change_on_next_login = true`. Migrated accounts are issued a generated temporary password, not derived from legacy hash. |
| **Verification** | Migration code review: grep for `\.pass` in all migration scripts and ETL code — zero occurrences permitted. Automated check: confirm no `credential_hash` in `user_credentials` matches the MD5 or SHA1 of any string derivable from legacy employee data. |
| **Residual Risk** | **LOW** — if migration exclusion rule is enforced at code review |
| **Implementation Gate** | CRED-02-GATE: Migration code review must explicitly confirm pass column exclusion before any migration run |

---

### AUTH-01 — Brute-Force Login

| Field | Detail |
|---|---|
| **Threat ID** | AUTH-01 |
| **Name** | Brute-force credential attack |
| **Category** | Elevation of Privilege / Spoofing |
| **Entry Point** | `POST /api/auth/login` |
| **Impact** | Account compromise through automated password guessing |
| **Mitigation** | After 5 consecutive failed login attempts (tracked in `user_accounts.failed_login_count`), account transitions to LOCKED state for 15 minutes (`locked_until` timestamp set). Lockout is per-account, not per-IP, to avoid IP-spoofing bypass. BCrypt's inherent slowness (≈300ms at WF12) further limits attempt rate. |
| **Verification** | Integration test: submit 6 failed login attempts for the same account → 6th attempt returns HTTP 429 or account-locked error. Verify `locked_until` is set. Verify 7th attempt during lock window also fails. Verify auto-unlock after timeout. |
| **Residual Risk** | **LOW** |
| **Implementation Gate** | AUTH-01-GATE: Lockout integration test in CI before Identity module ships |

---

### AUTH-02 — Session Hijacking

| Field | Detail |
|---|---|
| **Threat ID** | AUTH-02 |
| **Name** | Session hijacking via network interception |
| **Category** | Spoofing |
| **Entry Point** | Network interception of session cookie on HTTP or misconfigured HTTPS |
| **Impact** | Full account access until session expires or is revoked |
| **Mitigation** | Session cookie attributes: `HttpOnly` (not accessible via JavaScript), `Secure` (never sent over HTTP), `SameSite=Strict` (not sent with cross-origin requests). HTTPS enforced at reverse-proxy level (HSTS recommended). Pharmacy operates on a closed LAN — HTTPS still required. |
| **Verification** | Browser DevTools: open Application → Cookies → confirm session cookie has HttpOnly ✓, Secure ✓, SameSite: Strict. `document.cookie` in browser console must NOT return the session cookie. |
| **Residual Risk** | **LOW** — with HTTPS enforced |
| **Implementation Gate** | AUTH-02-GATE: Cookie attribute verification in browser testing before ship |

---

### AUTH-03 — Session Fixation

| Field | Detail |
|---|---|
| **Threat ID** | AUTH-03 |
| **Name** | Session fixation attack |
| **Category** | Spoofing |
| **Entry Point** | Attacker provides a known session ID before the victim logs in |
| **Impact** | Attacker takes over an authenticated session using the pre-established session ID |
| **Mitigation** | On **every** successful login, generate a **new** session token (UUID v4 from CSPRNG). The pre-login session ID (if any) is **never** reused or promoted — it is discarded. The new session ID is what gets stored in `user_sessions` and returned in the cookie. |
| **Verification** | Test: (1) Record any session cookie before login. (2) Log in successfully. (3) Verify the session cookie value has changed. (4) Verify the old session ID, if used in a request, returns 401. |
| **Residual Risk** | **LOW** — if session ID regeneration is implemented on login |
| **Implementation Gate** | AUTH-03-GATE: Session regeneration test before ship |

---

### AUTH-04 — Cross-Site Request Forgery (CSRF)

| Field | Detail |
|---|---|
| **Threat ID** | AUTH-04 |
| **Name** | CSRF via cookie-based session |
| **Category** | Tampering |
| **Entry Point** | Malicious website makes cross-origin state-changing POST/PUT/DELETE requests using the victim's browser cookie |
| **Impact** | Unauthorized state-changing actions (e.g., create user, change password, modify settings) performed on behalf of a logged-in user |
| **Mitigation** | (1) `SameSite=Strict` cookie attribute prevents cookie from being sent on cross-origin navigations. (2) ASP.NET Core AntiForgery middleware for all state-changing endpoints. (3) CORS policy: explicit allowed origins only (no wildcard), credentials mode restricted. |
| **Verification** | Test: from a different origin (e.g., local HTML file), issue a cross-origin POST to a protected endpoint with a known session cookie → request must be rejected (CORS preflight failure or 403). |
| **Residual Risk** | **LOW** |
| **Implementation Gate** | AUTH-04-GATE: CORS + AntiForgery configuration review before ship |

---

### PRIV-01 — Privilege Escalation via Role Assignment

| Field | Detail |
|---|---|
| **Threat ID** | PRIV-01 |
| **Name** | Privilege escalation through role assignment |
| **Category** | Elevation of Privilege |
| **Entry Point** | `POST /api/identity/users/{id}/roles` or any role-assignment endpoint |
| **Impact** | A lower-privileged user grants themselves or others permissions they should not have |
| **Mitigation** | Service layer enforces: the **assigning user** must themselves possess all permissions contained in the role being assigned (or possess `identity.permissions.assign` with explicit scope). An ADMIN cannot assign a role that contains permissions the ADMIN does not hold. Only OWNER can grant OWNER-level roles. |
| **Verification** | Test: (1) Log in as a user with limited permissions. (2) Attempt to assign an ADMIN role to self → must return 403. (3) Attempt to assign a role containing a permission the actor doesn't hold → must return 403. |
| **Residual Risk** | **LOW** — if backend service enforces consistently |
| **Implementation Gate** | PRIV-01-GATE: Role assignment authorization test before ship |

---

### PRIV-02 — EMP_CONTROL Flag Misinterpretation ⚠️ OPEN RISK

| Field | Detail |
|---|---|
| **Threat ID** | PRIV-02 |
| **Name** | EMP_CONTROL flag misinterpretation leading to incorrect permission grants |
| **Category** | Elevation of Privilege |
| **Entry Point** | Legacy migration code; EMP_CONTROL data processing; any permission assignment that reads legacy flags |
| **Impact** | An opaque, undocumented legacy flag (one of 196 columns in EMP_CONTROL) is mapped to a modern PharmaCore permission incorrectly, granting unintended access — e.g., flag A3 intended for "print invoices" is mapped to "approve credit sales," giving a cashier financial approval authority. At scale (196 flags × 5 employees currently, potentially more in restored backups), misinterpretation risk is HIGH. |
| **Mitigation** | **DEFAULT DENY ALL:** No permission is granted from any EMP_CONTROL flag without an explicit, documented owner + architect approval per flag. All 196 raw flag values are preserved verbatim in a `legacy_control_flags JSONB` column in the `legacy_identity_evidence` staging table. No automatic mapping from legacy flags to `role_assignments` or `permission_assignments`. Mapping decisions are recorded in `docs/database/legacy-mapping-decisions/EMP_CONTROL_FLAG_MAP.md` with status VERIFIED/INFERRED/REJECTED per flag. |
| **Verification** | Audit before any migration run: confirm zero rows exist in `permission_assignments` where `source = 'legacy_emp_control'` without a corresponding VERIFIED entry in the flag map. Code review: grep migration scripts for EMP_CONTROL column references → each reference must have a documented mapping decision. |
| **Residual Risk** | **HIGH** — OPEN RISK. Residual drops to LOW only after all 196 flags are reviewed and decisions documented by pharmacy owner + architect. This review is not yet scheduled. |
| **Implementation Gate** | PRIV-02-GATE: **BLOCKING.** No permissions may be derived from EMP_CONTROL data until the flag map document exists with owner sign-off on each flag. |

> [!CAUTION]
> PRIV-02 is the highest-residual-risk open item in this threat model. It cannot be resolved by engineering alone — it requires the pharmacy owner to review each of the 196 flags and confirm their intended meaning. Until this review is complete, all migrated accounts are issued ZERO legacy-derived permissions and must be configured manually post-migration.

---

### PRIV-03 — Frontend-Only Authorization

| Field | Detail |
|---|---|
| **Threat ID** | PRIV-03 |
| **Name** | Frontend-only authorization bypass |
| **Category** | Elevation of Privilege |
| **Entry Point** | Direct HTTP API calls to protected endpoints, bypassing the browser UI |
| **Impact** | An attacker or curious employee with network access issues API requests directly (e.g., with curl or Postman), bypassing UI permission checks and accessing data or performing actions the UI would have hidden |
| **Mitigation** | Every API endpoint enforces authorization **server-side** using ASP.NET Core authorization policies. Frontend permission checks (hiding buttons, suppressing routes) are **UX convenience only** — they are explicitly NOT a security boundary. API controllers apply `[Authorize(Policy = "...")]` attributes. The service layer performs a second authorization check for sensitive operations. |
| **Verification** | Automated test suite (per endpoint): (1) Unauthenticated call to any protected endpoint → 401. (2) Authenticated call without required permission → 403. (3) These tests run in CI — not manual-only. |
| **Residual Risk** | **LOW** — if backend enforces consistently across all endpoints |
| **Implementation Gate** | PRIV-03-GATE: Authorization test coverage must include every new controller endpoint before merge |

---

### PRIV-04 — Insecure Direct Object Reference (IDOR)

| Field | Detail |
|---|---|
| **Threat ID** | PRIV-04 |
| **Name** | IDOR via manipulated resource IDs |
| **Category** | Information Disclosure / Elevation of Privilege |
| **Entry Point** | Any API endpoint that accepts a resource ID in the URL, body, or query parameter (e.g., `GET /api/identity/users/{id}`, `GET /api/sales/bills/{id}`) |
| **Impact** | An authenticated user with access to their own resources manipulates an ID in the request to access another user's data or another employee's records |
| **Mitigation** | Service layer validates that the **authenticated actor** has permission to access the **specific resource**, not just the resource type. For user management: only ADMIN/OWNER can view other users' accounts. For employee records: `employees.detail.view` permission checked per record. For financial data: scope validated against allowed branches/registers. |
| **Verification** | Per-endpoint test: (1) Authenticate as User A. (2) Request a resource belonging to User B using User B's UUID. (3) Assert 403 response. (4) This test must exist for every endpoint that accepts a user/employee/account ID. Currently requires manual test authoring discipline. |
| **Residual Risk** | **MEDIUM** — Mitigation design is correct, but complete coverage depends on test discipline per endpoint. No automated enforcement of "every endpoint has an IDOR test." |
| **Implementation Gate** | PRIV-04-GATE: IDOR test required for every endpoint accepting an owner-scoped resource ID before merge |

---

### SESSION-01 — Reuse of Revoked Session

| Field | Detail |
|---|---|
| **Threat ID** | SESSION-01 |
| **Name** | Revoked session replay |
| **Category** | Spoofing |
| **Entry Point** | Replaying a session cookie after logout, account suspension, or admin revocation |
| **Impact** | An attacker who captured a session cookie (e.g., from browser history, network sniff, or stolen device) replays it after the legitimate user logged out |
| **Mitigation** | Every authenticated request validates the session token against the `user_sessions` table. Session rows contain `revoked_at` and `is_active` fields. Logout sets `revoked_at = now()`. Account suspension revokes all sessions. Admin revoke sets `revoked_at`. Any request presenting a revoked session token receives 401. |
| **Verification** | Test: (1) Log in, capture session cookie. (2) Log out. (3) Replay captured cookie in a new request → must return 401. (4) Same test for account-suspension revocation. |
| **Residual Risk** | **LOW** |
| **Implementation Gate** | SESSION-01-GATE: Revoked-session replay test before ship |

---

### SESSION-02 — Expired Account with Active Sessions

| Field | Detail |
|---|---|
| **Threat ID** | SESSION-02 |
| **Name** | Disabled account with live sessions continues acting |
| **Category** | Elevation of Privilege |
| **Entry Point** | Account is suspended or deactivated while one or more sessions are active (user is mid-shift at a POS) |
| **Impact** | A suspended employee continues to perform transactions until their session expires naturally |
| **Mitigation** | Account suspension and deactivation are **synchronous** operations: they revoke all `user_sessions` rows in the same database transaction as the status change. Next request by the now-disabled user presents a revoked session → 401. No grace period. |
| **Verification** | Test: (1) Log in as User A — session is active. (2) From an admin session, suspend User A. (3) Issue the next request as User A with the same session cookie → must return 401. (4) Verify `user_sessions.revoked_at` is set for all User A's sessions. |
| **Residual Risk** | **LOW** — if revocation is synchronous (same transaction) |
| **Implementation Gate** | SESSION-02-GATE: Suspension-with-active-session test before ship |

---

### BOOTSTRAP-01 — Administrator Bootstrap Abuse

| Field | Detail |
|---|---|
| **Threat ID** | BOOTSTRAP-01 |
| **Name** | Unauthorized administrator account creation via bootstrap |
| **Category** | Elevation of Privilege |
| **Entry Point** | `--seed-admin` CLI flag on a non-empty database |
| **Impact** | An attacker with access to the server console creates a new OWNER account |
| **Mitigation** | (1) `--seed-admin` only executes when `user_accounts` table is completely empty — guard check inside a serializable PostgreSQL transaction with advisory lock. (2) Flag is processed at startup, not via any web endpoint. (3) Requires physical server console access (or authenticated RDP) — the same access level needed to start the application. (4) On non-empty DB: exits with error; no account created. |
| **Verification** | Test: (1) With at least one row in `user_accounts`, run `--seed-admin`. (2) Verify process exits with non-zero code and error message. (3) Verify no new row was inserted. |
| **Residual Risk** | **LOW** — requires physical server access; table-empty guard prevents silent re-trigger |
| **Implementation Gate** | BOOTSTRAP-01-GATE: Non-empty-DB rejection test before ship |

---

### AUDIT-01 — Audit Log Manipulation

| Field | Detail |
|---|---|
| **Threat ID** | AUDIT-01 |
| **Name** | Security audit log tampering or deletion |
| **Category** | Tampering / Repudiation |
| **Entry Point** | Direct PostgreSQL access with application DB credentials; compromised ADMIN account |
| **Impact** | Security events (failed logins, permission changes, bootstrap) removed from audit log, enabling cover-up of a breach or insider threat |
| **Mitigation** | (1) The application database user (`pharmacore_app`) has **INSERT only** on `security_audit_log` — no UPDATE, no DELETE. This is enforced at the PostgreSQL GRANT level, not just application policy. (2) A separate audit DB user (`pharmacore_audit_reader`) has SELECT-only access for reporting. (3) Audit writes are synchronous with the operations they record. (4) Future consideration: separate PostgreSQL audit database with no DELETE privilege for any application user (reduces to append-only via architecture). |
| **Verification** | Verify via `psql`: `\dp security_audit_log` — confirm `pharmacore_app` has INSERT but not UPDATE or DELETE. Write a test: attempt DELETE from `security_audit_log` using application credentials → must fail with permission error. |
| **Residual Risk** | **MEDIUM** — No hardware write-once storage. A compromised PostgreSQL superuser (DBA) or server admin could still modify the log. Full tamper-evidence would require an external immutable log sink (not in current scope). |
| **Implementation Gate** | AUDIT-01-GATE: PostgreSQL GRANT verification script run as part of deployment checklist |

---

### DATA-01 — Sensitive Financial Data Leakage

| Field | Detail |
|---|---|
| **Threat ID** | DATA-01 |
| **Name** | Unauthorized financial data exposure |
| **Category** | Information Disclosure |
| **Entry Point** | API responses for cash reports, daily closing, credit sales — without adequate permission enforcement |
| **Impact** | Cashiers, sales staff, or external parties access financial summaries, cash totals, or commission reports they are not authorized to view |
| **Mitigation** | Permissions `cash.view`, `cash.close`, `reports.financial.view`, `reports.financial.export` are required server-side for all financial data endpoints. Frontend hides these sections — but server enforces independently (see PRIV-03). |
| **Verification** | Test: authenticated user without `cash.view` permission calls `GET /api/reports/cash-summary` → must return 403. Same for each financial permission scope. |
| **Residual Risk** | **LOW** — if backend enforces consistently |
| **Implementation Gate** | DATA-01-GATE: Financial endpoint authorization tests before Reports module ships |

---

### DATA-02 — Account Enumeration

| Field | Detail |
|---|---|
| **Threat ID** | DATA-02 |
| **Name** | Username enumeration via login response |
| **Category** | Information Disclosure |
| **Entry Point** | `POST /api/auth/login` response body or HTTP status code differences |
| **Impact** | Attacker confirms which usernames are valid, enabling targeted attacks |
| **Mitigation** | All authentication failures return the **same** error message regardless of whether the username exists or the password is wrong: `"اسم المستخدم أو كلمة المرور غير صحيحة"`. Same HTTP status code (401 or 400) for both cases. Response timing normalized using BCrypt dummy hash comparison for non-existent usernames (to prevent timing-based enumeration). |
| **Verification** | Test: (1) POST login with valid username + wrong password → record response body and status. (2) POST login with invalid username + any password → compare response body and status. Both must be identical. Timing: measure response time for both cases — must be within acceptable range (BCrypt ensures this). |
| **Residual Risk** | **LOW** |
| **Implementation Gate** | DATA-02-GATE: Enumeration equivalence test before ship |

---

### PII-01 — Employee Personal Data Exposure

| Field | Detail |
|---|---|
| **Threat ID** | PII-01 |
| **Name** | Employee PII/sensitive field leakage without adequate permission |
| **Category** | Information Disclosure |
| **Entry Point** | `GET /api/employees/{id}` or employee list endpoints — returning sensitive fields to users with only `employees.detail.view` |
| **Impact** | Salary, national ID number (`card_id`), personal mobile, home address, cash advance amount, commission rates — all exposed to any employee with basic HR read access |
| **Mitigation** | API response DTOs apply field-level masking based on permissions. `employees.detail.view` returns name, role, contact (if appropriate). `employees.sensitive.view` required for: salary fields (`basic_salary`, `more_salary`, `absence_money`, `cash_advance`), national ID (`card_id`, `card_date`, `card_place`), commission rates, financial limits (`max_disc_per`, `max_disc_money`). Without `employees.sensitive.view`, these fields are **absent** from the response (not masked with asterisks — simply not included). |
| **Verification** | Test: (1) Authenticate as a user without `employees.sensitive.view`. (2) Call `GET /api/employees/{id}`. (3) Verify response body does not contain `basic_salary`, `card_id`, or `cash_advance` fields. (4) Authenticate as a user WITH `employees.sensitive.view` → fields must be present. |
| **Residual Risk** | **LOW** — if API enforces field-level masking consistently |
| **Implementation Gate** | PII-01-GATE: Sensitive-field masking test for every Employees API endpoint before ship |

---

## 4. Risk Summary

### 4.1 Residual Risk Register

| Threat ID | Name | Residual Risk | Status |
|---|---|---|---|
| CRED-01 | Password storage breach | LOW | Mitigated (pending gate) |
| CRED-02 | Legacy password exposure | LOW | Mitigated (pending gate) |
| AUTH-01 | Brute-force login | LOW | Mitigated (pending gate) |
| AUTH-02 | Session hijacking | LOW | Mitigated (pending gate) |
| AUTH-03 | Session fixation | LOW | Mitigated (pending gate) |
| AUTH-04 | CSRF | LOW | Mitigated (pending gate) |
| PRIV-01 | Privilege escalation via role assignment | LOW | Mitigated (pending gate) |
| **PRIV-02** | **EMP_CONTROL flag misinterpretation** | **HIGH ⚠️** | **OPEN — owner review required** |
| PRIV-03 | Frontend-only authorization | LOW | Mitigated (pending gate) |
| PRIV-04 | IDOR via manipulated IDs | MEDIUM | Design correct; test coverage ongoing |
| SESSION-01 | Revoked session replay | LOW | Mitigated (pending gate) |
| SESSION-02 | Disabled account with live sessions | LOW | Mitigated (pending gate) |
| BOOTSTRAP-01 | Bootstrap abuse | LOW | Mitigated (pending gate) |
| AUDIT-01 | Audit log manipulation | MEDIUM | Partial mitigation; no hardware write-once |
| DATA-01 | Financial data leakage | LOW | Mitigated (pending gate) |
| DATA-02 | Account enumeration | LOW | Mitigated (pending gate) |
| PII-01 | Employee PII exposure | LOW | Mitigated (pending gate) |

**Total:** 17 threats
**HIGH:** 1 (PRIV-02 — open)
**MEDIUM:** 2 (PRIV-04, AUDIT-01)
**LOW:** 14

### 4.2 Implementation Gates (Checklist for Shipping)

Before the Identity module is considered ready for production, every gate below must be signed off:

| Gate ID | Threat | Action |
|---|---|---|
| CRED-01-GATE | CRED-01 | Code review: BCrypt WF12 confirmed, no plaintext column |
| CRED-02-GATE | CRED-02 | Migration code review: `Employee.pass` not imported |
| AUTH-01-GATE | AUTH-01 | Integration test: 6 failures → locked response |
| AUTH-02-GATE | AUTH-02 | Browser test: cookie attributes verified |
| AUTH-03-GATE | AUTH-03 | Test: session ID changes after login |
| AUTH-04-GATE | AUTH-04 | Config review: CORS + AntiForgery |
| PRIV-01-GATE | PRIV-01 | Test: role assignment permission enforcement |
| **PRIV-02-GATE** | **PRIV-02** | **BLOCKING: EMP_CONTROL flag map with owner sign-off** |
| PRIV-03-GATE | PRIV-03 | Test suite: 401/403 for all protected endpoints |
| PRIV-04-GATE | PRIV-04 | Per-endpoint IDOR test for all owner-scoped resources |
| SESSION-01-GATE | SESSION-01 | Test: logout → replay → 401 |
| SESSION-02-GATE | SESSION-02 | Test: suspend mid-session → 401 |
| BOOTSTRAP-01-GATE | BOOTSTRAP-01 | Test: seed on non-empty DB → rejected |
| AUDIT-01-GATE | AUDIT-01 | DB GRANT verification: no DELETE on audit log |
| DATA-01-GATE | DATA-01 | Test: financial endpoints reject non-permitted callers |
| DATA-02-GATE | DATA-02 | Test: enumeration equivalence |
| PII-01-GATE | PII-01 | Test: sensitive fields absent without permission |

### 4.3 Open Risk — PRIV-02 Tracking

> [!CAUTION]
> **PRIV-02 (EMP_CONTROL flag misinterpretation) is an OPEN HIGH-RISK item.**
>
> This risk cannot be closed by engineering decisions alone. It requires the pharmacy owner to participate in a structured review of all 196 EMP_CONTROL columns to establish:
> 1. What each flag controlled in the legacy system
> 2. Whether that capability maps to a modern PharmaCore permission
> 3. Whether any migrated employee should receive that permission
>
> Until that review is documented in `docs/database/legacy-mapping-decisions/EMP_CONTROL_FLAG_MAP.md` and signed off, **zero permissions are derived from EMP_CONTROL data**. All migrated accounts start with explicit, manually-granted roles only.

---

## 5. Threat Model Maintenance

This document must be updated when:

1. A new API endpoint is added to the Identity module.
2. A session management mechanism changes (e.g., switching from cookies to tokens).
3. A new data sensitivity category is introduced.
4. A gate is closed (update residual risk from PENDING to LOW/MEDIUM/HIGH).
5. PRIV-02 owner review is completed.

Review cadence: at the start of each Identity module implementation sprint, and at every milestone review.
