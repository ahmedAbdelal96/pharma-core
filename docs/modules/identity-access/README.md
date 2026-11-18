# Identity & Access Management (IAM) Module

**Status:** `IMPLEMENTED FOUNDATION — OWNER REVIEW FOR OPERATING POLICY REMAINS`
**Evidence Date:** 2026-11-18
**Owner:** Principal Identity & Security Architect
**Authority:** [Legacy Schema Inventory](../../database/legacy-schema-inventory.md), [Legacy Relationships](../../database/legacy-relationships.md), [Coverage Matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [Canonical Module Blueprint](../../architecture/CANONICAL_MODULE_BLUEPRINT.md)

---

## 1. Executive Summary & Purpose

The **Identity & Access Management** module is the central security and authorization foundation for PharmaCore. It governs authentication, user accounts, password credentials, active workstation sessions, role-based capabilities, fine-grained permission enforcement, security event auditing, and historical transaction attribution across all commercial pharmacy modules (System Settings, Employees, Products, Inventory, Purchases, Sales/POS, Customers, Cash/Financial, Reports, and Legacy Import).

The discovery and design package remains the authority for the security model and migration strategy. The approved foundation is implemented under `backend/src/PharmaCore.Api/Modules/Identity/`, `backend/src/PharmaCore.Api/Common/`, and `frontend/src/modules/identity/`. The implementation does not authorize future pharmacy modules or a live legacy connection.

Implemented boundaries include server-side PostgreSQL sessions, first-install bootstrap, PasswordHasher credentials, 80 seeded permission codes, eight seeded roles, direct GRANT/DENY overrides, employee-account linking, immutable security audit records, permission-aware APIs, and Arabic RTL administration screens. Verification evidence is recorded in [13_IMPLEMENTATION_VERIFICATION.md](./13_IMPLEMENTATION_VERIFICATION.md) and the database mapping decision log.

---

## 2. Master Documentation Index

This directory contains the reviewed 12-document discovery and technical design study for Identity and Access in PharmaCore. It is not implementation authority until the owner decisions below are approved:

| Document | Title | Scope & Purpose | Status |
|---|---|---|---|
| [01_LEGACY_IDENTITY_EVIDENCE.md](./01_LEGACY_IDENTITY_EVIDENCE.md) | **Legacy Identity Evidence & Profile** | Aggregate-only isolated profile of `Employee` (5 rows), `EMP_CONTROL` (197 columns), `user_login` (2,065 rows), and `Jobs` (8 rows). | REVIEWED — OWNER APPROVAL REQUIRED |
| [02_ACCOUNT_CREDENTIAL_SESSION_DESIGN.md](./02_ACCOUNT_CREDENTIAL_SESSION_DESIGN.md) | **Account, Credential & Session Design** | Separate UserAccount, UserCredential, and UserSession model; server-side cookie session; official ASP.NET Core PasswordHasher boundary. | REVIEWED — OWNER APPROVAL REQUIRED |
| [03_AUTHORIZATION_AND_PERMISSION_CATALOG.md](./03_AUTHORIZATION_AND_PERMISSION_CATALOG.md) | **Central Permission Catalog** | Proposed catalog of exactly 80 capability-based permissions and default-deny resolution. | REVIEWED — OWNER APPROVAL REQUIRED |
| [04_ROLES_AND_SCOPE.md](./04_ROLES_AND_SCOPE.md) | **Roles, Permission Groups & Scope** | 8 proposed system roles, strict Job ≠ Role distinction, direct overrides, and explicit store scope. | REVIEWED — OWNER APPROVAL REQUIRED |
| [05_BOOTSTRAP_RECOVERY_AND_LIFECYCLE.md](./05_BOOTSTRAP_RECOVERY_AND_LIFECYCLE.md) | **Bootstrap, Recovery & Account Lifecycle** | Safe first-install bootstrap, non-destructive recovery, and explicit account lifecycle states. | REVIEWED — OWNER APPROVAL REQUIRED |
| [06_EMPLOYEE_AND_ACTOR_INTEGRATION.md](./06_EMPLOYEE_AND_ACTOR_INTEGRATION.md) | **Employee & Actor Integration Boundary** | Identity ↔ Employees boundary contracts. Immutable transaction attribution and historical actor preservation. | REVIEWED — OWNER APPROVAL REQUIRED |
| [07_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md](./07_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) | **Product Requirements & Workflows** | User stories, acceptance criteria, supervisor override sequence, and security invariants. | REVIEWED — OWNER APPROVAL REQUIRED |
| [08_UX_AND_SECURITY_SCREENS.md](./08_UX_AND_SECURITY_SCREENS.md) | **Security UX & Screen Specifications** | Arabic RTL security screens, masking rules, and permission-aware states. | REVIEWED — OWNER APPROVAL REQUIRED |
| [09_BACKEND_POSTGRESQL_AND_CONTRACTS.md](./09_BACKEND_POSTGRESQL_AND_CONTRACTS.md) | **Backend, PostgreSQL Schema & Contracts** | Target contracts, Npgsql 10.0.2 concurrency mapping, `ICurrentUserContext`, and session boundary. | REVIEWED — OWNER APPROVAL REQUIRED |
| [10_MIGRATION_AND_RECONCILIATION.md](./10_MIGRATION_AND_RECONCILIATION.md) | **Legacy Migration & Reconciliation** | Evidence-preserving staging, zero password reuse, deterministic identity mapping, and historical actor reconciliation. | REVIEWED — OWNER APPROVAL REQUIRED |
| [11_THREAT_MODEL_AND_RISKS.md](./11_THREAT_MODEL_AND_RISKS.md) | **Threat Model, Risks & Security Acceptance** | Material security threats, mitigations, verification methods, and residual risk ratings. | REVIEWED — OWNER APPROVAL REQUIRED |
| [12_PERMISSION_REFERENCE_RECONCILIATION.md](./12_PERMISSION_REFERENCE_RECONCILIATION.md) | **Permission Reference Reconciliation** | Reconciles permission-like references across existing design documents against the 80-code catalog. | REVIEWED — OWNER APPROVAL REQUIRED |

---

## 3. Core Architectural Decisions Summary

1. **Authentication Mechanism: HttpOnly Session Cookies (Selected over JWT):**
   - PharmaCore is deployed as a single modular ASP.NET Core 10 monolith with a same-origin React 19 frontend on local pharmacy servers.
   - Server-side sessions stored in `user_sessions` and referenced by an `HttpOnly`, `SameSite=Strict`, `Secure` cookie eliminate XSS token theft risks and allow **instant remote session revocation**.
   - JWT tokens are NOT used for primary authentication because they cannot be immediately invalidated without complex distributed blacklists and expose tokens to client-side storage vulnerabilities.
2. **Initial Administrator Bootstrap: Safe First-Install Provisioning:**
   - No anonymous or public HTTP endpoints are permitted for initial administrative setup.
   - Provisioning is allowed only during a verified first-install transaction when the database is empty and a bootstrap marker is absent. No recovery path deletes identities or security history.
3. **Capability-Based Authorization (80 Proposed Permissions across 11 Modules):**
   - Enforcement is strictly based on fine-grained capability codes (`sales.pos.access`, `inventory.stock.adjust`, `cash.adjustment.approve`).
   - Evaluated server-side via ASP.NET Core policy authorization and the public `ICurrentUserContext` service.
4. **Roles as Templates, Not Enforcement Boundaries:**
   - 8 Canonical System Roles: `OWNER`, `MANAGER`, `PHARMACIST`, `CASHIER`, `PURCHASING`, `INVENTORY_CTRL`, `FINANCE`, `AUDITOR`.
   - Built-in system roles cannot be deleted. Users may have multiple roles and direct permission overrides (`GRANT` or `DENY`); role-level DENY is not supported.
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

## 4. Operating Defaults and Unresolved Owner Decisions (Decision Register)

The implementation uses explicit, reviewable defaults for the secure foundation: 720-minute idle session timeout with 60-minute renewal-write throttling; five failed attempts followed by a 15-minute lockout; minimum eight-character passwords containing a letter and a digit; multiple concurrent sessions; and zero automatic permission grants from legacy job/control fields. These are configuration and security boundaries, not silent legacy mappings. Owner decisions still remain open for cashier workflow details, supervisor POS overrides, the selected legacy employees to enroll, and final cutover policy.

The following decisions require explicit sign-off from the pharmacy owner and lead stakeholders before implementation can commence:

| Decision ID | Description | Impacted Scope | Recommended Decision |
|---|---|---|---|
| **D-ID-01** | **Session Timeout & Inactivity Threshold:** Confirm whether cashier workstations timeout after 2 hours of inactivity or stay alive for an entire 8-hour shift. | `02`, `08` | Implemented foundation default: 720-minute idle timeout with a 60-minute renewal-write throttle. Final cashier/shift policy remains an owner decision. |
| **D-ID-02** | **Failed Login Lockout Duration:** Confirm whether 5 failed login attempts lock the account for 15 minutes or require manual administrator unlock. | `02`, `05`, `07` | Recommended: 15-minute automatic unlock with optional immediate administrative unlock. |
| **D-ID-03** | **Password Complexity Policy:** Confirm if complex passwords (uppercase, lowercase, digits, symbols, min 8 chars) are acceptable to pharmacy staff, or if a simplified PIN/alphanumeric code is required for cashiers. | `02`, `08` | Implemented foundation default: minimum 8 characters with at least one letter and one number; no legacy password-hash reuse. Cashier-specific policy remains an owner decision. |
| **D-ID-04** | **Legacy EMP_CONTROL Mapping:** Review the 196 legacy flags. Confirm if any legacy flag should map to a PharmaCore permission or if all flags should be permanently archived with zero access granted. | `01`, `03`, `10` | Recommended: Zero mapping (Default Deny). Grant permissions afresh via standard roles. |
| **D-ID-05** | **Multi-Terminal Concurrent Login:** Confirm whether a single user account may be logged in simultaneously on multiple POS terminals (e.g. pharmacist moving between stations) or if duplicate logins must revoke earlier sessions. | `02`, `05`, `07` | Implemented foundation default: allow multiple sessions and support explicit session revocation. Workstation identity and final POS policy remain owner decisions. |
| **D-ID-06** | **Supervisor POS Override Mechanism:** Confirm whether supervisor overrides for high-impact actions (discounts > 15%, invoice cancellation) use on-screen supervisor password prompt or require physically logging into the terminal. | `07`, `08` | Recommended: On-screen modal prompt returning a single-use 60-second action token. |
| **D-ID-07** | **Legacy Account Provisioning Scope:** Confirm which of the 5 legacy employees should receive active user accounts in the new system versus remaining HR-only historical records. | `01`, `06`, `10` | Recommended: Owner reviews the 5 employees during migration Phase 2 and selects active staff. |

---

## 5. Implementation Readiness Verdict

> **VERDICT: `FOUNDATION IMPLEMENTED — READY FOR INDEPENDENT CODE REVIEW`**

* **Rationale:**
  - The architectural, security, database, UX, and migration designs are fully specified, cohesive, and compliant with all platform rules.
  - Remaining owner decisions must not be used to bypass the implemented security boundary. They gate later pharmacy workflows and operational policy refinement, not review of the delivered Identity foundation.
