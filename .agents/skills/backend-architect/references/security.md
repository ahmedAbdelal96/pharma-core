# PharmaCore backend security

## Authority

Backend authorization is authoritative. The frontend may hide or disable UI for presentation, but it never grants access. Every protected controller/action must declare the existing policy or an explicitly approved policy.

## Current foundation

- AuthPolicies.ProtectedApi is the shared policy.
- Development can expose the technical Platform status through the policy for local verification.
- Non-Development requires Authentication:Jwt:SigningKey; missing configuration fails startup.
- Protected requests outside Development require an authenticated JWT.
- /health remains public and returns only operational health information.
- Swagger is enabled only in Development.
- CORS uses the configured frontend origin, not a wildcard.

Do not implement a complete login, roles, pharmacy permissions, tenant isolation, RLS, or a user store as part of ordinary feature work unless explicitly approved.

## Safe implementation

Validate input with DTOs and allowlists. Use parameterized EF/SQL APIs. Keep secrets in environment/secret management. Do not log credentials or sensitive pharmacy data. Use rate limits, security headers, or external identity only when an actual deployment requirement calls for them.

Security tests should include unauthorized/forbidden behavior, production configuration failures, safe error bodies, and object-level checks where the feature has ownership rules.

