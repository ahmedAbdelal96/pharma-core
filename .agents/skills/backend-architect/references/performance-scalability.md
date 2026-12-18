# PharmaCore performance guidance

Start with correct, measurable behavior in the single ASP.NET Core/PostgreSQL deployment.

- Use async cancellation-aware EF Core calls.
- Paginate every approved list endpoint at the database level.
- Project read-only queries and use AsNoTracking where appropriate.
- Add stable ordering before Skip/Take.
- Avoid N+1 queries, uncontrolled includes, full-table client filtering, and unbounded exports.
- Add indexes based on real filters/joins and inspect EXPLAIN for measured hot queries.
- Use timeouts and bounded retries only for idempotent, justified work.
- Add caching, queues, background workers, or distributed infrastructure only after a measured requirement and approved design.
- Keep transactions short and do not call remote services inside them.

Do not claim scale, latency, or capacity from a build or a small local test. Record the dataset and measurement when performance is part of the task.

## Pharmacy performance verification

- Record host CPU/RAM, runtime/PostgreSQL versions, PostgreSQL memory/connection settings, database identity, row counts and fixture scale with the results. Distinguish SQL-only timings, application-service timings and end-to-end HTTP timings.
- For local development evidence, connect only to the verified `pharmacore_dev` database through PostgreSQL-enforced read-only transactions. Keep every synthetic write in a fresh named `pharmacore_test_*` database and verify its name before setup or cleanup.
- Report the first request separately from warmed samples. A first request can include JIT, EF model/query compilation, connection-pool creation and disk reads; do not blend it into steady-state p50/p95. Record sample count, p50/p95/p99/max, throughput and errors.
- Use `EXPLAIN (ANALYZE, BUFFERS)` on representative source populations before adding indexes. Include hit/read buffers and plan nodes. Small populations that favor a sequential scan do not establish a growth-scale index need.
- Exercise concurrent sales and reads at 1/2/4/8 users; verify stock, FIFO/financial postings, idempotency and rejected operations from PostgreSQL afterward. Measure database pool timeouts and lock waits when the workload supports it. A report read test alone does not prove write safety.
- Report empty operational populations honestly. Use isolated representative purchase/sale/return/payment fixtures for write latency, and never describe their measurements as imported-data performance.
- Treat local measurements as local evidence. Do not claim the prospective 8-GB hardware floor or production-scale capacity unless those conditions were actually tested.

