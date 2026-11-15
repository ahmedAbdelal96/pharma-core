# Backend Project Profile
<!-- Location in repo: .backend/profile.md. Keep under ~150 lines. Facts only. Mark unverified items UNKNOWN.
     The agent updates it at the end of any task that changes a convention, module, permission scheme, decision or gap. -->

last_verified: <YYYY-MM-DD>   verified_by: <agent/owner>

## 1. Product
- name: <system name>            domain/industry: <e.g. accounting, clinic, retail, logistics>
- markets / compliance: <countries, e-invoicing, privacy law, retention rules>
- clients of this API: <web app, mobile, partners>  -> frontend profile: <path or NONE>
- tenancy: <single | shared schema + tenant_id (+RLS) | schema per tenant | db per tenant>
- scale expectations: <users, peak RPS, biggest table rows/year, largest tenant>

## 2. Stack
- framework: <NestJS vX (CJS|ESM) | ASP.NET Core netX>      language: <TypeScript X | C# X>      runtime: <Node X | .NET X>
- database: PostgreSQL <version>   access: <TypeORM | Prisma | Drizzle | Kysely | EF Core | Dapper>   migrations: <tool + folder>
- cache/queue: <Redis | none>  <BullMQ | Hangfire | none>      logging: <pino | Serilog | ...>      docs: <Swagger path>
- tests: <Jest | Vitest | xUnit>  real DB in tests: <Testcontainers | compose | NONE yet>
- package manager: <npm | pnpm | yarn | nuget>

## 3. Commands (exact)
- dev: `...`   build: `...`   typecheck: `...`   lint: `...`
- unit: `...`   e2e/integration: `...`   migrate: `...`   seed: `...`
- audit: `python <skill>/scripts/audit_backend.py . --changed`

## 4. Structure and conventions
- layout: <modules/<feature>/{controller,service,repository,dto,entities} | Modules/<Feature>/{Controllers,Services,...}>
- kernel location: <src/common | Common/>   modules registered in: <app.module.ts | Program.cs>
- api prefix/version: </api/v1>   response envelope: <{data,meta} | other>   error format: <problem+json + code>
- pagination: page/pageSize (max <100>) + sortBy whitelist; cursor for: <endpoints>
- ids: <uuid v7 | bigint identity>   money: <numeric(19,4) + currency_code>   time: <timestamptz UTC>   naming: <snake_case, plural tables>
- soft delete policy: <tables that use it>   optimistic concurrency: <version int | xmin>
- permission format: <module:action>   roles are data in: <table>   public endpoints: <list>
- audit writer: <logger | DB table audit_logs>   audit retention: <...>
- request id header: X-Request-Id   log format: <JSON to stdout>

## 5. Modules
| Module | Owns (tables) | Exposes (service) | Depends on | Status |
|---|---|---|---|---|

## 6. Decisions and rules from the owner (numbered, dated; link ADRs)
1. <rule or decision> (<date>) [ADR-0001]

## 7. Environments and verification
- environments the agent can use: <local compose, staging URL, seed users per role>
- tenants for isolation tests: <A, B>
- how to run the DB for tests: <command>

## 8. Known gaps, tech debt, backlog
- [gap] <what is missing/wrong> -> <needed>
- [later] <idea deliberately deferred>
- [risk] <known risk and mitigation>

## 9. Frontend contract notes
- `/me` returns: <fields>   currency source: <company base currency | per document>   allowedActions: <yes/no>
- error code catalogue: <docs/error-codes.md>   OpenAPI export: <path/url>   generated types: <package/path>
