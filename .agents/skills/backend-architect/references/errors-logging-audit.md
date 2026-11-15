# Errors, Logging, Audit, Observability

Three different records, three different audiences. Do not mix them:
- **Errors** tell the caller what went wrong and what to do.
- **Logs** tell engineers what the system did (technical, can be sampled, rotated).
- **Audit** tells the business who did what to which record (legal/financial, complete, immutable, long-lived).

## Contents
1. Error system
2. Where errors are thrown, mapped and translated
3. Logging
4. Audit trail
5. Observability

---

## 1. Error system
**Taxonomy** (decides status, log level and whether the client sees details):

| Kind | Examples | Class | Status | Log level | Body |
|---|---|---|---|---|---|
| Input | missing field, bad format, unknown property, page size too big | `InvalidInput` | 400 | warn | `errors[]` per field |
| Authentication | no/invalid/expired token | `Unauthorized` | 401 | warn | code only |
| Authorization | missing permission, not your record | `Forbidden` | 403 | warn | code only |
| Not found | unknown id, or hidden from this caller | `NotFound` | 404 | info | entity + id |
| Conflict | duplicate key, stale version, wrong state | `Conflict`, `VersionConflict` | 409 | warn | module code |
| Business rule | "cannot delete active record", "period closed" | `BusinessRule` | 422 | warn | module code + safe details |
| Rate limit | too many requests | framework | 429 | warn | `Retry-After` |
| Dependency | DB timeout, upstream down | mapped | 503 | error | generic |
| Bug / unknown | null reference, unexpected driver error | none | 500 | **error + stack** | generic + traceId |

Rules:
1. **Throw typed errors from services**, with a stable `code`. Never return `null`/`false` to signal failure across layers, never throw bare `Error`/`Exception`, never throw framework HTTP exceptions from business code (they carry no code).
2. **One place maps errors to responses**: the global filter/handler. Controllers do not try/catch. The mapper handles: our errors, framework errors, validation errors, database errors (SQLSTATE `23505` duplicate -> 409, `23503` FK -> 409, `40001/40P01` retryable -> 409, `57014` timeout -> 503), and everything else -> generic 500.
3. **Never leak internals**: no stack traces, SQL, table/constraint names, file paths, library versions, or personal data (a unique-violation `detail` contains the duplicated value: drop it). The client gets a `traceId` to quote; engineers find the stack in logs by that id.
4. **Messages are developer English; the UI translates by `code`.** Keep codes stable; document them.
5. **Fail fast on programmer errors** (missing config at startup, impossible states); do not convert them into 4xx.
6. **Database constraints back up business checks.** A service pre-check gives a friendly code; the constraint guarantees correctness; the mapper turns a violation into 409 either way.
7. **Do not swallow errors.** `catch {}` is a defect. Catch only to add context and rethrow, to compensate, or to translate to a typed error (keep the original as `cause`).
8. **Timeouts and retries are explicit** for every outbound call (HTTP, queue, cache): bounded timeout, bounded retries with backoff and jitter on idempotent calls only, circuit breaker for flaky dependencies.

## 2. Where errors are thrown, mapped and translated
```
repository  -> lets driver errors bubble (or throws NotFound-style null)  [no mapping here]
service     -> throws typed AppException(code)                           [business meaning]
controller  -> does not catch                                            [HTTP only]
filter      -> maps everything to problem+json + logs once               [only mapper]
frontend    -> translates by `code`, shows field errors from errors[]
```
Log each failure **once**, in the mapper, with the traceId. Logging at every layer produces duplicates and noise. (.NET 8's `ExceptionHandlerMiddleware` also logs handled exceptions: silence its category in `appsettings` so only our handler logs; on .NET 9+ use `SuppressDiagnosticsCallback`.)

## 3. Logging
- **Structured JSON to stdout** (pino / Serilog). The platform ships and indexes it. No log files in the container, no `console.log`.
- **Every line carries** `requestId`, `userId`, `tenantId`, `method`, `path` (no query string), `status`, `durationMs`; background jobs carry `jobId`. The request id comes from `X-Request-Id` (accepted if well-formed, else generated) and is returned to the client and propagated to downstream calls.
- **Levels**: `error` = needs a human (bugs, dependency failures); `warn` = rejected/unusual but handled (4xx, retries, slow requests); `info` = lifecycle and one line per request; `debug` = development detail, off in production.
- **Never log**: passwords, tokens, secrets, card numbers, full request bodies, personal data beyond ids. Redact by key list (`redactSensitive`) at the logger level as a safety net, not as the only protection.
- **Slow request/query logging**: warn above a threshold (default 1000 ms request, 200 ms query) with the route and duration; this is how missing indexes surface.
- **Volume control**: do not log health checks; sample or aggregate noisy info lines; set retention and cost alerts.
- Use message templates / structured fields (`Logger.LogInformation("Order {OrderId} approved", id)`), not string concatenation, so logs are queryable.

## 4. Audit trail
**What to audit** (business-significant, not every GET): authentication events (login success/failure, lockout, password/MFA change), permission and role changes, create/update/delete/approve/reject/reverse of business records, financial postings, data exports and bulk operations, configuration changes, access to sensitive records when required by policy. Include failed attempts for security-sensitive actions.

**What an entry contains**: `occurred_at`, `actor_id`, `actor_type` (user/system/job), `tenant_id`, `action` (`order.approve`), `entity`, `entity_id`, `outcome`, `changes` (field -> {from,to}, **redacted**), `reason` (mandatory for reversals/overrides), `request_id`, `ip`, `user_agent`, extra `metadata`.

**Table** (append-only, partition by month when large):
```sql
CREATE TABLE audit_logs (
  id          uuid        PRIMARY KEY,
  occurred_at timestamptz NOT NULL DEFAULT now(),
  tenant_id   uuid,
  actor_id    uuid,
  actor_type  text        NOT NULL DEFAULT 'user',
  action      text        NOT NULL,
  entity      text        NOT NULL,
  entity_id   text,
  outcome     text        NOT NULL DEFAULT 'success',
  changes     jsonb,
  reason      text,
  request_id  text,
  ip          inet,
  metadata    jsonb
);
CREATE INDEX ix_audit_logs_entity   ON audit_logs (tenant_id, entity, entity_id, occurred_at DESC);
CREATE INDEX ix_audit_logs_actor    ON audit_logs (tenant_id, actor_id, occurred_at DESC);
CREATE INDEX ix_audit_logs_occurred ON audit_logs (occurred_at DESC);
-- Immutability: the app role may only INSERT and SELECT.
REVOKE UPDATE, DELETE, TRUNCATE ON audit_logs FROM app_user;
```
Defence in depth: a trigger that raises on UPDATE/DELETE, and periodic hash chaining or shipping to write-once storage if the domain requires tamper evidence.

**Writing it**
- Default = **best effort** (`AuditService.record`): an audit outage must not take the API down; failures are logged loudly.
- Critical records (money, permissions) = **strict + same transaction**: `record(entry, { strict: true })` inside the business transaction so the change and its audit commit together or not at all.
- Use the decorator/attribute for simple "who did what", and call the service explicitly where you need before/after `changes` (never both for the same action).
- Writer abstraction: ship with `LoggerAuditWriter`, replace with `DbAuditWriter` before production:
```ts
// NestJS: DbAuditWriter (using the project's DB access; here a pg-style client)
@Injectable()
export class DbAuditWriter extends AuditWriter {
  constructor(private readonly db: Database) {}   // your wrapper that joins the ambient transaction
  async write(e: AuditEntry): Promise<void> {
    await this.db.query(
      `INSERT INTO audit_logs (id, occurred_at, tenant_id, actor_id, action, entity, entity_id, outcome, changes, request_id, ip, metadata)
       VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,$12)`,
      [randomUUID(), e.occurredAt, e.tenantId, e.actorId, e.action, e.entity, e.entityId, e.outcome,
       e.changes ?? null, e.requestId, e.ip, e.metadata ?? null],
    );
  }
}
// AuditModule.forRoot({ writer: DbAuditWriter })
```
```csharp
// .NET: implement IAuditWriter with the scoped DbContext so it shares the request's transaction
public sealed class DbAuditWriter(AppDbContext db) : IAuditWriter
{
    public async Task WriteAsync(AuditEntry e, CancellationToken ct = default)
    {
        db.AuditLogs.Add(AuditLogRow.From(e));
        await db.SaveChangesAsync(ct);   // strict mode: same SaveChanges/transaction as the change
    }
}
// services.AddScoped<IAuditWriter, DbAuditWriter>();  (replace the default singleton registration)
```
- **Reading audit** is itself permissioned (`audit:read`), filtered by tenant, paginated by the standard contract, and exposed per record (`GET /orders/{id}/audit`) for the detail drawer's audit tab.
- **Retention**: define it (regulation or business). Partition by month; archive/drop old partitions; keep security audit longer than debug-ish audit.
- **Not audit**: request logs, metrics, debug traces. They have shorter retention and different access rules.

## 5. Observability
- **Metrics (RED)**: request Rate, Errors, Duration per route; plus DB pool usage, queue depth/lag, job failures, cache hit rate. Alert on symptoms (error rate, p95 latency, queue lag), not on CPU alone.
- **Tracing**: OpenTelemetry for HTTP, DB and outbound calls; the trace id is the request id. Sample in production.
- **Health**: `/health/live` (process is up) and `/health/ready` (database/cache reachable) as separate endpoints; orchestrators use them for restart vs traffic routing.
- **Error tracking** (Sentry or similar) for 5xx with the traceId, user id (not PII), release version.
- **Runbooks**: for each alert, a short note: what it means, first checks, who to call. Keep them next to the code (`docs/runbooks/`).
