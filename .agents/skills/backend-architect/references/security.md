# PharmaCore backend security

## Authority

Backend authorization is authoritative. The frontend may hide or disable UI for presentation, but it never grants access. Every protected controller/action must declare the existing policy or an explicitly approved policy.

## Current foundation

- AuthPolicies.ProtectedApi is the shared policy.
- The technical Platform status is protected by the shared authenticated policy in every environment; `/health` remains the low-information operational endpoint.
- Identity uses a server-side opaque session cookie backed by PostgreSQL. Do not restore JWT authentication for browser sessions or add client-side token storage.
- Session renewal is activity-aware: only `X-PharmaCore-Activity: user` may renew; background reads do not extend idle lifetime. Account suspension, disable, logout, and password reset must invalidate sessions immediately.
- /health remains public and returns only operational health information.
- Swagger is enabled only in Development.
- CORS uses the configured frontend origin, not a wildcard, and credentials are enabled for the cookie contract.
- Cookie-authenticated mutation requests require a trusted configured `Origin` or same-origin `Referer`; fail closed when the request has an untrusted origin.
- Authorization is default-deny. Direct `DENY` overrides direct `GRANT` and role grants. Store-scoped authorization is explicitly `SCOPE_BLOCKED` until the approved user/store assignment model exists; no implicit all-store fallback is allowed.
- Audit evidence is allowlisted, excludes secrets and credential material, and the PostgreSQL audit table is append-only for the application role. Last-owner lifecycle changes use a database transaction and advisory lock.

Do not implement tenant isolation, RLS, or store-scoped authorization as an ordinary shortcut. Any new identity/security behavior must update the relevant real-PostgreSQL and browser regression evidence.

## Safe implementation

Validate input with DTOs and allowlists. Use parameterized EF/SQL APIs. Keep secrets in environment/secret management. Do not log credentials or sensitive pharmacy data. Use rate limits, security headers, or external identity only when an actual deployment requirement calls for them.

Security tests should include unauthorized/forbidden behavior, production configuration failures, safe error bodies, and object-level checks where the feature has ownership rules.

