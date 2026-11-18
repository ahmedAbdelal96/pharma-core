# Account, Credential & Session Design — PharmaCore Identity Module

**Status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
**Date:** 2026-11-18
**Author:** legacy-analyst (swarm)
**Depends on:** `01_LEGACY_IDENTITY_EVIDENCE.md`

> [!IMPORTANT]
> Nothing in this document may be implemented until the open decisions in `01_LEGACY_IDENTITY_EVIDENCE.md` (EMP_CONTROL flag mapping, aggregate queries) are resolved and this design is explicitly approved.

**Reconciliation note — 2026-11-18:** Aggregate evidence is now verified through the ADO.NET profiler. The corrections in [05_BOOTSTRAP_RECOVERY_AND_LIFECYCLE.md](05_BOOTSTRAP_RECOVERY_AND_LIFECYCLE.md), [09_BACKEND_POSTGRESQL_AND_CONTRACTS.md](09_BACKEND_POSTGRESQL_AND_CONTRACTS.md), and [12_PERMISSION_REFERENCE_RECONCILIATION.md](12_PERMISSION_REFERENCE_RECONCILIATION.md) are mandatory; older snippets below are not implementation authority until aligned with those corrections.

---

## 1. Domain Concept Separation — Five Distinct Entities

The PharmaCore Identity domain defines exactly five concepts. They must remain separate in schema, code, and naming:

```mermaid
graph TD
    UA["UserAccount\n(Identity module)"]
    UC["UserCredential\n(Identity module)"]
    US["UserSession\n(Identity module)"]
    EM["Employee\n(Employees module)"]
    LS["LegacyIdentityStaging\n(LegacyImport module)"]

    UC -->|user_account_id FK| UA
    US -->|user_account_id FK| UA
    EM -->|user_account_id FK nullable| UA
    LS -.->|legacy_employee_id mapping| EM
```

| Entity | Owns | Module | Table |
|---|---|---|---|
| **UserAccount** | Login identity, username, lifecycle status, lockout | Identity | `user_accounts` |
| **UserCredential** | Official ASP.NET Core PasswordHasher hash, format, change policy | Identity | `user_credentials` |
| **UserSession** | Active session token (hashed), workstation, expiry | Identity | `user_sessions` |
| **Employee** | Employment identity — name, job, salary, HR data | Employees | `employees` |
| **LegacyIdentityStaging** | Raw legacy evidence for migration reconciliation | LegacyImport | `legacy_identity_staging`, `legacy_login_sessions` |

---

## 2. UserAccount Entity Design

```csharp
// backend/src/PharmaCore.Api/Modules/Identity/Entities/UserAccount.cs
public sealed class UserAccount
{
    public Guid Id { get; set; }

    /// <summary>Login username — stored in original case.</summary>
    public required string Username { get; set; }                     // varchar(100), UNIQUE, NOT NULL

    /// <summary>Lower-cased username for case-insensitive lookup.</summary>
    public required string NormalizedUsername { get; set; }           // varchar(100), UNIQUE, NOT NULL

    public required string DisplayName { get; set; }                  // varchar(200), NOT NULL

    public AccountStatus Status { get; set; } = AccountStatus.Active;

    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? LastAuthenticatedAtUtc { get; set; }

    public int FailedLoginCount { get; set; } = 0;
    public DateTimeOffset? LockedUntilUtc { get; set; }

    // Navigation
    public UserCredential? Credential { get; set; }
    public ICollection<UserSession> Sessions { get; set; } = [];

    // Target design uses an EF shadow uint row-version property mapped by Npgsql
    // to PostgreSQL's internal xmin. No physical xmin column is declared.
}
```

**PostgreSQL schema:**

```sql
CREATE TABLE user_accounts (
    id                          UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    username                    VARCHAR(100) NOT NULL,
    normalized_username         VARCHAR(100) NOT NULL,
    display_name                VARCHAR(200) NOT NULL,
    status                      VARCHAR(20) NOT NULL,
    created_at_utc              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    last_authenticated_at_utc   TIMESTAMPTZ,
    failed_login_count          INTEGER NOT NULL DEFAULT 0,
    locked_until_utc            TIMESTAMPTZ,
    CONSTRAINT uq_user_accounts_normalized_username UNIQUE (normalized_username),
    CONSTRAINT uq_user_accounts_username UNIQUE (username),
    CONSTRAINT chk_user_accounts_failed_login_count CHECK (failed_login_count >= 0)
);

CREATE INDEX ix_user_accounts_status ON user_accounts (status);
```

### Account lifecycle correction

The current repository scaffold contains `UserAccount.IsActive` only. That boolean is not sufficient for the documented suspend/deactivate behavior and must not coexist as a competing source of truth in the target design. The target uses one account status value (`Active`, `Suspended`, `Deactivated`) plus separate authentication-lockout and credential-policy fields described in document 05. A future forward-only migration must preserve and classify any existing rows before converting the foundation; it must not silently map ambiguous values or add a parallel boolean API.

---

## 3. UserCredential Entity Design (Separate Table)

> [!IMPORTANT]
> `UserCredential` is a **separate table** from `UserAccount`. This separation ensures that a credential breach does not simultaneously expose account metadata, and that credential rotation can be audited independently.

```csharp
// backend/src/PharmaCore.Api/Modules/Identity/Entities/UserCredential.cs
public sealed class UserCredential
{
    public Guid Id { get; set; }

    public Guid UserAccountId { get; set; }                          // FK → user_accounts, RESTRICT
    public UserAccount UserAccount { get; set; } = null!;

    /// <summary>Official ASP.NET Core PasswordHasher output. varchar(500) allows future format expansion.</summary>
    public required string PasswordHash { get; set; }                 // varchar(500), NOT NULL

    /// <summary>Hash format identifier for the pinned official ASP.NET Core PasswordHasher implementation.</summary>
    public required string Algorithm { get; set; }                    // varchar(20), NOT NULL

    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset LastChangedAtUtc { get; set; }

    /// <summary>Forces password change on next successful login (set to true for all migrated accounts).</summary>
    public bool MustChangeOnNextLogin { get; set; } = false;

}
```

**PostgreSQL schema:**

```sql
CREATE TABLE user_credentials (
    id                        UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_account_id           UUID NOT NULL REFERENCES user_accounts(id) ON DELETE RESTRICT,
    password_hash             VARCHAR(500) NOT NULL,
    algorithm                 VARCHAR(20) NOT NULL,
    created_at_utc            TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    last_changed_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    must_change_on_next_login BOOLEAN NOT NULL DEFAULT FALSE,

    CONSTRAINT uq_user_credentials_user_account UNIQUE (user_account_id)
);

CREATE INDEX ix_user_credentials_user_account_id ON user_credentials (user_account_id);
```

Credential rotation updates the one current row in a transaction and writes an audit event. Previous password hashes are not retained in the operational database; audit records contain no hash or secret. This is the minimal model until a separately approved incident-forensics retention requirement exists.

---

## 4. UserSession Entity Design

```csharp
// backend/src/PharmaCore.Api/Modules/Identity/Entities/UserSession.cs
public sealed class UserSession
{
    public Guid Id { get; set; }                                       // Session record PK

    public Guid UserAccountId { get; set; }                           // FK → user_accounts
    public UserAccount UserAccount { get; set; } = null!;

    /// <summary>SHA-256 hash of the actual session token stored in the HttpOnly cookie.
    /// The raw token is NEVER stored in the database.</summary>
    public required string SessionTokenHash { get; set; }             // varchar(500), NOT NULL

    public string? WorkstationName { get; set; }                      // varchar(100)
    public string? IpAddress { get; set; }                            // varchar(50)

    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset LastSeenAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }                     // varchar(200)

    public bool IsRevoked => RevokedAtUtc.HasValue;
    public bool IsExpired => DateTimeOffset.UtcNow > ExpiresAtUtc;
    public bool IsValid => !IsRevoked && !IsExpired;
}
```

**PostgreSQL schema:**

```sql
CREATE TABLE user_sessions (
    id                   UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_account_id      UUID NOT NULL REFERENCES user_accounts(id) ON DELETE RESTRICT,
    session_token_hash   VARCHAR(500) NOT NULL,
    workstation_name     VARCHAR(100),
    ip_address           VARCHAR(50),
    created_at_utc       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expires_at_utc       TIMESTAMPTZ NOT NULL,
    last_seen_at_utc     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    revoked_at_utc       TIMESTAMPTZ,
    revocation_reason    VARCHAR(200),

    CONSTRAINT uq_user_sessions_token_hash UNIQUE (session_token_hash)
);

CREATE INDEX ix_user_sessions_user_account_id ON user_sessions (user_account_id);
CREATE INDEX ix_user_sessions_expires_at_utc ON user_sessions (expires_at_utc)
    WHERE revoked_at_utc IS NULL;
CREATE INDEX ix_user_sessions_token_hash ON user_sessions (session_token_hash)
    WHERE revoked_at_utc IS NULL;
```

---

## 5. Authentication Approach — HttpOnly Cookie + Server-Side Session

### Recommendation: HttpOnly Cookie with server-side session validation

**Selected approach:** HttpOnly Cookie backed by `user_sessions` table lookup on every request.

**Rationale for PharmaCore's context:**

| Criterion | HttpOnly Cookie + DB Session | JWT (Bearer token) |
|---|---|---|
| Direct token reads by ordinary JavaScript | ✅ Reduced (HttpOnly blocks script reads) | ❌ browser storage/memory exposure is broader |
| Instant revocation | ✅ Delete/mark row — immediate effect | ❌ Token valid until expiry |
| CSRF | ✅ Mitigated via ASP.NET Core antiforgery | ✅ Not applicable to Authorization header |
| Deployment complexity | ✅ Simple — same-origin, single server | ❌ Refresh token + rotation complexity |
| Pharmacy context fit | ✅ Local Windows deployment, single origin | ❌ Overkill for local pharmacy app |
| Multi-workstation | ✅ Multiple sessions per user (each workstation) | Possible but adds complexity |

**JWT is explicitly NOT recommended** as the primary auth mechanism for PharmaCore. Reasons:
1. Tokens cannot be instantly revoked without a denylist (which reintroduces server state anyway)
2. `localStorage` is XSS-vulnerable; `sessionStorage` is lost on tab close
3. Refresh token rotation adds meaningful implementation complexity for no measurable benefit in a local pharmacy setting
4. This is a single-deployment Windows app — no CDN edge, no microservices, no mobile client

**Session configuration:**

| Parameter | Value | Notes |
|---|---|---|
| Lifetime | 8 hours | Default pharmacy shift |
| Idle timeout | 2 hours | Configurable |
| Multiple sessions | Allowed | Same user, different workstations |
| Cookie flags | HttpOnly, Secure always, SameSite=Strict | Authenticated deployment requires HTTPS, including pharmacy LAN use |
| Clock | All UTC in DB | Display in local pharmacy timezone |

**React SPA integration:**
```js
// All fetch calls must include credentials
fetch('/api/...', {
  credentials: 'include',  // sends HttpOnly cookie
  headers: { 'X-XSRF-TOKEN': xsrfToken }  // antiforgery
})
```

---

## 6. Password Security Design

### Official ASP.NET Core password hashing

Use the official ASP.NET Core `Microsoft.AspNetCore.Identity.PasswordHasher<TUser>` implementation (`PasswordHasherCompatibilityMode.IdentityV3`) rather than BCrypt.Net-Next or a custom KDF. The implementation package/version and iteration configuration must be pinned and covered by verification at implementation time. `PasswordHasher` supports format-aware verification and rehash-on-success without importing a legacy hash. The credential row stores the resulting framework hash and a non-secret format identifier; no raw password or legacy `Employee.pass` value is accepted.

Credential rotation updates the single row in a transaction, sets `must_change_on_next_login` when required, revokes sessions when policy requires it, and audits the operation. No previous credential hash is retained.

### Legacy password policy

> [!CAUTION]
> **NEVER** import `Employee.pass` values into `user_credentials`. Not even if the encoding is identified.
>
> Even MD5 hashes can be cracked trivially. The only safe migration path is forcing a full password reset for every migrated account.

**Migration process for existing employees:**
1. Create the reviewed `Employee` row with preserved `legacy_employee_id`, then create a `UserAccount` and set `employees.user_account_id`
2. Create the single `UserCredential` row with a **generated temporary password** using the official ASP.NET Core `PasswordHasher`
3. Set `must_change_on_next_login = true`
4. Admin distributes temporary password in person or via secure channel
5. Employee logs in, is immediately prompted to set a new password
6. The current credential row is updated on rotation; no old hash is retained

**Complexity requirements:**
- Minimum 8 characters
- Mixed case recommended (not enforced — owner decision for small pharmacy)
- No username in password

**Failed login throttling:**

| Threshold | Action |
|---|---|
| 5 consecutive failures | Lock account for 15 minutes (`locked_until_utc = NOW() + 15min`) |
| Successful login | Reset `failed_login_count = 0`, clear `locked_until_utc` |

Both thresholds are configurable via `appsettings.json`.

---

## 7. Session Management Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Unauthenticated
    Unauthenticated --> Active : POST /api/auth/login\n(valid credentials, account not locked)
    Active --> Active : Any authenticated request\n(last_seen_at updated)
    Active --> Revoked : POST /api/auth/logout\n(or password change\nor account disabled)
    Active --> Expired : expires_at_utc < NOW()
    Revoked --> [*]
    Expired --> [*]
```

**On login:**
1. Validate `username` → find `UserAccount` by `normalized_username`
2. Check canonical `status` — only `Active` may authenticate; other states return 401/lockout response
3. Check `locked_until_utc` — if future, return 429 with retry-after
4. Verify password via the official ASP.NET Core `PasswordHasher` against `UserCredential.password_hash`
5. On failure: increment `failed_login_count`; if ≥ 5, set `locked_until_utc`; return 401
6. On success: reset `failed_login_count = 0`, update `last_authenticated_at_utc`
7. Generate cryptographically random session token (32 bytes, `RandomNumberGenerator.GetBytes(32)`)
8. Store SHA-256 hash of token in `UserSession.session_token_hash`
9. Set HttpOnly cookie with the raw token
10. Return 200 with user info (no token in body)

**On each authenticated request:**
1. Read session token from HttpOnly cookie
2. Compute SHA-256 hash
3. Look up `UserSession` by hash where `revoked_at_utc IS NULL`
4. Check `expires_at_utc > NOW()` — if expired, return 401
5. Update `last_seen_at_utc = NOW()`
6. Load `UserAccount` → check canonical `status`; if not `Active`, revoke session and return 401
7. Attach user identity to `HttpContext`

**On logout:**
1. Find session by token hash
2. Set `revoked_at_utc = NOW()`, `revocation_reason = 'user_logout'`
3. Clear HttpOnly cookie

**On password change:**
1. Validate old password
2. Hash new password and update the single `UserCredential` row in a transaction; previous hashes are not retained
3. Revoke all OTHER sessions for the account (not the current one)
4. Set `revocation_reason = 'password_changed'`

**On account disable:**
1. Set the approved account lifecycle status to `Suspended` or `Deactivated`
2. Revoke ALL sessions immediately with `revocation_reason = 'account_disabled'`

---

## 8. Bootstrap and recovery boundary

First-install bootstrap is a one-time, out-of-band operation guarded by an advisory lock, serializable transaction, and an in-transaction uninitialized-installation marker. A populated database—including a restored database—fails closed. It never accepts a force flag and never deletes accounts, credentials, sessions, role assignments, or history.

Lost credentials use the non-destructive, owner-authorized recovery procedure in [05_BOOTSTRAP_RECOVERY_AND_LIFECYCLE.md](05_BOOTSTRAP_RECOVERY_AND_LIFECYCLE.md): reset only the named credential, revoke that account's sessions, set forced change, audit the operation, and disclose any temporary secret only after commit through the approved operator handoff. There is no anonymous reset endpoint or destructive recovery fallback.

---

## 9. Lifecycle and Security Invariants

These invariants must hold at all times and must be enforced at the service layer, not in controllers:

| Invariant | Enforcement |
|---|---|
| Non-active account cannot authenticate | `AuthenticationService` checks canonical `status` before credential validation |
| Disabled account has all sessions revoked immediately | `AccountService.Disable()` calls `SessionService.RevokeAll(accountId)` |
| Employee retirement does not delete `UserAccount` | Employee current-link FK is nullable with `ON DELETE SET NULL`; account and history remain retained |
| Historical transactions retain actor reference | `insert_uid` / `update_uid` in transaction tables are immutable after insert |
| Role/permission change takes effect on next request | No session cache; each request re-validates via DB lookup |
| `Username` is immutable after creation | No `UpdateUsername` method exists; audit trail depends on stable username |
| Session token is never stored in plaintext | Only SHA-256 hash is stored; raw token exists only in the HttpOnly cookie |
| Legacy `pass` is never persisted in PharmaCore | No migration script may read `Employee.pass` and write it anywhere |

---

## 10. Existing Code Gaps — Current UserAccount Entity

**Current state** of `Modules/Identity/Entities/UserAccount.cs` (20 lines, as of evidence date):

```csharp
// CURRENT (incomplete)
public sealed class UserAccount
{
    public Guid Id { get; set; }
    public required string Username { get; set; }
    public required string NormalizedUsername { get; set; }  // ✅ present
    public required string DisplayName { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? LastAuthenticatedAtUtc { get; set; }
}
```

**Gaps requiring implementation:**

| Missing field | Type | Priority | Notes |
|---|---|---|---|
| `FailedLoginCount` | `int` | High | Required for lockout |
| `LockedUntilUtc` | `DateTimeOffset?` | High | Required for lockout |
| `Status` | enum/string | Blocking | Canonical Active/Locked/Suspended/Deactivated lifecycle |
| `Version` (xmin) | `uint` | Medium | Concurrency token |

**Entities that do not yet exist:**

| Entity | File | Priority |
|---|---|---|
| `UserCredential` | `Modules/Identity/Entities/UserCredential.cs` | Blocking — cannot implement auth without it |
| `UserSession` | `Modules/Identity/Entities/UserSession.cs` | Blocking — cannot implement sessions without it |

**EF Core configurations that do not yet exist:**

| Configuration | File |
|---|---|
| `UserAccountConfiguration` | `Infrastructure/Database/Configurations/Identity/UserAccountConfiguration.cs` |
| `UserCredentialConfiguration` | `Infrastructure/Database/Configurations/Identity/UserCredentialConfiguration.cs` |
| `UserSessionConfiguration` | `Infrastructure/Database/Configurations/Identity/UserSessionConfiguration.cs` |

> [!WARNING]
> No implementation work on the Identity module may begin until this design document is reviewed and approved by the architect. The gap list above is a pre-flight checklist, not a work order.

---

## Appendix: Open Decisions Requiring Explicit Approval

| # | Decision | Options | Status |
|---|---|---|---|
| 1 | EMP_CONTROL flag mapping | Per-flag mapping doc | ❌ Not started |
| 2 | Employee inline flag mapping | Same as above | ❌ Not started |
| 3 | Password complexity enforcement | Minimum 8 chars vs. complexity rules | 🟡 Recommendation: minimum 8 — owner decides |
| 4 | Session idle timeout value | 2 hours (recommended) | 🟡 Recommendation given — owner confirms |
| 5 | Lockout threshold | 5 failures / 15 min | 🟡 Recommendation given — owner confirms |
| 6 | HTTPS enforcement | Required for Secure cookie | 🟡 Depends on deployment environment |
| 7 | Aggregate query results | Executed through safe ADO.NET profiler on the isolated read-only restore | ✅ Verified on 2026-11-18 |
