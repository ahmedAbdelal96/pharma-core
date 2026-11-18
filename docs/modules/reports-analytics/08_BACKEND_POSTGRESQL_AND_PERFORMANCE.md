# Backend, PostgreSQL, and Performance Contract

## Ownership

Reports owns metric definitions, query orchestration, read DTOs, filter validation, freshness/provenance metadata, and reconciliation views. Domain modules own facts and posting rules. Controllers remain thin; report services are the business/application boundary; private module entities are not cross-read.

The eventual module follows the canonical structure under `Modules/Reports` and registers through `AddReportsModule()`. No implementation is authorized by this discovery package.

## PostgreSQL boundary

PostgreSQL remains the application source of truth after migration. Reports queries the same approved domain facts and does not create a shadow reporting database. A read model, cache, materialized view, Dapper query, or background refresh is allowed only after a measured query/latency problem, explicit invalidation strategy, permission analysis, and reconciliation test.

Use explicit `numeric` precision/scale for money and quantities after domain decisions. Do not port SQL Server `float`/`money` semantics blindly. Preserve source raw values and source identifiers in migration evidence, not as unexplained live formulas.

## Query contract

Every query must be server-side filtered, paginated, bounded, cancellation-aware, and ordered by a stable deterministic key. It must avoid N+1 access, unbounded exports, accidental cross-tenant/store scope, and joins that multiply facts. Count and totals must share the same scope and status/date filters.

Responses should include typed metadata: `metricIds`, `sourceOwner`, `dateBasis`, `asOf`, `freshness`, `scope`, `reconciliationStatus`, `warnings`, `page`, `pageSize`, and `totalCount` where permitted. `BLOCKED` is a structured domain outcome, not an empty success response.

## Performance gates

Before optimization, capture representative query plans and latency for the approved report slice. Set explicit row/page/export limits, index only measured predicates, and test concurrent requests across two stores. Do not introduce Redis, a warehouse, CQRS/mediator, queues, or generic repositories as speculative reporting infrastructure.

## Verification gates

Backend verification must include unit tests for filter/date/permission rules, PostgreSQL integration tests for joins and totals, reconciliation fixtures with duplicates/orphans, and an authorization test for every report/export scope. EF Core InMemory is not an acceptable substitute for integration testing.
