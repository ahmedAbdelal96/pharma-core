# Security: assume the API is attacked every day

Goal: no single mistake (a forgotten decorator, a wrong id, a leaked log line) should lead to a breach. That means defaults that deny, several independent layers, and tests that prove the walls hold.

## Contents
1. Threat model in one page (OWASP API Top 10 mapped)
2. Authentication
3. Authorization (the part most systems get wrong)
4. Input, output and injection
5. Secrets and configuration
6. Edge protection
7. Files, URLs, webhooks, third parties
8. Data protection and privacy
9. Supply chain and runtime
10. Security tests and review checklist

---

## 1. Threat model: OWASP API Security Top 10 (2023) mapped to this skill
| Risk | Our defence |
|---|---|
| API1 Broken object-level authorization (BOLA/IDOR) | every by-id query is scoped by tenant AND ownership/permission; tests with two users/tenants (section 3) |
| API2 Broken authentication | short-lived access tokens, pinned algorithm, hashed refresh tokens with rotation + reuse detection, argon2id, lockout, generic login errors |
| API3 Broken object property-level authorization | response DTOs with explicit fields; write DTOs with whitelist + `forbidNonWhitelisted`/unmapped-member rejection; field-level permissions for sensitive data |
| API4 Unrestricted resource consumption | page-size cap, body-size limit, rate limits, timeouts, bounded bulk/exports, async jobs for heavy work |
| API5 Broken function-level authorization | deny-by-default global guard; every endpoint declares its policy; permission codes per action; tests |
| API6 Unrestricted access to sensitive business flows | rate limits and anti-automation on login/reset/OTP/checkout-like flows; idempotency; business limits |
| API7 Server-side request forgery | no user-controlled URLs fetched by the server; allow-list + block private ranges when unavoidable |
| API8 Security misconfiguration | validated config at startup, secure headers, CORS allow-list, Swagger off in prod, no debug, least-privilege DB role |
| API9 Improper inventory management | one versioned API surface, OpenAPI as the inventory, remove old versions, no hidden admin routes |
| API10 Unsafe consumption of APIs | timeouts, schema validation of upstream responses, treat third-party data as untrusted input |

## 2. Authentication
- **Passwords**: hash with **argon2id** (memory 19-64 MiB, iterations >= 2, parallelism 1, per OWASP guidance; tune to ~100-300 ms) or bcrypt (cost >= 12). Never md5/sha1/plain sha256. Unique salt per password (built in). Optionally a server-side pepper in the secret store. Enforce length (>= 12) and check against breached-password lists rather than arbitrary composition rules.
- **Login**: identical response and timing for unknown user vs wrong password (verify against a dummy hash); rate limit per account and per IP; temporary lockout/backoff after repeated failures; audit failures. Offer MFA (TOTP/WebAuthn) for privileged roles.
- **Access tokens (JWT)**: short life (5-15 min), signed with a strong secret (>= 32 random bytes) or an asymmetric key; **pin the algorithm** on verify (HS256/RS256/EdDSA); validate issuer, audience, expiry; claims are minimal (`sub`, `tid`, roles/permission version); never put secrets or PII inside; `kid` + rotation procedure for keys.
- **Refresh tokens**: opaque random (>= 256 bits), stored **hashed** server-side with device/session info, **rotated on every use** with reuse detection (a reused token revokes the whole family), expire, revocable on logout/password change/role change. Browser clients: httpOnly + Secure + SameSite cookie, never localStorage.
- **Revocation**: access tokens cannot be recalled before expiry, so keep them short and re-read permissions/roles from cache by user id on each request when instant revocation matters (disabled user, removed role).
- **Cookies** (if used for auth): `HttpOnly; Secure; SameSite=Lax/Strict`; add CSRF protection (double-submit or `SameSite` + origin check) for state-changing requests.
- **Password reset / email verification / invitations**: random single-use tokens, hashed at rest, short expiry, invalidated after use, no account enumeration in responses.
- **Service-to-service**: mTLS or signed tokens with narrow scopes; no shared "admin" credentials.

## 3. Authorization
Authorization is checked at **four levels**, each independent:
1. **Authenticated by default**: global guard/fallback policy requires a valid identity unless an endpoint is explicitly public.
2. **Function level**: every endpoint declares the permission it needs (`orders:approve`). No declaration = rejected (the template's guard fails loudly in tests). Permissions are granular verbs on resources, assigned to roles; roles are data, not code.
3. **Object level (BOLA)**: permission to "read orders" is not permission to read *this* order. Every by-id access also checks tenant and ownership/scope in the **query itself** (`WHERE id=$1 AND tenant_id=$2 [AND owner_id=$3 | AND branch_id = ANY($4)]`). A miss returns 404 (or 403 when existence is not secret), never the row. Never trust a client-supplied tenant or owner id.
4. **Property level**: responses list fields explicitly (no entity spreading); sensitive fields (cost, margin, salary, national id) require an extra permission and are omitted otherwise; writes accept only whitelisted fields (no `role`, `tenantId`, `isAdmin`, `status` unless the endpoint is meant to set it).

Also:
- **Defence in depth in the database**: Row Level Security for tenant isolation, least-privilege role (database reference).
- **Separation of duties**: the creator of a document may not approve it; the approver of a payment may not create the payee. Enforce in the service with an error code.
- **Admin/impersonation** actions are audited with the real actor and the effective user.
- **Mass assignment** is blocked by configuration (global `whitelist + forbidNonWhitelisted`, `UnmappedMemberHandling.Disallow`) and by DTO design; tests assert unknown fields are rejected.
- **Enumeration**: sequential ids leak counts and invite scraping; use uuids for externally visible ids.

## 4. Input, output and injection
- **Validate every input at the edge** (DTOs): type, length, range, format, enum; reject unknown properties; cap array sizes; cap nesting; normalize (trim, Unicode NFC) before validating uniqueness.
- **SQL injection**: parameters only. Dynamic identifiers (sort column, table) come from a whitelist (`resolveSort`). Raw SQL is reviewed; `FromSqlRaw($"...")`, string-concatenated `query()`, `$queryRawUnsafe` are defects (the audit script flags them). ORMs do not protect string-built queries.
- **NoSQL/ORM operator injection**: never pass request objects straight into `where`/filters.
- **Command/path injection**: no shell with user input; resolve and check paths against a base directory; never build file names from raw input.
- **XSS/HTML**: APIs return JSON with the right content type and `X-Content-Type-Options: nosniff`; if HTML/email/PDF is generated from user text, encode/sanitize. Return `Content-Disposition` for downloads.
- **Deserialization**: only typed DTO binding; no polymorphic deserialization of untrusted type names; limit body size (1 MB default, raise per endpoint deliberately).
- **Errors/logs**: no internals in responses (errors reference); no secrets in logs; log injection prevented by structured logging (do not interpolate raw input into message strings).
- **Regex**: avoid catastrophic backtracking on user input (bounded lengths, safe patterns, timeouts).
- **Dates/numbers**: parse strictly; reject NaN/Infinity/overflow; decimals as strings.

## 5. Secrets and configuration
- **No secrets in code, git history, images, logs or client bundles.** Environment variables or a secret manager (Vault, cloud secret store, Kubernetes secrets with encryption); `.env` is git-ignored; `.env.example` has placeholders only.
- **Validate configuration at startup** and refuse to start on missing/weak secrets (the kernel does: `JWT_SECRET` >= 32 chars).
- Separate secrets per environment; rotate on schedule and on suspicion; support two valid keys during rotation.
- Least privilege everywhere: DB role (DML only), cloud IAM roles, API keys scoped.
- Production defaults: Swagger off, verbose errors off, debug off, CORS allow-list, HTTPS only (HSTS), trust-proxy configured deliberately.
- If a secret was ever committed: rotate it first, then clean history.

## 6. Edge protection
- **TLS** terminated at the proxy/load balancer; HSTS; modern ciphers; internal traffic encrypted where the network is not trusted.
- **Security headers** (Helmet / middleware): `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, restrictive `Content-Security-Policy` (an API serves no HTML: `default-src 'none'`), no `X-Powered-By`.
- **CORS**: explicit origin allow-list from config, specific methods/headers, credentials only when needed; never `*` with credentials, never reflect arbitrary origins.
- **Rate limiting** (global + stricter on sensitive routes): per IP for anonymous, per user/tenant for authenticated; login/reset/OTP much stricter; return 429 + `Retry-After`; store counters in Redis when running several instances; set trusted proxy correctly so IPs are real.
- **Resource limits**: body size, multipart limits, request/header timeouts, max page size, max bulk size, max concurrent heavy jobs per tenant, DB statement timeout.
- **WAF / DDoS** protection at the CDN/gateway for public APIs; the app is the last line, not the first.

## 7. Files, URLs, webhooks, third parties
- **Uploads**: allow-list of types validated by content (magic bytes), not just extension/`Content-Type`; size caps; random server-side names; store in object storage or outside the web root; never execute; scan for malware if users share files; serve via authorized endpoint or short-lived signed URL with `Content-Disposition: attachment` where relevant; strip image metadata when appropriate.
- **SSRF**: do not fetch user-supplied URLs. If required (webhooks, imports): allow-list hosts, resolve DNS and block private/loopback/link-local/metadata ranges (169.254.169.254), disable redirects or re-validate each hop, short timeouts, response size caps.
- **Incoming webhooks**: verify signature (HMAC) with constant-time compare and timestamp tolerance; idempotent processing; reject replays.
- **Outgoing calls**: timeouts, retries only for idempotent calls, validate and size-limit responses, do not forward user tokens to third parties.
- **Crypto**: use platform libraries; `crypto.randomBytes`/`RandomNumberGenerator` for tokens (never `Math.random`/`Random`); constant-time comparison for secrets/signatures; AES-GCM for encryption with managed keys; do not invent schemes.

## 8. Data protection and privacy
- Classify data: public / internal / confidential / regulated (national ids, health, financial, payment). Collect the minimum; keep it for the shortest time.
- **Encrypt** in transit (TLS) and at rest (disk/DB encryption); application-level encryption for the most sensitive fields (keys in a KMS, not next to the data). Never store card data: use a payment provider's tokens (PCI scope).
- **Mask** in logs, errors, exports and UI by default; reveal only with permission and audit the access.
- **Retention and deletion**: documented per data type; support erasure/anonymization where law requires, without breaking financial integrity (anonymize PII, keep the transaction).
- **Backups** are copies of the data: encrypted, access-controlled, restore-tested, retention-limited.
- Respect locality/residency requirements of the markets served.

## 9. Supply chain and runtime
- Lockfiles committed; exact versions for production dependencies (or ranges + lockfile + CI audit); `npm ci`/`dotnet restore --locked-mode` in CI.
- Audit continuously: `npm audit --omit=dev`, `dotnet list package --vulnerable --include-transitive`, Dependabot/Renovate. Review new dependencies (maintainers, downloads, install scripts); **do not adopt a release less than ~2 weeks old** unless it is a security fix; prefer the framework's built-ins to a new package.
- Pin base images by digest; minimal images (distroless/alpine); run as **non-root**, read-only filesystem where possible, no shell tools you do not need; drop capabilities.
- CI secrets are scoped and masked; protected branches; signed commits/provenance for release artifacts when the risk justifies it.
- Keep runtimes patched (Node/.NET LTS, PostgreSQL minor releases).

## 10. Security tests and review checklist
**Automated tests that must exist** (they are cheap and catch the expensive bugs):
- [ ] anonymous call to every protected route -> 401
- [ ] authenticated user without the permission -> 403 (matrix per endpoint)
- [ ] **BOLA**: user A cannot read/update/delete user B's (or tenant B's) record by id -> 404/403
- [ ] two-tenant isolation: same ids/codes in two tenants never cross; lists return only own rows
- [ ] unknown/extra properties rejected; role/tenant/status cannot be mass-assigned
- [ ] sort/filter injection attempts rejected (400)
- [ ] oversized body/page size/array rejected
- [ ] login brute force triggers throttling; reset tokens single-use
- [ ] errors never include stack traces/SQL; 500 body is generic
- [ ] Swagger UI and debug routes are off with production config

**Review checklist for every PR touching the API**
1. Does each new endpoint declare its permission and scope the query by tenant/owner?
2. Are inputs validated by DTO and unknown fields rejected? Any raw SQL?
3. Any new secret, config, dependency, outbound call or file handling? Reviewed per sections 5, 7, 9.
4. Any new log line that could contain personal data or secrets?
5. Is the change audited if it is business-significant?
6. Does `audit_backend.py` pass or are exceptions justified in code?
