# PharmaCore PostgreSQL and EF Core

## Fixed setup

- PostgreSQL is the application's source of truth.
- The runtime uses one PharmaCoreDbContext in Infrastructure/Database/.
- Npgsql and EF Core 10 are configured by AddInfrastructure.
- Module entities live with the module.
- Fluent configurations and migrations live centrally in Infrastructure/Database/Configurations/ and Migrations/.
- PharmaCoreDbContextFactory supports design-time commands through PHARMACORE_MIGRATION_CONNECTION_STRING.

Do not add tenant_id/RLS, multi-branch accounting, SaaS tenancy, or legacy SQL Server connectivity before an approved requirement.

## Data integrity

Use NOT NULL, CHECK, UNIQUE, foreign keys, and indexes that reflect real filters and joins. Keep the owning module responsible for writes to its tables. Use transactions around related writes, and add concurrency tokens or idempotency keys when the workflow requires them. Never rely on a pre-check without a database constraint.

For approved financial data, use decimal with explicit precision and a documented currency/date policy. Use UTC for instants. Pharmacy expiry can be month/year or date-only semantics; decide from verified domain requirements, not a generic timestamp default.

## Query performance

Use no-tracking projections for read-only queries. Filter and paginate in SQL. Order before row limiting. Avoid N+1 queries, uncontrolled includes, client-side full-table filtering, and unbounded exports. Use EXPLAIN and realistic data only when a query is important enough to measure.

## Migrations

Migrations are reviewed, forward-only artifacts. Never rewrite an applied migration or use destructive shortcuts to make a test pass. For risky changes, use expand/backfill/contract across releases. Do not auto-migrate a production database at application startup.

## Testing

Use a dedicated real PostgreSQL database for integration tests. The repository uses PHARMACORE_TEST_CONNECTION_STRING; if absent, the integration test explicitly skips and the report must say so. EF Core InMemory is not equivalent and is not accepted for database integration coverage. Never connect tests to the production pharmacy SQL Server or a live business database.

