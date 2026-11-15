# Performance and Scalability

Fast by design, scalable by structure, optimized by measurement. Most backend slowness is in the database and in work done inside the request that should not be. Fix those first; do not start with caches and microservices.

## Contents
1. Budgets and method
2. Database first
3. Request path
4. Caching
5. Async work and queues
6. Concurrency and resilience
7. Horizontal scaling and statelessness
8. Payloads, exports, files
9. Load testing and capacity
10. Performance checklist per feature

---

## 1. Budgets and method
- **Set budgets up front** (adjust to the product): reads p95 < 200 ms and p99 < 500 ms; writes p95 < 400 ms; list endpoints with realistic data (1M rows) within the read budget; startup < 10 s; no endpoint holds a DB connection for more than ~1 s.
- **Measure, then change.** Every optimization starts with a measurement (slow-query log, `EXPLAIN (ANALYZE, BUFFERS)`, trace) and ends with a measurement. Without a number it is a guess.
- **Seed realistic data** in development and CI (100k-1M rows in the big tables): problems invisible at 100 rows (missing index, N+1, O(n^2) loops) appear immediately.
- **Order of attack**: query/indexes -> N+1 and chatty code -> payload size and pagination -> move slow work async -> cache -> scale out -> split services. Skipping ahead costs complexity for little gain.

## 2. Database first
(Details in the database reference.)
- Index every FK, filter and sort key used by hot queries; verify the plan uses it; keep composite order right; use partial/covering indexes for hot lists.
- Eliminate N+1: batch (`WHERE id = ANY($1)`), join, or load related data in one extra query; never query in a loop. The audit script flags suspicious awaits in loops.
- Select only needed columns; paginate in SQL; cap page size; prefer keyset for deep paging; make totals optional on big tables.
- Keep transactions short; never hold one open across a network call; use the right isolation level; avoid long-running queries on the primary (report on a replica or a materialized view).
- Right-size the connection pool; use a pooler (PgBouncer) with many instances; set statement/idle timeouts.
- Bulk operations use set-based SQL (`INSERT ... SELECT`, `UNNEST`, `COPY`, `UPDATE ... FROM`), batches of 500-5000, not row-by-row.
- Maintain: autovacuum healthy, stats fresh (`ANALYZE` after bulk loads), unused indexes dropped, bloat monitored.

## 3. Request path
- **Do the minimum synchronously**: validate, authorize, write, respond. Emails, PDF generation, imports, recalculations, third-party calls -> queue (section 5).
- Avoid per-request heavy work: no JSON schema compilation, regex compilation, DI container building or config parsing inside handlers; initialize once.
- Parallelize independent I/O (`Promise.all` / `Task.WhenAll`) with a bound; never parallelize inside one DB transaction on one connection.
- Async all the way (.NET: no `.Result`/`.Wait()`; Node: no sync fs/crypto in handlers; CPU-heavy work in worker threads or jobs).
- Compression (gzip/brotli) and HTTP/2 at the reverse proxy, not in the app.
- Keep middleware/filters lean: the kernel's guards and interceptors are O(1); do not add per-request database calls there (cache user permissions instead).

## 4. Caching
Cache only after the query/index fix, and only for data that is read much more than written and tolerates staleness.

| Layer | Use for | Notes |
|---|---|---|
| HTTP (`ETag`/`If-None-Match`, `Cache-Control`) | reference data, rarely-changing resources, public content | cheap and effective; `private` for per-user data; version in the URL for immutable assets |
| In-process memory (LRU with TTL) | tiny hot lookups: permissions by user, feature flags, currency/unit tables | per-instance, so short TTL (30-300 s) and tolerate brief inconsistency |
| Redis (shared) | permission/role cache with explicit invalidation on change, rate-limit counters, idempotency keys, session/refresh data, expensive computed views | namespace keys by tenant, set TTLs always, size-bound |
| Materialized views / summary tables | dashboards, reports, aggregates | refresh on schedule or incrementally; show "as of" time |
| CDN | public static/media | signed URLs for private files |

Rules: **never cache without an invalidation story** (TTL, event-driven, or both); include tenant and permission-relevant context in the key; protect against stampedes (single-flight/locking, jittered TTL); never cache authorization decisions longer than your revocation tolerance; cache negatives briefly; measure hit rate; the database stays the source of truth.

## 5. Async work and queues
Move to a queue (BullMQ/Redis, Hangfire, a broker) anything that is slow, retryable, bursty, or must survive a restart: notifications, report/export generation, imports, webhooks out, recalculations, PDF rendering, syncs.
- Job payloads are small (ids, not data); handlers load fresh state.
- **Idempotent handlers**: a job may run twice. Use natural keys / idempotency keys / state checks.
- Retries with exponential backoff + jitter, a max attempts cap, a **dead-letter** queue and an alert on it.
- **Outbox pattern** for "write data and publish an event": insert the event row in the same transaction as the business change; a worker publishes it and marks it sent. This avoids lost or phantom events when the process crashes between commit and publish.
- Concurrency limits per queue/tenant so one tenant cannot starve the rest; priorities for user-facing jobs.
- Long jobs report progress to a job record that the API exposes (`GET /jobs/{id}`).
- Scheduled jobs (cron) run once across instances: leader election or a DB/Redis lock, never "every instance runs it".

## 6. Concurrency and resilience
- **Timeouts everywhere** (HTTP clients, DB, cache, queue) shorter than the caller's timeout; no unbounded waits.
- **Retries** only for idempotent operations, with backoff and jitter, bounded; never retry on 4xx.
- **Circuit breaker + bulkhead** for flaky dependencies (Polly / Http.Resilience, opossum) so one slow upstream cannot exhaust all threads/connections.
- **Backpressure**: bounded queues, bounded concurrency, reject early with 429/503 rather than collapsing. Load-shed non-critical endpoints first.
- **Graceful shutdown**: stop accepting, finish in-flight requests, close pools (`enableShutdownHooks`, host shutdown timeout); readiness fails first so traffic drains.
- **Optimistic concurrency** for edits; pessimistic locks only for hot counters; consistent lock ordering.
- **Idempotency keys** make client retries safe.
- Degrade gracefully: if a non-critical dependency (recommendations, notifications) is down, the core flow still works.

## 7. Horizontal scaling and statelessness
- Instances are **stateless and disposable**: no local files, no in-memory sessions, no in-memory job queues, no sticky sessions. State lives in Postgres, Redis, object storage.
- Config from environment; same image in every environment; health endpoints for the orchestrator; 12-factor logging to stdout.
- Scale out the API (cheap) before scaling up the database (expensive); the database scales by indexing, pooling, caching reads, replicas for reporting, partitioning, and archiving.
- Uploads go straight to object storage via signed URLs when large; the API only issues the URL and records metadata.
- Multi-region/DR: only with a requirement; start with backups + tested restore and a documented RTO/RPO.

## 8. Payloads, exports, files
- Responses are lean: explicit fields, no entity dumps, no deep graphs; offer `fields`/expansion only where genuinely needed.
- Large lists: pagination or cursor; large exports: **async job producing a file** (stream rows with a cursor, write CSV/XLSX incrementally to storage, notify with a download link). Never build a 500k-row array in memory.
- Stream downloads; set proper `Content-Length`/chunking; support `Range` for big files via object storage.
- Limit request size and array length; reject early.

## 9. Load testing and capacity
- Script realistic scenarios with **k6** (or similar): login, list with filters, create, update, search, export trigger. Run against production-like data volume and a production-like database.
- Define pass/fail **thresholds** in the script (`http_req_duration p(95)<300`, `http_req_failed rate<0.01`) and run a short smoke in CI, a full run before releases and after major query changes.
- Find the knee: ramp until latency or errors degrade; note which resource saturates first (DB CPU, pool, locks, app CPU, memory). Record it in `docs/capacity.md`.
- Capacity planning inputs: users, requests/sec at peak (x3 headroom), data growth per month, largest tenant, retention. Revisit quarterly.
- Watch in production: p95/p99 per route, DB slow queries and locks, pool wait time, queue lag, error rate, memory growth. Alert on trends, not only on outages.

## 10. Performance checklist per feature
- [ ] Every list endpoint paginates in SQL, has a page-size cap, a whitelisted sort backed by an index, and a stable tie-breaker.
- [ ] `EXPLAIN` on the main queries with realistic data shows index usage; no seq scans on large tables.
- [ ] No query inside a loop; related data batched or joined.
- [ ] No slow/retryable work in the request (queued instead); external calls have timeouts and bounded retries.
- [ ] Transactions short; no remote calls inside.
- [ ] Exports/imports are async and streamed.
- [ ] New caches have TTL + invalidation + tenant-aware keys, and a measured reason.
- [ ] Added indexes justified by a query; unused ones removed.
- [ ] Load-tested if the feature is hot (login, search, dashboards, posting).
