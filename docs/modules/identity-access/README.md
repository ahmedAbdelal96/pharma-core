# Identity & Access Management (IAM) Module

**Status:** `READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`
**Evidence Date:** 2026-11-18
**Owner:** Principal Identity & Security Architect
**Authority:** [Legacy Schema Inventory](../../database/legacy-schema-inventory.md), [Legacy Relationships](../../database/legacy-relationships.md), [Coverage Matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [Canonical Module Blueprint](../../architecture/CANONICAL_MODULE_BLUEPRINT.md)

---

## 1. Executive Summary & Purpose

The **Identity & Access Management** module is the central security and authorization foundation for PharmaCore. It governs authentication, user accounts, password credentials, active workstation sessions, role-based capabilities, fine-grained permission enforcement, security event auditing, and historical transaction attribution across all commercial pharmacy modules (System Settings, Employees, Products, Inventory, Purchases, Sales/POS, Customers, Cash/Financial, Reports, and Legacy Import).

**DISCOVERY & DESIGN ONLY:** This documentation package establishes the authoritative architectural contract, security model, and migration strategy. In accordance with platform governance, **no application code, authentication middleware, database entities, migrations, or frontend pages are implemented in this task.**

---

## 2. Master Documentation Index

This directory contains the authoritative 11-part deep discovery and technical design study for Identity and Access in PharmaCore:

| Document | Title | Scope & Purpose | Status |
|---|---|---|---|
| [01_LEGACY_IDENTITY_EVIDENCE.md](./01_LEGACY_IDENTITY_EVIDENCE.md) | **Legacy Identity Evidence & Profile** | Profiling of `Employee` (5 rows), `EMP_CONTROL` (197 cols), `user_login` (2,065 rows), and `Jobs` (8 rows). Proves `user_login` is session history, not credentials. Proves `Employee.pass` is unverifiable. | ✅ COMPLETE |
| [02_ACCOUNT_CREDENTIAL_SESSION_DESIGN.md](./02_ACCOUNT_CREDENTIAL_SESSION_DESIGN.md) | **Account, Credential & Session Design** | Domain model separating UserAccount, UserCredential, and UserSession. HttpOnly Cookie vs JWT analysis (Cookie selected). BCrypt work factor 12. | ✅ COMPLETE |
| [03_AUTHORIZATION_AND_PERMISSION_CATALOG.md](./03_AUTHORIZATION_AND_PERMISSION_CATALOG.md) | **Central Permission Catalog** | Authoritative catalog of 80 capability-based permissions across 11 modules (`module.resource.action`). Sensitivity ratings and rules. | ✅ COMPLETE |
| [04_ROLES_AND_SCOPE.md](./04_ROLES_AND_SCOPE.md) | **Roles, Permission Groups & Scope** | 8 canonical system roles (`OWNER`, `MANAGER`, `PHARMACIST`, `CASHIER`, etc.). Strict Job ≠ Role distinction. Direct overrides & anti-escalation rules. | ✅ COMPLETE |
| [05_BOOTSTRAP_RECOVERY_AND_LIFECYCLE.md](./05_BOOTSTRAP_RECOVERY_AND_LIFECYCLE.md) | **Bootstrap, Recovery & Account Lifecycle** | Out-of-band CLI seed command (`--seed-admin`) for initial installation. Table-empty guard. Disaster recovery and account lifecycle states. | ✅ COMPLETE |
| [06_EMPLOYEE_AND_ACTOR_INTEGRATION.md](./06_EMPLOYEE_AND_ACTOR_INTEGRATION.md) | **Employee & Actor Integration Boundary** | Identity ↔ Employees boundary contracts. Immutable transaction attribution (`created_by_user_id`). Inactive staff audit preservation. | ✅ COMPLETE |
| [07_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md](./07_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) | **Product Requirements & Workflows** | 12 detailed user stories, acceptance criteria, supervisor override sequence at POS, and non-negotiable security invariants. | ✅ COMPLETE |
| [08_UX_AND_SECURITY_SCREENS.md](./08_UX_AND_SECURITY_SCREENS.md) | **Security UX & Screen Specifications** | Arabic RTL wireframes for Login, User List, User Drawer, Creation Form, Sessions Dashboard, Audit Log, and Supervisor Dialog. Masking rules. | ✅ COMPLETE |
| [09_BACKEND_POSTGRESQL_AND_CONTRACTS.md](./09_BACKEND_POSTGRESQL_AND_CONTRACTS.md) | **Backend, PostgreSQL Schema & Contracts** | Target schema (8 tables), Npgsql `xmin` concurrency, `ICurrentUserContext` cross-module contract, ASP.NET Core session middleware. | ✅ COMPLETE |
| [10_MIGRATION_AND_RECONCILIATION.md](./10_MIGRATION_AND_RECONCILIATION.md) | **Legacy Migration & Reconciliation** | 4-phase migration plan. Zero password reuse rule. Staging tables design. Historical actor join mapping view (`v_historical_actor_map`). | ✅ COMPLETE |
| [11_THREAT_MODEL_AND_RISKS.md](./11_THREAT_MODEL_AND_RISKS.md) | **Threat Model, Risks & Security Acceptance** | Comprehensive threat review covering 17 material security threats, mitigations, verification methods, and residual risk ratings. | ✅ COMPLETE |

---

## 3. Core Architectural Decisions Summary

1. **Authentication Mechanism: HttpOnly Session Cookies (Selected over JWT):**
   - PharmaCore is deployed as a single modular ASP.NET Core 10 monolith with a same-origin React 19 frontend on local pharmacy servers.
   - Server-side sessions stored in `user_sessions` and referenced by an `HttpOnly`, `SameSite=Strict`, `Secure` cookie eliminate XSS token theft risks and allow **instant remote session revocation**.
   - JWT tokens are NOT used for primary authentication because they cannot be immediately invalidated without complex distributed blacklists and expose tokens to client-side storage vulnerabilities.
2. **Initial Administrator Bootstrap: Server Console CLI Seed (Option B):**
   - No anonymous or public HTTP endpoints are permitted for initial administrative setup.
   - First-run provisioning is executed via `dotnet PharmaCore.Api.dll --seed-admin --username <name>`.
   - Guarded strictly by checking that `user_accounts` is completely empty. Generates a one-time random temporary password with `must_change_on_next_login = true`.
3. **Capability-Based Authorization (80 Permissions across 11 Modules):**
   - Enforcement is strictly based on fine-grained capability codes (`sales.pos.access`, `inventory.stock.adjust`, `cash.adjustment.approve`).
   - Evaluated server-side via ASP.NET Core policy authorization and the public `ICurrentUserContext` service.
4. **Roles as Templates, Not Enforcement Boundaries:**
   - 8 Canonical System Roles: `OWNER`, `MANAGER`, `PHARMACIST`, `CASHIER`, `PURCHASING`, `INVENTORY_CTRL`, `FINANCE`, `AUDITOR`.
   - Built-in system roles cannot be deleted. Users may have multiple roles and direct permission overrides (`GRANT` or `DENY`).
   - Anti-Escalation Rule: An administrator cannot grant any role or permission containing capabilities they do not personally hold.
5. **Organizational Job ≠ Security Role:**
   - Legacy and HR `Jobs` (صيدلاني، كاشير، أمين مخزن) are descriptive organizational titles owned by the Employees module.
   - They do NOT grant security access automatically. Security access requires an explicit role assignment in Identity.
6. **Zero Legacy Credential Reuse:**
   - Legacy `Employee.pass` values are permanently excluded from migration.
   - Staged accounts receive random initial passwords requiring mandatory change on first login.
7. **`EMP_CONTROL` Default Deny:**
   - All 196 legacy control flags are archived as JSONB in staging for evidentiary records.
   - Zero permissions are granted based on legacy flags.
8. **The Last Owner Invariant:**
   - The platform strictly forbids disabling, deleting, or stripping the `OWNER` role from the sole remaining active owner account.

---

## 4. Unresolved Owner Decisions (Decision Register)

The following decisions require explicit sign-off from the pharmacy owner and lead stakeholders before implementation can commence:

| Decision ID | Description | Impacted Scope | Recommended Decision |
|---|---|---|---|
| **D-ID-01** | **Session Timeout & Inactivity Threshold:** Confirm whether cashier workstations timeout after 2 hours of inactivity or stay alive for an entire 8-hour shift. | `02`, `08` | Recommended: 2-hour idle timeout with 2-minute countdown modal. Shift duration 8 hours max. |
| **D-ID-02** | **Failed Login Lockout Duration:** Confirm whether 5 failed login attempts lock the account for 15 minutes or require manual administrator unlock. | `02`, `05`, `07` | Recommended: 15-minute automatic unlock with optional immediate administrative unlock. |
| **D-ID-03** | **Password Complexity Policy:** Confirm if complex passwords (uppercase, lowercase, digits, symbols, min 8 chars) are acceptable to pharmacy staff, or if a simplified PIN/alphanumeric code is required for cashiers. | `02`, `08` | Recommended: Minimum 8 characters with at least one letter and one number for all staff. |
| **D-ID-04** | **Legacy EMP_CONTROL Mapping:** Review the 196 legacy flags. Confirm if any legacy flag should map to a PharmaCore permission or if all flags should be permanently archived with zero access granted. | `01`, `03`, `10` | Recommended: Zero mapping (Default Deny). Grant permissions afresh via standard roles. |
| **D-ID-05** | **Multi-Terminal Concurrent Login:** Confirm whether a single user account may be logged in simultaneously on multiple POS terminals (e.g. pharmacist moving between stations) or if duplicate logins must revoke earlier sessions. | `02`, `05`, `07` | Recommended: Allow multiple sessions across different workstations; log workstation NetBIOS name. |
| **D-ID-06** | **Supervisor POS Override Mechanism:** Confirm whether supervisor overrides for high-impact actions (discounts > 15%, invoice cancellation) use on-screen supervisor password prompt or require physically logging into the terminal. | `07`, `08` | Recommended: On-screen modal prompt returning a single-use 60-second action token. |
| **D-ID-07** | **Legacy Account Provisioning Scope:** Confirm which of the 5 legacy employees should receive active user accounts in the new system versus remaining HR-only historical records. | `01`, `06`, `10` | Recommended: Owner reviews the 5 employees during migration Phase 2 and selects active staff. |

---

## 5. Implementation Readiness Verdict

> **VERDICT: `READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`**

* **Rationale:**
  - The architectural, security, database, UX, and migration designs are fully specified, cohesive, and compliant with all platform rules.
  - However, implementation of entities, middleware, APIs, or screens is **strictly blocked** until the pharmacy owner reviews and signs off on the 7 key operational decisions above (D-ID-01 through D-ID-07), particularly regarding password complexity, shift session duration, and legacy flag archival.
