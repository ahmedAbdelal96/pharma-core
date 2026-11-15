# API Contract: one shape for the whole system

The API is a product used by the frontend and other clients. A contract that is the same everywhere lets the frontend write one table component, one error handler and one pagination hook. Design it before writing code, and treat changes as breaking unless proven otherwise.

## Contents
1. URLs, verbs, status codes
2. Response envelope
3. Lists: pagination, search, sort, filter
4. Errors
5. Updates: PATCH and optimistic concurrency
6. Idempotency
7. Data formats
8. Actions, bulk, long-running work, files
9. OpenAPI as the contract
10. Frontend contract checklist
11. Versioning and deprecation

---

## 1. URLs, verbs, status codes
- Resources are plural kebab-case nouns: `/api/v1/purchase-orders/{id}`. No verbs in paths.
- Business actions that are not CRUD are sub-resources with POST: `POST /purchase-orders/{id}/approve`, `/cancel`, `/reverse`. They return the updated resource.
- Version in the path (`/api/v1`). Health endpoints (`/health/live`, `/health/ready`) stay outside the prefix and unversioned.

| Situation | Status |
|---|---|
| read ok / update ok / action ok | 200 |
| created | 201 + the new resource (and `Location`) |
| deleted / nothing to return | 204, no body |
| accepted for async processing | 202 + a status resource |
| malformed request, failed input validation, unknown fields, bad pagination params | 400 `VALIDATION_FAILED` with `errors[]` |
| missing/invalid credentials | 401 `UNAUTHENTICATED` |
| authenticated but not allowed | 403 `FORBIDDEN` |
| does not exist (or hidden from this caller) | 404 `NOT_FOUND` |
| conflicts with current state: duplicate key, stale version, wrong state | 409 (`VERSION_CONFLICT`, `<MODULE>_CODE_TAKEN`...) |
| well-formed request that a business rule forbids | 422 `BUSINESS_RULE_VIOLATION` or a module code |
| rate limited | 429 + `Retry-After` |
| unexpected failure | 500 `INTERNAL_ERROR` (generic body + traceId) |
| dependency down / timeout | 503 |

400 = "your request is not valid as written"; 422 = "valid, but the business says no"; 409 = "valid, but it collides with the current state". Use them consistently: the frontend branches on them.

## 2. Response envelope
Success bodies are always JSON objects, never bare arrays or primitives (so metadata can be added without breaking clients):
```json
{ "data": { "id": "...", "name": "..." } }
{ "data": [ ... ], "meta": { "page": 1, "pageSize": 20, "totalItems": 143, "totalPages": 8, "hasNext": true, "hasPrevious": false } }
```
Errors use RFC 9457 problem details (`application/problem+json`) with our extensions (section 4). 204 has no body. File downloads and webhooks opt out of the envelope explicitly.

## 3. Lists: pagination, search, sort, filter
One query contract for every list endpoint:

| Param | Rule |
|---|---|
| `page` | 1-based integer, default 1 |
| `pageSize` | default 20, **max 100** (reject above, do not silently clamp: the client should know) |
| `search` | free text, max 100 chars; the module defines which columns |
| `sortBy` | a public key from the module's **whitelist** (maps to a real, indexed column); unknown key = 400 |
| `sortOrder` | `asc` \| `desc` |
| filters | explicit, typed, whitelisted per module (`status`, `customerId`, `from`, `to`); never arbitrary column names |

Implementation rules: the ORDER BY always ends with a unique tie-breaker (`id`) so pages never repeat or skip rows; `totalItems` comes from a COUNT with the same WHERE; the database does the work (never load all rows then slice).

**Offset vs keyset (cursor).**
- Offset (`page`/`pageSize`) is right for admin tables and anything where users jump to page N. It slows down on deep pages of large tables (the database still walks the skipped rows) and COUNT(*) gets expensive on big tables.
- Keyset (`cursor` + `limit`) is right for feeds, "load more", exports and very large tables: constant cost per page, stable under inserts. The cursor is opaque (base64url JSON of the last sort key + id). Response meta: `{ limit, nextCursor, hasNext }` (no total).
- Rule of thumb: offset until a list can exceed ~100k rows or deep paging shows in slow-query logs; then offer cursor for that endpoint. For huge tables let clients skip the total (`includeTotal=false`) or return an approximate one.

## 4. Errors
```json
{
  "type": "about:blank",
  "title": "Conflict",
  "status": 409,
  "code": "PURCHASE_ORDER_CODE_TAKEN",
  "detail": "PurchaseOrder code 'AL-1' is already in use",
  "instance": "/api/v1/purchase-orders",
  "traceId": "3f1c...",
  "timestamp": "2026-11-14T17:20:59Z",
  "errors": [ { "field": "code", "code": "isNotEmpty", "message": "..." } ],
  "details": { "field": "code" }
}
```
- **`code` is the contract.** Stable, UPPER_SNAKE, prefixed by module (`PRODUCT_CODE_TAKEN`). The frontend translates by code; `detail` is developer-facing English. Never rename or reuse a code. Keep the catalogue in `<module>.errors` and publish it (OpenAPI description or `docs/error-codes.md`).
- `errors[]` appears for 400 validation: one entry per field with a dotted path (`items.0.qty`) and a stable per-rule `code`.
- `traceId` equals the `X-Request-Id` response header and appears in logs. 5xx bodies never include internals; the client quotes the traceId.
- `instance` is the path only (no query string: it may carry secrets).

## 5. Updates: PATCH and optimistic concurrency
- `PATCH` = partial update: omitted fields are untouched. `undefined`/absent never means "clear"; explicit `null` clears a nullable field. (Beware of DTO instances that carry own `undefined` properties: filter them before patching.)
- Every mutable resource exposes `version` (integer, incremented per update; or a row-version/ETag). Clients send it back (`version` in the body or `If-Match`). A stale version = **409 `VERSION_CONFLICT`**, never a silent overwrite (lost-update bug).
- Immutable once approved/posted: updates return 422 with the module's `..._NOT_EDITABLE` code and the response lists the correcting action (adjustment, reversal).

## 6. Idempotency
Retries happen (mobile networks, timeouts, double clicks). For non-idempotent POSTs that create documents or move money:
- Client sends `Idempotency-Key: <uuid>` (generated when the form opens, reused on retry).
- Server stores `(tenant, key) -> request hash + response` in an `idempotency_keys` table with a unique constraint; a repeat returns the stored response; a repeat with a different payload returns 422 `IDEMPOTENCY_KEY_REUSED`; in-flight duplicates get 409.
- Keys expire (24-48h). Do the insert in the same transaction as the business write.

## 7. Data formats
| Thing | Format |
|---|---|
| ids | uuid string (v7 preferred); never expose sequential ints for tenant data |
| instants | ISO 8601 UTC with `Z` (`2026-11-14T17:20:59Z`) |
| dates without time | `YYYY-MM-DD` (never convert via a Date object) |
| money | **decimal string** (`"1500.2500"`), plus `currencyCode` (ISO 4217) on the same object. JSON numbers are doubles: never money |
| quantities | decimal string with the `unit` code |
| enums | stable lowercase/camel string codes (`"draft"`, `"partiallyPaid"`); labels are the client's job. Unknown values must not crash clients |
| booleans | real booleans; no `"yes"/1` |
| null vs absent | absent = not provided (requests) / not applicable (responses); `null` = known to be empty. Document nullable fields |
| field names | camelCase JSON; DB stays snake_case |
| text | UTF-8; trim input; Arabic and mixed-direction text pass through unchanged |

## 8. Actions, bulk, long-running work, files
- **Bulk** endpoints take an array with a cap (e.g. 100), validate all, run in one transaction when atomicity matters, and return per-item results (`{ succeeded: [...], failed: [{ id, code, message }] }`) when partial success is allowed.
- **Long-running** (imports, large exports, reports): `POST` returns `202` with `Location: /jobs/{id}`; `GET /jobs/{id}` returns status/progress/result link. Work runs in a queue worker, not in the request.
- **Files**: upload with multipart, validate type/size, store outside the web root/object storage, return metadata; download through an authorized endpoint or short-lived signed URL; stream, do not buffer.
- **Search endpoints** that need heavier logic still follow the list contract.

## 9. OpenAPI as the contract
- Every endpoint is documented from code: tags, summary, request/response DTOs including the envelope, the standard error responses, security scheme. Use the shared decorators/attributes (`ApiPaginatedResponse`, `ApiStandardErrors`, `[ProducesResponseType]`) so docs cannot drift.
- Publish `openapi.json` in CI. The frontend generates its types from it (`openapi-typescript`), so a backend change that breaks the frontend fails compilation instead of production.
- CI runs an OpenAPI diff (`oasdiff`) against the last released spec and fails on breaking changes unless the version is bumped.
- Swagger UI is **off by default** in production (flag in config).

## 10. Frontend contract checklist
The frontend skill assumes the following. Each is cheap now and expensive to retrofit.
- [ ] `GET /me` returns the user, **permission codes**, company/tenant and base **currency**, locale/time zone, feature flags.
- [ ] Every monetary object carries `currencyCode`; amounts are decimal strings.
- [ ] Mutable resources expose `version`; updates reject stale versions with 409.
- [ ] Documents expose `status` and, ideally, `allowedActions: ["approve","cancel"]` computed server-side (status + permission + rules), so the UI never guesses.
- [ ] Lists follow the pagination contract; search/sort/filter are server-side; filters are typed and documented.
- [ ] Error `code` catalogue is published; validation errors give field paths.
- [ ] Enums are stable codes; reference data (statuses, units, currencies) available via endpoints or documented constants.
- [ ] Reference-entity pickers have lightweight search endpoints (`?search=&pageSize=20` returning id + display fields).
- [ ] Created/updated timestamps and actor display names are available for the detail drawer and audit tab (`GET /resource/{id}/audit`).
- [ ] Export endpoints (CSV/Excel) respect the same filters and permissions.
- [ ] `X-Request-Id` is returned on every response and echoed in errors.

## 11. Versioning and deprecation
- Additive changes (new optional field, new endpoint, new enum value documented as extensible) are non-breaking. Removing/renaming/retyping a field, tightening validation, or changing meaning is breaking.
- Breaking change = new version path (`/v2`) for that resource, old version kept for a published window, `Deprecation`/`Sunset` headers on the old one, usage tracked in logs before removal.
- Never reuse an endpoint for a different meaning.
