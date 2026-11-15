# Architecture: modular, layered, and no more complex than needed

## Contents
1. Principles
2. Module anatomy (NestJS and .NET)
3. Layer responsibilities
4. The `common` kernel
5. Module boundaries
6. Transactions
7. Complexity budget
8. Growth path
9. New-module checklist
10. Comments, docs, naming

---

## 1. Principles
1. **Modular monolith first.** One deployable, many modules with hard boundaries. It is the cheapest architecture that can still grow: modules can be extracted into services later because their boundaries are already real.
2. **Dependencies point inward and downward.** controller -> service -> repository -> database. Never upward (a repository never calls a service) and never sideways into another module's internals.
3. **One way to do each thing.** Pagination, errors, auth, audit, logging, validation, response shape: each exists once in `common`, and every module uses it. Consistency is what makes a system maintainable by someone who did not write it.
4. **Business rules live in services, and only there.** Controllers translate HTTP. Repositories translate storage. Everything a business person would call "a rule" is in a service method you can unit test without a server or a database.
5. **Complexity budget.** Every pattern must solve a problem you have today (section 7). The goal is a structure that grows without being rewritten, not one that anticipates every future.

## 2. Module anatomy

NestJS (`src/`):
```
main.ts  app.module.ts
config/                    env schema, typed config
common/                    shared kernel (section 4)
modules/<feature>/
  <feature>.module.ts      wiring; exports the SERVICE only
  <feature>.controller.ts  HTTP only
  <feature>.service.ts     business rules, transactions, audit
  <feature>.repository.ts  the only place that knows storage
  dto/                     create / update / query / response
  entities/                persisted shape (ORM entity or table type)
  <feature>.errors.ts      stable error codes
  <feature>.permissions.ts permission codes
  __tests__/  README.md
database/ (or migrations/) migrations, seeds
test/                      e2e + helpers
```

.NET (project root or `src/<App>.Api/`):
```
Program.cs                 composition root only
Common/                    shared kernel
Modules/<Feature>/
  Controllers/ Services/ Repositories/ Entities/ Dtos/
  <Feature>Module.cs       AddXModule(): registers its own services
  <Feature>Errors.cs  <Feature>Permissions.cs  README.md
Tests/                     separate xUnit project
```
Start with ONE project and folders. Split into projects (Domain / Application / Infrastructure / Api) only when a second host, a team boundary or compile-time enforcement justifies it; until then enforce boundaries with architecture tests (NetArchTest) or lint rules (`eslint-plugin-boundaries`, `dependency-cruiser`).

## 3. Layer responsibilities

| Layer | Does | Never does |
|---|---|---|
| Controller | bind + validate input (DTO), declare access policy, call ONE service method, map to response DTO, set status | business rules, queries, transactions, catching exceptions |
| Service | rules, state transitions, orchestration, transactions, audit, calls other modules' services | HTTP types (Request/Response/HttpContext), query builders, SQL, ORM types in its signatures |
| Repository | queries, persistence, mapping rows <-> entities, translating storage details | business decisions, other modules' tables, HTTP |
| Entity | persisted shape | validation of requests, response formatting |
| DTO | the API contract (request/response), validation attributes | behavior beyond mapping (`from(entity)`) |

Details that prevent real bugs:
- **Never return entities from controllers.** Map to a response DTO with an explicit field list; adding a column then cannot leak data.
- **Repositories return entities or simple read models**, never query builders or `IQueryable`. A leaked `IQueryable` moves query logic into services and breaks the layer.
- **No generic CRUD repository** that every module inherits. It hides real queries behind a lowest-common-denominator API. Write the queries each module actually needs (the template shows the contract).
- **Services take the acting user explicitly** (`actorId`) instead of reading ambient request state. It keeps them callable from jobs, tests and other modules.
- **Pre-checks are for good errors, constraints are for correctness.** A service may check "code already used" to return a clear message, but the unique index is what actually prevents duplicates under concurrency.

## 4. The `common` kernel
Everything used by more than one module lives here, and nothing here depends on a module.

| Area | Contents |
|---|---|
| errors | error code catalogue, `AppException` family, the ONE exception filter/handler |
| http | request id/correlation, response envelope, current user, security headers |
| pagination | query DTO, page/cursor result types, sort whitelist, cursor codec |
| security | auth guard/scheme, permission decorator + guard/policy, ownership helpers |
| audit | audit service, writer abstraction, decorator/filter, diff + redaction |
| docs | Swagger decorators (`ApiPaginatedResponse`, `ApiStandardErrors`...) |
| config | validated environment/options |
| database | transaction runner abstraction, base types for migrations/seeds |
| health | live/ready endpoints |

Rules: **extract on the second use** (copy once, extract at the second copy); common stays small and boring; a change in common is a change to every module, so it needs tests (the template ships them).

## 5. Module boundaries
- **Public API of a module = its service(s).** Others import the module and inject the service. They never import its repository, entity or DTO internals.
- **Own your tables.** Only the owning module writes its tables. Another module that needs the data asks the service, or reads through a published read model/view. Foreign keys between modules inside one database are acceptable (integrity matters) but joins across ownership boundaries in repositories are a coupling smell: prefer fetching ids then asking.
- **No circular dependencies.** If A needs B and B needs A, one of them is doing too much, or the interaction should be an event (`order.approved` -> stock module reacts). Use an in-process event emitter now; the same events become a message bus when a module is extracted.
- **Cross-module reads in lists** (show customer name next to an order): store the needed display field or fetch ids in one batched call; never call another module per row (N+1).
- **Enforce it.** Lint/architecture test that fails when `modules/a` imports `modules/b/**` internals or when `common` imports a module.

## 6. Transactions
- The **service method** is the unit of work: it opens the transaction, calls repositories (and other services) inside it, and commits or rolls back.
- Repositories must participate in the ambient transaction without it being passed everywhere: AsyncLocalStorage-based transaction context (Node) or a scoped `DbContext` / `IDbTransaction` (.NET). One `TransactionRunner.run(fn)` abstraction in common keeps services ORM-agnostic.
- Keep transactions short and local: no HTTP calls, emails or queue publishes inside (publish after commit, or write to an outbox table inside the transaction and let a worker publish).
- Critical audit entries (money, permissions) are written inside the same transaction, strict mode.
- Retry only idempotent work, and on serialization/deadlock errors (SQLSTATE 40001/40P01), with a small bounded retry.

## 7. Complexity budget

| Pattern | Adopt when | Default |
|---|---|---|
| Interface for a repository | you have/anticipate a second implementation, or you want service tests without a database | .NET: yes (cheap); Nest: concrete class, abstract only at real seams |
| Interface for a service | multiple implementations exist | no |
| CQRS / MediatR / command bus | read and write models genuinely diverge, or you need pipeline behaviors across many handlers | no |
| Domain events (in-process) | two modules must react without depending on each other | yes, when needed |
| Event sourcing | audit/replay IS the product requirement | no |
| Separate Domain/Application/Infrastructure projects | several hosts or teams, or you need compile-time boundaries | no, start with folders |
| Generic repository / unit-of-work wrapper over an ORM that already is one | never as a reflex | no |
| Mapper library (AutoMapper/Mapster/class-transformer maps) | dozens of trivial identical mappings | no: static `from()` is explicit and testable |
| Microservices | independent scaling/ownership/deploy is a measured need | no |
| Caching layer | measured latency/load problem not solved by indexing | no |
| Message broker | work must survive restarts or cross services | queue only for async jobs first |

When tempted to add something: write down the problem it solves and how you would notice it was needed. If you cannot, skip it.

## 8. Growth path
1. Modular monolith, one database, clear module ownership of tables.
2. Hot spots get indexes, caching and queues (see performance reference), still one deployable.
3. If a module needs independent scaling or team ownership: it already has its own tables, its public API is its service, its integration is events. Extract it, replace the in-process call with HTTP/gRPC and the in-process event with a broker. Nothing else changes.
Data volume growth is handled in the database (indexes, partitioning, archiving), not by splitting code.

## 9. New-module checklist
1. Write the mini-spec: actors, permissions, lifecycle/states, rules, edge cases, data it owns (what is in/out of scope).
2. Define the contract first: endpoints, DTOs, error codes, permission codes (api-contract reference). Frontend can start from it.
3. Design the schema (database reference): tables, constraints, indexes, standard columns, migration.
4. Repository (queries), then service (rules + transactions + audit), then controller (+ Swagger decorators/XML docs).
5. Register permissions (seed) and wire into roles.
6. Tests: service rules, API matrix (401/403/validation/conflict/pagination), tenant isolation if multi-tenant, concurrency for updates.
7. Module README (purpose, endpoints, rules, error codes) and ADRs for non-obvious decisions.
8. Run typecheck/build, tests, `audit_backend.py`, and report honestly.

## 10. Comments, docs, naming
- **Comments explain WHY and rules, not WHAT.** Good: `// RULE: archived records are read-only; restore by changing status.` Bad: `// increment i`. Keep a short doc comment (JSDoc / XML `<summary>`) on every public service method and DTO field: they feed Swagger and onboarding.
- Mark business rules with a greppable tag (`RULE:`) and, for non-obvious trade-offs, `WHY:`. Remove commented-out code; git remembers.
- Every module has a short README (template provided). Cross-cutting decisions go in `docs/adr/NNNN-title.md` (context, decision, alternatives, consequences). `docs/architecture.md` stays true and short.
- Names: modules plural kebab (`purchase-orders`), classes PascalCase with a role suffix (`PurchaseOrdersService`), error/permission codes stable and greppable (`PURCHASE_ORDER_CODE_TAKEN`, `purchase-orders:approve`), DTOs by intent (`CreateXDto`, `UpdateXDto`, `QueryXsDto`, `XResponseDto`).
- Method names are verbs about intent (`approve`, `archive`), not CRUD echoes, when the action is a business operation.
