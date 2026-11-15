# PostgreSQL: schema, queries, migrations, scale

The database outlives every framework you will use on top of it. Design it deliberately; correctness is enforced here, not only in code.

## Contents
1. Design workflow and normalization
2. Naming
3. Types
4. Constraints and standard columns
5. Indexing
6. Query rules
7. Transactions, locking, numbering
8. Money and ledgers
9. Multi-tenancy
10. Migrations
11. Operations: pooling, timeouts, roles, backups
12. Scale: partitioning, retention, search
13. Reference DDL

---

## 1. Design workflow and normalization
1. Start from the business: entities, lifecycles, who owns what, volumes (rows per year, hot vs cold). Draw it before writing DDL.
2. **Normalize to 3NF by default.** Every non-key column depends on the key, the whole key and nothing but the key. Repeated groups become child tables; lookups become reference tables; one fact lives in one place.
3. **Denormalize only with evidence**: a measured read bottleneck, and an owner for consistency. Legitimate cases: stored totals on documents (`total_amount` maintained by the service in the same transaction as its lines), counters, snapshot of a name/price at the time of a transaction (a historical fact, not duplication), read models/materialized views for reports.
4. **Snapshot vs reference**: an invoice line keeps the price and description as they were on that day (snapshot) AND the product id (reference). Never rely on the live product row for historical documents.
5. Enforce invariants in the database where possible (NOT NULL, CHECK, UNIQUE, FK). Code can be bypassed by another service, a script, or a bug.
6. One module owns each table (architecture reference). Cross-module FKs are fine; cross-module writes are not.

## 2. Naming
- `snake_case`; tables plural (`purchase_orders`), columns singular; booleans `is_/has_`; instants `*_at`; dates `*_on`/`*_date`; money `*_amount` with `currency_code`.
- PK `id`; FK `<entity>_id`; named constraints/indexes: `pk_`, `fk_<table>_<ref>`, `uq_<table>_<cols>`, `ck_<table>_<rule>`, `ix_<table>_<cols>`. Named constraints make migrations and error mapping readable.
- No reserved words, no quoted mixed-case identifiers, no abbreviations nobody can decode.

## 3. Types
| Need | Use | Avoid |
|---|---|---|
| surrogate id | `uuid` (v7: time-ordered, index-friendly; PG 18 has `uuidv7()`, else generate in the app) or `bigint GENERATED ALWAYS AS IDENTITY` | `serial`, random v4 uuids as clustered-like keys on huge write-heavy tables |
| text | `text` (+ `CHECK (length(...) <= n)` only when a real rule exists) | `char(n)`; `varchar(n)` out of habit |
| money | `numeric(19,4)` + `currency_code char(3)` | `float`, `real`, `money` |
| rates, quantities | `numeric(p,s)` sized to the domain | float |
| instants | `timestamptz` (always UTC in/out) | `timestamp` (without tz) |
| calendar date | `date` | storing dates as text or timestamps |
| booleans | `boolean NOT NULL DEFAULT ...` | smallint/char flags |
| status/enum | `text` + `CHECK (status IN (...))`, or a lookup table with FK when it carries data/labels | native `ENUM` (cannot drop/rename values easily) |
| case-insensitive unique (email) | `citext` or unique index on `lower(email)` | app-side lowercase only |
| semi-structured | `jsonb` for genuinely schemaless payloads (webhook bodies, settings) | jsonb as a substitute for columns you query/filter/join |
| ranges (valid_from/to) | `daterange`/`tstzrange` + exclusion constraints | two columns with no overlap protection |
| search | `tsvector` generated column + GIN; `pg_trgm` for `ILIKE '%x%'` | `ILIKE '%x%'` on large tables without a trigram index |

## 4. Constraints and standard columns
Every business table gets:
```
id uuid PK, created_at timestamptz NOT NULL DEFAULT now(), updated_at timestamptz NOT NULL DEFAULT now(),
created_by uuid, updated_by uuid, version integer NOT NULL DEFAULT 1,
tenant_id uuid NOT NULL        -- if multi-tenant
deleted_at timestamptz         -- only if the business needs history; otherwise hard delete
```
- **NOT NULL by default**; nullable only when "unknown/not applicable" is a real state.
- **FK with explicit ON DELETE** (default `RESTRICT`; `CASCADE` only for true ownership like lines of a document). **Postgres does not index FK columns automatically: add the index** or deletes/joins on the parent scan the child table.
- **Business keys are UNIQUE**; with soft delete make them **partial**: `CREATE UNIQUE INDEX uq_x_code ON x (tenant_id, code) WHERE deleted_at IS NULL;`
- CHECK constraints for ranges and state combinations (`CHECK (paid_amount <= total_amount)`).
- `updated_at` maintained by the application (or a trigger) consistently, never by clients.

## 5. Indexing
- Index for the queries you run: FK columns, WHERE filters, ORDER BY keys, join keys. A table with no indexes except the PK is a defect; a table with ten unused indexes is also one (every index taxes writes).
- **Composite order**: equality columns first, then the range/sort column: for `WHERE tenant_id=? AND status=? ORDER BY created_at DESC` -> `(tenant_id, status, created_at DESC)`. In multi-tenant tables `tenant_id` leads.
- **Partial indexes** for hot subsets (`WHERE status='open'`, `WHERE deleted_at IS NULL`). **Covering** with `INCLUDE` for index-only scans on hot lists.
- GIN for jsonb containment/arrays/full-text; trigram GIN/GiST for fuzzy search; BRIN for huge append-only time-ordered tables.
- Do not wrap indexed columns in functions in predicates (`WHERE lower(email)=...` needs an expression index; `WHERE date(created_at)=...` defeats the index: use a range).
- **Prove it**: `EXPLAIN (ANALYZE, BUFFERS)` on realistic data volume (seed 1M rows, not 10). Find slow queries with `pg_stat_statements`; find dead weight with `pg_stat_user_indexes` (idx_scan = 0 for weeks).

## 6. Query rules
- List only the columns you need (no `SELECT *`); response DTOs map explicit fields.
- **No N+1.** One query for the page, one batched query (`WHERE id = ANY($1)`) for related rows, or a join. Never a query per row in a loop.
- **Pagination**: stable `ORDER BY ... , id`; `LIMIT/OFFSET` for shallow pages; keyset for deep/large:
```sql
-- keyset: next page after (created_at, id) = ($1, $2)
SELECT id, name, created_at FROM orders
WHERE tenant_id = $3 AND (created_at, id) < ($1, $2)
ORDER BY created_at DESC, id DESC
LIMIT $4 + 1;     -- fetch one extra row to compute hasNext
```
- Counts on big tables are expensive: make totals optional, cache them briefly, or use estimates for "about N results".
- Writes: `INSERT ... ON CONFLICT` for upserts; batch with multi-row `INSERT`/`UNNEST`/`COPY` for volume; `RETURNING` instead of a second SELECT.
- Parameterize everything. Dynamic identifiers (sort columns) come only from a whitelist.
- Put work in the database when it is set-based (aggregations, joins), not in application loops.

## 7. Transactions, locking, numbering
- Default isolation `READ COMMITTED` is right for most work. Use `REPEATABLE READ`/`SERIALIZABLE` only for invariants spanning rows, and always with a bounded retry on SQLSTATE `40001`.
- Prefer **optimistic concurrency** for user edits (`version`):
```sql
UPDATE orders SET name = $3, version = version + 1, updated_at = now(), updated_by = $4
WHERE id = $1 AND version = $2 AND deleted_at IS NULL
RETURNING *;          -- 0 rows => not found OR stale version
```
- **Pessimistic** locks (`SELECT ... FOR UPDATE`) for read-modify-write on hot counters/balances; lock rows in a consistent order to avoid deadlocks; keep the transaction short; no network calls inside.
- Queues in Postgres: `SELECT ... FOR UPDATE SKIP LOCKED`.
- **Gapless document numbers** (invoices, receipts) cannot use sequences (they leave gaps on rollback). Use a counter row per `(tenant, series, year)` updated in the same transaction:
```sql
UPDATE doc_counters SET last_no = last_no + 1
WHERE tenant_id = $1 AND series = $2 AND year = $3 RETURNING last_no;   -- row lock serializes issuers
```
  Format the display number (`INV-2026-000123`) from it; store it with a UNIQUE constraint. Plain sequences are fine where gaps are acceptable.
- Set `lock_timeout` and `statement_timeout` per connection or role so one bad query cannot wedge the system.

## 8. Money and ledgers
- Amounts are `numeric(19,4)`, always with a currency; arithmetic in decimals (database or decimal library), rounding rule explicit (half-up to the currency's minor units) and applied once, at a defined step.
- Totals are derived from lines; if stored, maintained in the same transaction and verified by a CHECK or a reconciliation job.
- **Financial postings are append-only.** A journal entry is never updated or deleted; corrections are new reversing entries linked to the original. Double-entry: every entry has lines whose debits equal credits (enforce in the service and with a deferrable constraint trigger); balances are derived from entries (and cached in snapshots for speed, never edited by hand).
- Period close: a `closed_through` date per tenant that blocks postings into closed periods (service rule + trigger).
- Foreign currency: store original amount + currency + rate + base amount at posting time.

## 9. Multi-tenancy
| Model | Isolation | Cost | Use when |
|---|---|---|---|
| Shared schema + `tenant_id` (+ RLS) | logical, strong if enforced | lowest, scales to thousands of tenants | **default for SaaS** |
| Schema per tenant | stronger, per-tenant backup/migrate | migrations x N, limits on schema count | tens-hundreds of tenants with real isolation needs |
| Database per tenant | strongest | highest ops cost | few large/regulated tenants |

Shared-schema rules:
- `tenant_id NOT NULL` on every tenant table; **every index and unique constraint leads with it**.
- Composite FKs `(tenant_id, parent_id)` so a row can never reference another tenant's parent.
- The tenant comes from the verified token/session, never from a request parameter.
- Enforce in the database with **Row Level Security** as a safety net behind the application filter:
```sql
ALTER TABLE orders ENABLE ROW LEVEL SECURITY;
ALTER TABLE orders FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON orders
  USING (tenant_id = current_setting('app.tenant_id')::uuid)
  WITH CHECK (tenant_id = current_setting('app.tenant_id')::uuid);
-- per request/transaction:  SET LOCAL app.tenant_id = '<uuid>';   (the app role must NOT be the table owner or a superuser)
```
- With PgBouncer in transaction mode use `SET LOCAL` inside the transaction (session-level SET leaks across clients).
- Test isolation explicitly: two tenants, same ids/codes, assert nothing crosses (testing reference).

## 10. Migrations
**Rules**
- Schema changes only through **reviewed, versioned, forward-only migrations** committed with the code. Never `synchronize: true` / auto-migrate in production, never manual DDL on production.
- One concern per migration; small; named by intent. The generated SQL is **read before merging** (`dotnet ef migrations script`, `prisma migrate diff`, `typeorm migration:generate` output): ORMs generate locking and destructive statements without warning.
- Application and schema roll out separately: every migration must be compatible with **the previous and the next application version** (zero-downtime): **expand -> migrate -> contract**.
- Run migrations with a dedicated role (DDL rights); the runtime app role has DML only.
- CI applies all migrations to an empty database and to a database restored from the previous release, then runs the tests.
- Data migrations (backfills) are separate from schema migrations, batched, resumable and idempotent.
- Set `lock_timeout` (e.g. `SET lock_timeout = '3s'`) in migrations so they fail fast instead of queueing behind a long query and blocking everything behind them.

**Safe patterns**
| Goal | Safe way | Unsafe |
|---|---|---|
| add column | `ADD COLUMN x type NULL` (or with a constant DEFAULT: instant on PG 11+) | volatile default on a big table (rewrite) |
| make column NOT NULL | add nullable -> backfill in batches -> `ADD CONSTRAINT ... CHECK (x IS NOT NULL) NOT VALID` -> `VALIDATE CONSTRAINT` -> `SET NOT NULL` | `ADD COLUMN x NOT NULL` on a populated table |
| add index | `CREATE INDEX CONCURRENTLY` (outside a transaction block) | plain `CREATE INDEX` on a live big table |
| add FK / CHECK | `... NOT VALID` then `VALIDATE CONSTRAINT` (no long lock) | direct add scanning with a strong lock |
| rename column/table | add new + dual-write/copy -> switch reads -> drop old in a later release | `RENAME` while old code still runs |
| change type | new column + backfill + switch + drop | `ALTER COLUMN TYPE` (full rewrite + lock) |
| drop column/table | stop using it, deploy, wait a release, then drop | drop in the same release as the code change |
| enum values | text + CHECK/lookup: edit the constraint | native enum rename/removal |

Seeds: reference data (permissions, roles, statuses, currencies) via idempotent seed scripts (`ON CONFLICT DO UPDATE`); never mix demo data into production seeds.

## 11. Operations
- **Connection pool**: size per instance so that `instances x pool <= max_connections - reserved`; start small (10-20 per instance), measure. Use PgBouncer (transaction mode) when many instances/serverless; remember prepared statements and session state caveats.
- **Timeouts**: `statement_timeout` (e.g. 30 s API, higher for jobs), `idle_in_transaction_session_timeout` (e.g. 60 s), `lock_timeout`; client connect/query timeouts too.
- **Roles**: owner/migrator (DDL) != app (DML) != read-only (reporting/replica) != superuser (never used by apps). `REVOKE` everything from PUBLIC, grant what is needed. Audit table: INSERT/SELECT only.
- **Backups**: automated base backups + WAL archiving (PITR); **test restores on a schedule**; know the RPO/RTO. Encrypt at rest and in transit (TLS, `sslmode=verify-full`).
- **Autovacuum** on; watch bloat and long-running transactions (they block cleanup); tune per hot table when needed.
- Read replicas: only for reports/heavy reads that tolerate lag; never read-your-writes flows.

## 12. Scale
- **Partitioning**: time-range partitions for append-heavy tables (audit logs, events, ledger lines) beyond tens of millions of rows or when retention means dropping old data: `DROP PARTITION` is instant, `DELETE` is not. Partition key must be in the PK/unique constraints.
- **Archiving/retention**: define per table; move cold data to archive tables/storage; keep indexes small by keeping hot tables small.
- **Search**: `tsvector` + GIN for word search, `pg_trgm` for substring/fuzzy, before adding a search engine. Arabic: configure an appropriate text search config/dictionary or normalize (strip tashkeel, unify alef/ya/ta-marbuta forms) at write time into a search column.
- **JSONB**: index with GIN only for the access paths you use; avoid unbounded growth of a single document; promote frequently filtered keys to real columns.
- **Bulk reads** (exports): stream with a server-side cursor/keyset batches, never load a million rows in memory.

## 13. Reference DDL
```sql
CREATE TABLE purchase_orders (
  id            uuid          PRIMARY KEY,
  tenant_id     uuid          NOT NULL,
  code          text          NOT NULL,
  name          text          NOT NULL,
  description   text,
  status        text          NOT NULL DEFAULT 'draft',
  total_amount  numeric(19,4) NOT NULL DEFAULT 0,
  currency_code char(3)       NOT NULL,
  version       integer       NOT NULL DEFAULT 1,
  created_at    timestamptz   NOT NULL DEFAULT now(),
  updated_at    timestamptz   NOT NULL DEFAULT now(),
  created_by    uuid          NOT NULL,
  updated_by    uuid          NOT NULL,
  deleted_at    timestamptz,
  CONSTRAINT ck_purchase_orders_status CHECK (status IN ('draft','active','archived')),
  CONSTRAINT ck_purchase_orders_total  CHECK (total_amount >= 0)
);
CREATE UNIQUE INDEX uq_purchase_orders_code   ON purchase_orders (tenant_id, code) WHERE deleted_at IS NULL;
CREATE INDEX        ix_purchase_orders_list   ON purchase_orders (tenant_id, status, created_at DESC, id) WHERE deleted_at IS NULL;

CREATE TABLE purchase_order_lines (
  id          uuid          PRIMARY KEY,
  tenant_id   uuid          NOT NULL,
  order_id    uuid          NOT NULL,
  line_no     integer       NOT NULL,
  item_id     uuid          NOT NULL,                -- reference
  description text          NOT NULL,                -- snapshot at order time
  quantity    numeric(18,4) NOT NULL CHECK (quantity > 0),
  unit_price  numeric(19,4) NOT NULL CHECK (unit_price >= 0),
  CONSTRAINT fk_pol_order FOREIGN KEY (order_id) REFERENCES purchase_orders (id) ON DELETE CASCADE,
  CONSTRAINT uq_pol_line  UNIQUE (order_id, line_no)
);
CREATE INDEX ix_pol_order ON purchase_order_lines (order_id);   -- FK index
```
