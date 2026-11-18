# Identity Module — Backend, PostgreSQL Schema & Public Contracts

**Implementation status:** The contracts in this document are implemented for the Identity foundation as of 2026-11-18. The historical gap inventory below is retained as the design baseline; where it says `MISSING`, the current implementation is documented in [13_IMPLEMENTATION_VERIFICATION.md](./13_IMPLEMENTATION_VERIFICATION.md) and the source tree.

**Document:** 09
**Module:** Identity & Access Management
**Status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
**Authors:** Backend/PostgreSQL Design Agent
**Last Updated:** 2026-11-18

---

## Section 1: Existing Code Audit

### 1.1 Summary

The opening gap inventory describes the pre-implementation baseline. The current module has EF configurations/migrations, credential and session entities, cookie authentication, permission policy enforcement, bootstrap, user/role/audit services and controllers, and a React administration module. The implementation remains bounded by the legacy mapping and security decisions in this document.

### 1.2 Gap Table

| Entity / Component | Status | Gap |
|---|---|---|
| `UserAccount` entity | ⚠️ **PARTIAL** | Current scaffold contains identity/display fields and an `IsActive` boolean. It does not yet contain the approved status/lockout contract, credential/session linkage, or concurrency configuration. Legacy employee traceability belongs on `Employee`, not on `UserAccount`. |
| `Permission` entity | ⚠️ **PARTIAL** | Missing: `NameAr` (Arabic name), `Module` (grouping column), `Sensitivity` (LOW/MEDIUM/HIGH/CRITICAL). `Name` should become `NameEn`. `UpdatedAtUtc` exists but no corresponding behaviour guard. |
| `Role` entity | ⚠️ **PARTIAL** | Missing: `NameAr` (Arabic name). `Name` should become `NameEn`. |
| `RolePermission` join | ⚠️ **PARTIAL** | Missing: `GrantedByUserId` (audit FK to `UserAccount`). Column `AssignedAtUtc` should be renamed `GrantedAtUtc` for semantic consistency. |
| `UserRole` join | ⚠️ **PARTIAL** | Missing: `AssignedByUserId` (audit FK to `UserAccount`). |
| `UserCredential` entity | ❌ **MISSING** | No entity exists for password-hash storage. Critical security gap — no authentication is possible without it. |
| `UserSession` entity | ❌ **MISSING** | No session-tracking entity. Required for cookie-based authentication strategy. |
| `UserPermissionOverride` entity | ❌ **MISSING** | No per-user explicit grant/deny entity. |
| `SecurityAuditLog` entity | ❌ **MISSING** | No audit trail entity for login events, role changes, account lifecycle. |
| `LegacyIdentityStaging` entity | ❌ **MISSING** | No staging entity for migration reconciliation evidence. |
| EF Core configurations | ❌ **MISSING** | No `IEntityTypeConfiguration<T>` files under `Infrastructure/Database/Configurations/Identity/`. |
| EF Core migrations | ❌ **MISSING** | No Identity-specific migrations exist. The existing migrations cover Platform, SystemSettings, Employees, and the base user/role scaffold only. |
| `DependencyInjection.cs` | ❌ **STUB** | Method body is empty. No services, middleware, or options are registered. |
| `IAuthService` / `AuthService` | ❌ **MISSING** | No authentication service. |
| `IUserManagementService` / `UserManagementService` | ❌ **MISSING** | No user management service. |
| `IPermissionService` / `PermissionService` | ❌ **MISSING** | No permission resolution service. |
| `ICurrentUserContext` interface | ❌ **MISSING** | The cross-module identity contract does not exist. All business modules that need the current user have no way to access it. |
| `SessionAuthenticationMiddleware` | ❌ **MISSING** | No middleware for cookie-based session authentication. |
| `AuthController` | ❌ **MISSING** | No login/logout/me endpoints. |
| `UsersController` | ❌ **MISSING** | No user CRUD endpoints. |
| `RolesController` | ❌ **MISSING** | No role management endpoints. |
| DTOs | ❌ **MISSING** | No request/response DTOs exist for any Identity operation. |
| `IdentityErrors.cs` | ❌ **MISSING** | No module-specific error codes. |
| `JwtOptions.cs` | ⚠️ **ORPHAN** | Exists with `SigningKey`, `Issuer`, `Audience`. Not registered, not bound, not used. Authentication strategy is cookie-based (Phase 1). See Section 6. |
| `AuthPolicies.cs` | ⚠️ **ORPHAN** | Defines `ProtectedApi` constant. No policy is registered in DI. The constant is unused. |
| `Program.cs` auth wiring | ❌ **BROKEN** | `UseAuthentication()` and `UseAuthorization()` are called but no scheme, handler, or policy is registered. At runtime these are no-ops. |

### 1.3 Key Observations

1. **UserAccount is not usable for authentication** — it has no credential association (no `UserCredential` FK or shadow property) and no lockout fields.
2. **RolePermission.AssignedAtUtc** should be `GrantedAtUtc` to match the domain language in `UserRole.AssignedAtUtc` for role assignment vs permission grant distinction.
3. **Employee.UserAccountId** FK exists on the Employee side (optional UUID). This is correct — it means the application can operate without a user account for every employee, and the relationship is `Employee → UserAccount` (employee optionally linked to an account). The reverse navigation is NOT on `UserAccount`, which is correct per the dependency direction rule.
4. **No navigation properties** exist on any Identity entity. This is intentional for now but EF configurations must express them explicitly.
5. **NormalizedUsername** column exists on `UserAccount` but no normalization logic exists — no service computes it.

---

## Section 2: PostgreSQL Schema Proposal

All tables use: `snake_case` names, `uuid` PKs (application-generated), `timestamptz` for UTC instants, `NOT NULL` defaults where the domain requires presence. `xmin` is the system concurrency token (Npgsql).

### 2.1 `user_accounts` (modify existing)

```sql
-- ALTER TABLE user_accounts ADD COLUMN ... (migration adds the missing columns)
id                        uuid          NOT NULL DEFAULT gen_random_uuid() PRIMARY KEY,
username                  varchar(100)  NOT NULL,
normalized_username        varchar(100)  NOT NULL,
display_name              varchar(200)  NOT NULL,
failed_login_count        integer       NOT NULL DEFAULT 0,             -- NEW: lockout tracking
locked_until_utc          timestamptz            DEFAULT NULL,          -- NEW: account lockout expiry
status                    varchar(20)   NOT NULL,                       -- Active | Suspended | Deactivated
created_at_utc            timestamptz   NOT NULL,
updated_at_utc            timestamptz   NOT NULL,
last_authenticated_at_utc timestamptz            DEFAULT NULL,
-- xmin: Npgsql system concurrency token (no migration required, it is a system column)

CONSTRAINT uq_user_accounts_username            UNIQUE (username),
CONSTRAINT uq_user_accounts_normalized_username UNIQUE (normalized_username),

-- INDEXES
-- idx_user_accounts_normalized_username: covered by UNIQUE constraint
-- idx_user_accounts_status: CREATE INDEX IF NOT EXISTS ON user_accounts (status) WHERE status = 'Active'
```

**Gap fields added in a future approved migration:** `failed_login_count`, `locked_until_utc`, and the canonical `status` (plus any explicitly approved system-account marker).

**Lifecycle correction:** the existing foundation had `is_active` only, while the target design requires one canonical account `status` (`Active`, `Suspended`, `Deactivated`) plus separate authentication-lockout fields. Migration `20261118190418_IdentitySecureAccessAudit` backfills `Active`/`Suspended` from the prior boolean, then drops the competing column. This is a forward conversion; legacy ambiguity must still be rejected during a future source-data import rather than defaulted silently.

### 2.2 `user_credentials` (new table)

```sql
CREATE TABLE user_credentials (
    id                       uuid          NOT NULL DEFAULT gen_random_uuid() PRIMARY KEY,
    user_account_id          uuid          NOT NULL REFERENCES user_accounts (id) ON DELETE RESTRICT,
    password_hash            varchar(500)  NOT NULL,
    algorithm                varchar(50)   NOT NULL DEFAULT 'aspnet_password_hasher_identity_v3',
    created_at_utc           timestamptz   NOT NULL,
    last_changed_at_utc      timestamptz   NOT NULL,
    must_change_on_next_login boolean       NOT NULL DEFAULT false,

    CONSTRAINT uq_user_credentials_user_account_id UNIQUE (user_account_id)
    -- One active credential set per user account.
    -- Credential rotation updates this single row within a transaction; prior hashes are not retained.
);

-- INDEX: user_account_id covered by UNIQUE constraint
```

> [!CAUTION]
> `password_hash` stores only the output of the pinned official ASP.NET Core `PasswordHasher<TUser>` format. Plaintext passwords, legacy `Employee.pass`, MD5, SHA-1, and raw SHA-256 hashes MUST NEVER be stored here. The `algorithm` column documents the framework format used for controlled rehashing.

### 2.3 `user_sessions` (new table)

```sql
CREATE TABLE user_sessions (
    id                   uuid          NOT NULL DEFAULT gen_random_uuid() PRIMARY KEY,
    user_account_id      uuid          NOT NULL REFERENCES user_accounts (id) ON DELETE RESTRICT,
    session_token_hash   varchar(500)  NOT NULL,     -- SHA-256 of the opaque cookie value; never store raw token
    workstation_name     varchar(100)              DEFAULT NULL,
    ip_address           varchar(50)               DEFAULT NULL,
    created_at_utc       timestamptz   NOT NULL,
    expires_at_utc       timestamptz   NOT NULL,
    last_seen_at_utc     timestamptz   NOT NULL,
    revoked_at_utc       timestamptz               DEFAULT NULL,
    revocation_reason    varchar(200)              DEFAULT NULL,

    CONSTRAINT uq_user_sessions_token UNIQUE (session_token_hash)
);

CREATE INDEX idx_user_sessions_user_account_id ON user_sessions (user_account_id);
CREATE INDEX idx_user_sessions_expires_at_utc  ON user_sessions (expires_at_utc);  -- for cleanup jobs
-- session_token_hash lookup covered by UNIQUE constraint (fast path per request)
```

> [!IMPORTANT]
> The cookie sent to the browser is a cryptographically random opaque token. `session_token_hash` stores `SHA-256(token)` only. If the sessions table is ever exposed, raw tokens remain unknown to an attacker.

### 2.4 `roles` (modify existing — add `name_ar`)

```sql
-- ALTER TABLE roles ADD COLUMN name_ar varchar(200) NOT NULL DEFAULT ''
id              uuid          NOT NULL PRIMARY KEY,
code            varchar(50)   NOT NULL,
name            varchar(200)  NOT NULL,     -- English name (NameEn)
name_ar         varchar(200)  NOT NULL,     -- NEW: Arabic name (required for Arabic-first UI)
description     varchar(500)              DEFAULT NULL,
is_system_role  boolean       NOT NULL DEFAULT false,
is_active       boolean       NOT NULL DEFAULT true,
created_at_utc  timestamptz   NOT NULL,
updated_at_utc  timestamptz   NOT NULL,

CONSTRAINT uq_roles_code UNIQUE (code)
```

### 2.5 `permissions` (modify existing — add `name_ar`, `module`, `sensitivity`)

```sql
-- ALTER TABLE permissions:
--   RENAME COLUMN name TO name_en
--   ADD COLUMN name_ar     varchar(200) NOT NULL DEFAULT ''
--   ADD COLUMN module      varchar(50)  NOT NULL DEFAULT 'platform'
--   ADD COLUMN sensitivity varchar(20)  NOT NULL DEFAULT 'MEDIUM'
id            uuid          NOT NULL PRIMARY KEY,
code          varchar(100)  NOT NULL,     -- canonical format: module.resource.action or reviewed module.action
name_en       varchar(200)  NOT NULL,
name_ar       varchar(200)  NOT NULL,
description   varchar(500)              DEFAULT NULL,
module        varchar(50)   NOT NULL,    -- grouping: platform, sales, inventory, purchases, reports
sensitivity   varchar(20)   NOT NULL,    -- LOW | MEDIUM | HIGH | CRITICAL
is_active     boolean       NOT NULL DEFAULT true,
created_at_utc timestamptz  NOT NULL,
-- NOTE: updated_at_utc removed by design — permissions are code-managed, not user-editable

CONSTRAINT uq_permissions_code UNIQUE (code),
CONSTRAINT chk_permissions_sensitivity CHECK (sensitivity IN ('LOW', 'MEDIUM', 'HIGH', 'CRITICAL'))
```

> [!NOTE]
> `permissions.code` follows the pattern `<module>.<resource>.<action>` (e.g. `sales.pos.access`, `products.edit`, `reports.operational.view`). This format enables exact capability checks in the authorization service.

### 2.6 `role_permissions` (modify existing — add audit columns)

```sql
-- ALTER TABLE role_permissions ADD COLUMN granted_at_utc, granted_by_user_id
-- RENAME COLUMN assigned_at_utc → granted_at_utc (semantic alignment)
role_id             uuid          NOT NULL REFERENCES roles (id) ON DELETE RESTRICT,
permission_id       uuid          NOT NULL REFERENCES permissions (id) ON DELETE RESTRICT,
granted_at_utc      timestamptz   NOT NULL,
granted_by_user_id  uuid                    DEFAULT NULL REFERENCES user_accounts (id) ON DELETE SET NULL,

PRIMARY KEY (role_id, permission_id)
```

### 2.7 `user_roles` (modify existing — add audit column)

```sql
-- ALTER TABLE user_roles ADD COLUMN assigned_by_user_id
user_account_id       uuid          NOT NULL REFERENCES user_accounts (id) ON DELETE RESTRICT,
role_id               uuid          NOT NULL REFERENCES roles (id) ON DELETE RESTRICT,
assigned_at_utc       timestamptz   NOT NULL,
assigned_by_user_id   uuid                    DEFAULT NULL REFERENCES user_accounts (id) ON DELETE SET NULL,

PRIMARY KEY (user_account_id, role_id)
```

> [!NOTE]
> `ON DELETE RESTRICT` on security joins prevents accidental security-history loss through cascade deletes. Account lifecycle uses the canonical status; hard delete is not an operational recovery mechanism.

### 2.8 `user_permission_overrides` (new table)

```sql
CREATE TABLE user_permission_overrides (
    id                   uuid          NOT NULL DEFAULT gen_random_uuid() PRIMARY KEY,
    user_account_id      uuid          NOT NULL REFERENCES user_accounts (id) ON DELETE RESTRICT,
    permission_id        uuid          NOT NULL REFERENCES permissions (id) ON DELETE RESTRICT,
    is_granted           boolean       NOT NULL,     -- true = explicit grant, false = explicit deny
    reason               varchar(500)              DEFAULT NULL,
    granted_at_utc       timestamptz   NOT NULL,
    granted_by_user_id   uuid          NOT NULL REFERENCES user_accounts (id) ON DELETE RESTRICT,

    CONSTRAINT uq_user_permission_overrides_user_perm UNIQUE (user_account_id, permission_id)
);
```

> [!WARNING]
> Explicit deny (`is_granted = false`) overrides ALL role-based grants for the same permission code. A direct grant never overrides a direct deny. Role permissions are grants only; role-level deny is not a second authorization mechanism.

### 2.9 `security_audit_log` (new table)

```sql
CREATE TABLE security_audit_log (
    id               uuid          NOT NULL DEFAULT gen_random_uuid() PRIMARY KEY,
    event_type       varchar(50)   NOT NULL,
    actor_user_id    uuid                    DEFAULT NULL REFERENCES user_accounts (id) ON DELETE SET NULL,
    target_user_id   uuid                    DEFAULT NULL REFERENCES user_accounts (id) ON DELETE SET NULL,
    workstation_name varchar(100)            DEFAULT NULL,
    ip_address       varchar(50)             DEFAULT NULL,
    occurred_at_utc  timestamptz   NOT NULL,
    details          jsonb                   DEFAULT NULL,   -- non-sensitive data only; NO passwords, NO tokens

    CONSTRAINT chk_audit_event_type CHECK (event_type IN (
        'LOGIN_SUCCESS', 'LOGIN_FAILED', 'LOGOUT', 'SESSION_REVOKED',
        'ROLE_ASSIGNED', 'ROLE_REMOVED', 'PERMISSION_CHANGED',
        'ACCOUNT_CREATED', 'ACCOUNT_DISABLED', 'ACCOUNT_ENABLED',
        'PASSWORD_CHANGED', 'BOOTSTRAP', 'LOCKOUT_APPLIED', 'LOCKOUT_CLEARED'
    ))
);

CREATE INDEX idx_security_audit_occurred_at ON security_audit_log (occurred_at_utc DESC);
CREATE INDEX idx_security_audit_actor       ON security_audit_log (actor_user_id) WHERE actor_user_id IS NOT NULL;
CREATE INDEX idx_security_audit_event_type  ON security_audit_log (event_type);
```

> [!CAUTION]
> The PostgreSQL application role executing normal API operations must have `INSERT` privilege on `security_audit_log` only. `UPDATE` and `DELETE` must be granted only to a dedicated maintenance role, not the API service user. This makes the audit log append-only from the application's perspective.

### 2.10 `legacy_identity_staging` (new table — migration evidence, not operational)

```sql
CREATE TABLE legacy_identity_staging (
    legacy_employee_id       bigint         NOT NULL PRIMARY KEY,  -- source: Employee.emp_id
    legacy_username_present  boolean        NOT NULL DEFAULT false,  -- was Employee.username populated?
    legacy_flags             jsonb          NOT NULL DEFAULT '{}',   -- 196 non-key EMP_CONTROL fields as key-value pairs
    session_count            bigint         NOT NULL DEFAULT 0,      -- COUNT(*) from user_login WHERE u_id = emp_id
    first_session_at         timestamptz              DEFAULT NULL,  -- MIN(start_time) from user_login
    last_session_at          timestamptz              DEFAULT NULL,  -- MAX(start_time) from user_login
    target_employee_id       uuid                     DEFAULT NULL REFERENCES employees (id) ON DELETE RESTRICT,
    migration_status         varchar(20)    NOT NULL DEFAULT 'PENDING',
    migration_notes          text                     DEFAULT NULL,

    CONSTRAINT chk_legacy_staging_status CHECK (migration_status IN ('PENDING', 'MAPPED', 'REJECTED', 'DEFERRED'))
);
```

> [!NOTE]
> This table is owned by the `LegacyImport` module for data loading, but referenced by the Identity module for account provisioning linkage. It is NOT exposed via any API endpoint. Access is administrative only.

### 2.11 EF Core Table Summary

| # | Table | Type | Action |
|---|---|---|---|
| 1 | `user_accounts` | Operational | Modify — add 4 columns |
| 2 | `user_credentials` | Operational | **New** |
| 3 | `user_sessions` | Operational | **New** |
| 4 | `roles` | Operational | Modify — add `name_ar` |
| 5 | `permissions` | Operational | Modify — rename `name` → `name_en`, add 3 columns |
| 6 | `role_permissions` | Operational | Modify — rename `assigned_at_utc` → `granted_at_utc`, add `granted_by_user_id` |
| 7 | `user_roles` | Operational | Modify — add `assigned_by_user_id` |
| 8 | `user_permission_overrides` | Operational | **New** |
| 9 | `security_audit_log` | Audit | **New** |
| 10 | `legacy_identity_staging` | Migration Evidence | **New** |

**New tables: 5. Modified tables: 5. Total affected: 10.**

---

## Section 3: Module Structure Gaps

The following must be CREATED. Nothing in this list exists today.

```
backend/src/PharmaCore.Api/Modules/Identity/
├── Controllers/
│   ├── AuthController.cs               -- POST /api/auth/login, POST /api/auth/logout, GET /api/auth/me
│   ├── UsersController.cs              -- GET/POST/PUT/DELETE /api/users
│   └── RolesController.cs              -- GET/POST/PUT/DELETE /api/roles + permission assignments
│
├── Services/
│   ├── AuthService.cs                  -- Login, logout, session creation/revocation, lockout
│   ├── UserManagementService.cs        -- CRUD users, password reset, role assignment
│   └── PermissionService.cs            -- Resolve effective permissions for a user (overrides > roles)
│
├── Interfaces/
│   ├── IAuthService.cs
│   ├── IUserManagementService.cs
│   └── ICurrentUserContext.cs          -- PUBLIC CROSS-MODULE CONTRACT (see Section 4)
│
├── Middleware/
│   └── SessionAuthenticationMiddleware.cs   -- Cookie → session lookup → ClaimsPrincipal
│
├── DTOs/
│   ├── LoginRequest.cs                 -- { Username, Password }
│   ├── LoginResponse.cs                -- { DisplayName, Permissions[] }
│   ├── MeResponse.cs                   -- { UserId, Username, DisplayName, Status, Permissions[] }
│   ├── CreateUserRequest.cs
│   ├── UpdateUserRequest.cs
│   ├── QueryUsersRequest.cs            -- Paging + filter by active/role
│   ├── UserResponse.cs
│   ├── AssignRoleRequest.cs
│   ├── RevokeRoleRequest.cs
│   ├── CreateRoleRequest.cs
│   ├── UpdateRoleRequest.cs
│   ├── RoleResponse.cs
│   └── PermissionResponse.cs
│
├── Errors/
│   └── IdentityErrors.cs               -- InvalidCredentials, AccountLocked, AccountInactive,
│                                       --   SessionExpired, SessionRevoked, UserNotFound,
│                                       --   RoleNotFound, PermissionDenied, UsernameAlreadyTaken
│
└── DependencyInjection.cs              -- AddIdentityModule(): registers all services, middleware,
                                        --   options, ICurrentUserContext scoped implementation
```

```
backend/src/PharmaCore.Api/Infrastructure/Database/Configurations/Identity/
├── UserAccountConfiguration.cs
├── UserCredentialConfiguration.cs
├── UserSessionConfiguration.cs
├── RoleConfiguration.cs
├── PermissionConfiguration.cs
├── RolePermissionConfiguration.cs
├── UserRoleConfiguration.cs
├── UserPermissionOverrideConfiguration.cs
├── SecurityAuditLogConfiguration.cs
└── LegacyIdentityStagingConfiguration.cs
```

---

## Section 4: Public Contracts (Cross-Module)

### 4.1 `ICurrentUserContext`

This interface lives in `Modules/Identity/Interfaces/` and is registered in DI as `Scoped`. Every business module that needs the authenticated caller MUST inject this interface. Business modules **must not** import Identity entities, tables, or services directly.

```csharp
namespace PharmaCore.Api.Modules.Identity.Interfaces;

/// <summary>
/// Provides access to the currently authenticated user's identity and permissions
/// for the duration of a single HTTP request. Registered as Scoped.
/// Business modules inject this interface; they do not access Identity tables directly.
/// </summary>
public interface ICurrentUserContext
{
    /// <summary>Null when the request is unauthenticated.</summary>
    Guid? UserId { get; }

    string? Username { get; }

    string? DisplayName { get; }

    bool IsAuthenticated { get; }

    /// <summary>
    /// Checks whether the user holds the given permission code,
    /// considering role-based grants and per-user overrides (denies take precedence).
    /// Permission codes follow the reviewed module.resource.action or module.action format.
    /// Example: "sales.pos.access", "products.edit"
    /// </summary>
    bool HasPermission(string permissionCode);

    bool HasAnyPermission(params string[] permissionCodes);

    /// <summary>
    /// Legacy Employee ID for historical attribution (insert_uid / update_uid mapping).
    /// Null for accounts created without a legacy link.
    /// </summary>
}
```

### 4.2 Usage Pattern in Business Modules

```csharp
// In a sales service constructor:
public PosService(ICurrentUserContext currentUser, PharmaCoreDbContext db) { ... }

// In a sales operation:
if (!_currentUser.HasPermission("sales.pos.access"))
    return Result.Failure(SalesErrors.PosAccessDenied);
```

### 4.3 `AuthPolicies.cs` (extend existing)

```csharp
// Extend the existing AuthPolicies.cs:
public static class AuthPolicies
{
    public const string ProtectedApi = "ProtectedApi";   // existing — any authenticated session
    public const string SystemAdminOnly = "SystemAdminOnly";   // new — is_system_account = true
}
```

---

## Section 5: Authentication Middleware Design

### 5.1 Strategy

Authentication is **cookie-based session authentication** (not JWT). The decision is documented in `02_AUTHENTICATION_STRATEGY.md`. The existing `JwtOptions.cs` is preserved but unused in Phase 1 (see Section 6).

### 5.2 `SessionAuthenticationMiddleware` Pipeline

```
Incoming Request
       │
       ▼
┌─────────────────────────────────────────────────────────────────┐
│  SessionAuthenticationMiddleware                                │
│                                                                 │
│  1. Read HttpOnly session cookie ("pharmacore_session")         │
│  2. Compute SHA-256(cookie_value) → session_token_hash          │
│  3. Query user_sessions WHERE                                   │
│       session_token_hash = ? AND                                │
│       revoked_at_utc IS NULL AND                                │
│       expires_at_utc > NOW()                                    │
│  4. If session found:                                           │
│       a. Load UserAccount (status = Active)                     │
│       b. Resolve effective permissions via PermissionService    │
│       c. Build ClaimsPrincipal with claims:                     │
│            sub=user_id, name=username, display_name,            │
│            legacy_emp_id, permission codes as role claims       │
│       d. Set HttpContext.User                                   │
│       e. UPDATE user_sessions SET last_seen_at_utc = NOW()     │
│          (fire-and-forget, non-blocking)                        │
│  5. If session not found / expired:                             │
│       a. Continue pipeline WITHOUT setting HttpContext.User     │
│       b. [Authorize] endpoints will return 401 automatically   │
└─────────────────────────────────────────────────────────────────┘
       │
       ▼
  UseAuthorization() — evaluates [Authorize] / [AllowAnonymous]
       │
       ▼
  Controller / Endpoint
```

### 5.3 Registration in `Program.cs`

```csharp
// In Program.cs, the existing UseAuthentication / UseAuthorization are retained.
// AddIdentityModule() must register:
//   - The "PharmaCore.Session" authentication scheme (custom handler OR
//     a Cookie scheme wired to SessionAuthenticationMiddleware)
//   - The "ProtectedApi" authorization policy
//   - Scoped ICurrentUserContext implementation

// Middleware order (must be preserved):
app.UseRouting();
app.UseCors("Frontend");
app.UseAuthentication();   // <-- SessionAuthenticationMiddleware fires here
app.UseAuthorization();
app.MapControllers();
```

### 5.4 Cookie Configuration

| Setting | Value | Rationale |
|---|---|---|
| `HttpOnly` | `true` | Prevents JavaScript access to the token |
| `Secure` | `true` in production | HTTPS only |
| `SameSite` | `Strict` | CSRF mitigation |
| Cookie name | `pharmacore_session` | Application-specific, non-generic name |
| Token length | 64 bytes (512-bit), random | Generated via `RandomNumberGenerator` |
| Lifetime | Configurable (default 8h) | Matches a pharmacy shift |
| `Path` | `/api` | Scoped to API endpoints only |

---

## Section 6: JwtOptions vs Cookie Decision

### 6.1 Current State

`JwtOptions.cs` exists at `Common/Authentication/JwtOptions.cs` with three properties: `SigningKey`, `Issuer`, `Audience`. It is:
- **Not** registered in DI.
- **Not** bound from configuration.
- **Not** referenced by any service or middleware.

### 6.2 Design Decision

The authentication strategy for **Phase 1** is **cookie-based server-side sessions** (not JWT). This decision is driven by:

1. **Pharmacy workstation context** — The client is a React SPA served from the same origin in a closed pharmacy network. Cookies with `SameSite=Strict` provide CSRF protection without token management complexity.
2. **Server-side revocation** — `user_sessions` allows instant revocation (logout, lockout, shift end) without waiting for token expiry.
3. **Audit trail** — `last_seen_at_utc` provides a cheap session activity log without decoding tokens.
4. **Simplicity** — No JWT library signing/validation stack required in Phase 1.

### 6.3 Disposition of `JwtOptions.cs`

```csharp
// Add this comment to JwtOptions.cs:
// RESERVED — Not used in Phase 1 (cookie-based session authentication).
// Retained for potential Phase 2 use: machine-to-machine API tokens,
// mobile client authentication, or external integration.
// Do not register or bind this class until an approved Phase 2 requirement exists.
```

**Action:** Add the RESERVED comment. Do **not** delete the file. Do **not** register it in `AddIdentityModule()`.

---

## Appendix A: Permission Code Convention

```
<module>.<resource>.<action>

Modules:    platform | identity | employees | inventory | sales | purchases | reports
Resources:  contextual per module (pos, products, customers, invoices, ...)
Actions:    view | create | edit | delete | access | approve | export | manage
```

**Examples:**
| Code | Description |
|---|---|
| `identity.users.create` / `identity.users.disable` / `identity.passwords.reset` | Create, disable, and reset user accounts |
| `identity.roles.view` / `identity.roles.assign` | View roles and assign/remove roles |
| `employees.list.view` / `employees.detail.view` | View employee list and profiles |
| `sales.pos.access` | Access point-of-sale terminal |
| `sales.create` / `sales.confirm` | Create and confirm sale documents |
| `products.edit` | Edit product records |
| `reports.operational.view` | View operational reports |
| `reports.export.sensitive` | Export financial or other sensitive report data |

---

## Appendix B: Concurrency Strategy

- `user_accounts`, `roles`, `permissions`: configure an EF shadow `uint` property as generated-on-add/update and a concurrency token. Npgsql 10.0.2 maps this supported shape to PostgreSQL's internal `xmin`; no physical `xmin` property or migration column is created. Do not call the unavailable `UseXminAsConcurrencyToken()` API.
- `user_sessions`: no concurrency token needed — `last_seen_at_utc` updates are fire-and-forget (last writer wins is acceptable for activity timestamp).
- `security_audit_log`: append-only — no updates, no concurrency token.
- `user_credentials`: single row per user protected by a unique constraint. Credential rotation updates that row in a transaction; previous hashes are not retained.
