# Pharmacy Platform — Architecture & Project Structure Contract

**Status:** Approved baseline for implementation planning  
**Document type:** Engineering architecture / repository structure / implementation guardrails  
**Applies to:** Backend (ASP.NET Core) + Frontend (React) + PostgreSQL  
**Purpose:** The implementation agent must read this document **before creating or modifying the project**. Implement the agreed structure faithfully, without inventing additional architectural layers, projects, or infrastructure.

---

## 1. Project Context and Fixed Decisions

We are building a new pharmacy management platform that **starts with the database foundation, then System Settings, Users & Permissions, and Employees** and can grow into a complete pharmacy management application. Development happens on a separate laptop using an isolated copy of the existing pharmacy system backup. The existing Windows pharmacy application and its production SQL Server database must remain untouched.

### Approved decisions

| Area | Decision |
|---|---|
| Backend | **ASP.NET Core 10 Web API**, C# |
| Backend structure | **One application project**, modular folders; pragmatic Clean Architecture / separation of concerns |
| Frontend | **React + TypeScript + Vite** |
| Frontend structure | **Feature/module-based**, with each module owning its pages, routes, components, hooks, API calls, and types |
| Primary database | **PostgreSQL**, independent from the legacy database |
| ORM | **EF Core 10**, `Npgsql` provider; LINQ for ordinary CRUD |
| Complex reports | Optimized SQL and **Dapper only when justified** by measurable benefit |
| UI | Tailwind CSS + shadcn/ui; reusable components |
| Async server state | TanStack Query |
| Testing | .NET unit/integration tests; frontend unit/component tests; Playwright E2E as features mature |
| Architecture | **Modular monolith**, single deployable backend, no microservices |
| Local development | Laptop, isolated development databases; local tools are chosen for simplicity |
| Future deployment | Windows pharmacy PC; backend as Windows Service, frontend served as static assets; secure external access |
| Future hosting | Cloud-capable without rewriting domain/application code; avoid cloud-specific coupling |

**Baseline approval note:** at the time this architecture baseline was approved, business-specific report definitions had not been decided. The Reports & Analytics slice is now separately authorized and implemented under `docs/modules/reports-analytics/`; future formulas must follow its metric dictionary and owning-domain contracts.

**Scope of this document:** coding structure and engineering rules. This document is **not** permission to implement all business modules or reports before their requirements are agreed.

---

## 2. Architectural Principles

1. **Simple, strict structure:** use a single API `.csproj`; tests may have separate test `.csproj` files. Do not split each module/layer into a new assembly.
2. **Modules own business behavior:** controllers, services, repositories (where useful), interfaces, DTOs, validators, entities, and DI live under the owning module.
3. **Central Infrastructure owns database plumbing:** one primary `PharmacyDbContext`, EF Core configurations and migrations in `Infrastructure/Database`. Domain/entity classes belong to their respective modules.
4. **Central Common owns cross-cutting concerns:** auth helpers/policies, logging setup, exception handling, middleware, pagination, validation primitives, standardized responses. Business logic must never be moved to Common just because it is called twice.
5. **Thin controllers; business logic in services:** controllers handle HTTP concerns; services enforce business rules and orchestrate work; repositories encapsulate useful database access logic. Avoid meaningless pass-through layers.
6. **Dependency injection per module:** each module registers its own services with a named extension; `Program.cs` remains a short composition root.
7. **Feature ownership in the frontend:** no dumping all hooks, pages, routes, or services into global folders. Share only genuinely reusable, module-agnostic code.
8. **Performance and correctness before added infrastructure:** server-side pagination, selective projections, indexes, query measurement, proper transactions. No Redis, queues, distributed systems, or premature abstractions unless a measured requirement supports them.
9. **Safety around legacy data:** SQL Server backup is a source for inspection/import, **not** our application's PostgreSQL schema or live runtime database.
10. **Enforce standards in tests/CI**, not just comments or documentation.

### Long-lived product execution standard

PharmaCore is expected to become a large, continuously evolving product. Every prompt and implementation step must therefore be executed at senior product, architecture, and engineering quality: understand the user/business goal and legacy evidence first, use the applicable project skills, define ownership and contracts, design the workflow and data lifecycle, implement coherently, and verify the real affected boundaries. Shortcuts that merely make a local change compile are not acceptable when they create future rework, architectural drift, migration risk, security weakness, inconsistent UX, or untestable behavior. This standard applies equally to backend, frontend, database, product design, documentation, tests, reviews, and refactors.

---

## 3. Repository Layout

```text
pharmacy-platform/
├── backend/
│   ├── Pharmacy.slnx                  # .NET solution
│   ├── src/
│   │   └── Pharmacy.Api/              # ONE ASP.NET Core runtime project
│   │       ├── Modules/
│   │       │   ├── Auth/
│   │       │   ├── Products/
│   │       │   ├── Inventory/
│   │       │   ├── Sales/
│   │       │   ├── Purchases/
│   │       │   ├── Reports/
│   │       │   └── LegacyImport/
│   │       ├── Infrastructure/
│   │       │   ├── Database/
│   │       │   │   ├── PharmacyDbContext.cs
│   │       │   │   ├── Configurations/
│   │       │   │   └── Migrations/
│   │       │   └── Integrations/
│   │       ├── Common/
│   │       │   ├── Authentication/
│   │       │   ├── Authorization/
│   │       │   ├── Middleware/
│   │       │   ├── Logging/
│   │       │   ├── Exceptions/
│   │       │   ├── Pagination/
│   │       │   ├── Validation/
│   │       │   └── Responses/
│   │       ├── Extensions/
│   │       ├── Program.cs
│   │       ├── appsettings.json
│   │       └── Pharmacy.Api.csproj
│   └── tests/                          # Separate test projects are allowed
│       ├── Pharmacy.UnitTests/
│       ├── Pharmacy.IntegrationTests/
│       └── Pharmacy.ArchitectureTests/  # Add only if it adds enforceable value
├── frontend/
│   ├── src/
│   │   ├── app/
│   │   │   ├── router/
│   │   │   ├── providers/
│   │   │   └── layouts/
│   │   ├── modules/
│   │   │   ├── auth/
│   │   │   ├── products/
│   │   │   ├── inventory/
│   │   │   ├── sales/
│   │   │   ├── purchases/
│   │   │   └── reports/
│   │   ├── common/
│   │   │   ├── components/ui/
│   │   │   ├── hooks/
│   │   │   ├── api/
│   │   │   ├── guards/
│   │   │   ├── utils/
│   │   │   └── types/
│   │   ├── App.tsx
│   │   └── main.tsx
│   └── e2e/
├── docs/
│   └── PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md
├── scripts/
├── deploy/                              # Introduce when packaging is required
│   ├── windows/
│   └── cloud/
├── .gitignore
└── README.md
```

**Important:** This tree shows the *long-term location* of modules. **Do not create empty folders or placeholder controllers for modules that have no approved features yet.** The first assignment can establish one representative vertical slice and the foundations actually required.

Avoid an additional root-level `Controllers/` folder: controllers live inside their owning module. Avoid duplicating an entity in `Infrastructure/Entities/` and `Modules/Products/Entities/`.

---

## 4. Backend Module Contract

Use the following template **only as a guide**; create files when needed, not as ceremonial boilerplate.

```text
Modules/Products/
├── Controllers/
│   └── ProductsController.cs
├── Services/
│   └── ProductService.cs
├── Repositories/
│   └── ProductRepository.cs          # Only when it provides value
├── Interfaces/
│   ├── IProductService.cs
│   └── IProductRepository.cs          # If repository exists/needed
├── Entities/
│   └── Product.cs
├── DTOs/
│   ├── ProductResponse.cs
│   └── ...
├── Validators/                         # When validation is nontrivial
└── DependencyInjection.cs
```

### Responsibilities

- **Controllers:** route bindings, status codes, request/response contracts, authorization attributes/policies, cancellation token forwarding. No SQL, direct entity mutation, or business calculations.
- **Services:** domain/application rules, authorization for object-level operations where applicable, multi-step orchestration, transactions when necessary. Services depend on interfaces when an abstraction provides value.
- **Repositories:** EF Core reads/writes and reusable data-access queries. Use when it improves clarity/reuse/testability, not as a mandatory wrapper for each `DbSet` call.
- **Entities:** strongly typed module-owned models. Avoid making entities HTTP contracts. Keep business invariants here or in module services as appropriate.
- **DTOs:** explicit input/output types; never expose EF entities directly as public API payloads.
- **Interfaces:** meaningful contracts, especially at boundaries or for test seams. No needless `IThing` for every small class.
- **Validators:** request validation; keep validation distinct from persisted business invariants.
- **DependencyInjection:** register the module's concrete services and interfaces, and nothing belonging to other modules.

### Dependency direction and module boundaries

```text
HTTP Controller --> Module Service --> Repository/DbContext --> PostgreSQL
                                \----> Another module's PUBLIC service contract (if necessary)
```

- A module must not call another module's controller or import private repository/service implementations.
- Cross-module communication uses an explicit, small public interface/contract. Avoid circular dependencies.
- `Common` must not reference any particular business module.
- `Infrastructure/Database` necessarily maps module entities using EF Core, which is acceptable for this **single-project, pragmatic architecture**. Do not claim compile-time clean-architecture isolation where it does not exist.
- Do not introduce MediatR/CQRS, generic repositories, event buses, or extra assemblies unless a concrete use case justifies them.

### DI registration

**Each module provides one registration entry point.** Example:

```csharp
namespace Pharmacy.Api.Modules.Products;

public static class DependencyInjection
{
    public static IServiceCollection AddProductsModule(this IServiceCollection services)
    {
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IProductRepository, ProductRepository>(); // only if needed
        return services;
    }
}
```

`Program.cs` contains composition, not per-feature registrations:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCommonServices(builder.Configuration);
builder.Services.AddAuthModule();
builder.Services.AddProductsModule();   // register only implemented modules
builder.Services.AddReportsModule(); // read-only report projections

var app = builder.Build();
app.UseCommonMiddleware();
app.MapControllers();
app.Run();
```

The code above is **illustrative**, not a fully configured security pipeline. The real pipeline must respect ASP.NET Core middleware ordering (routing, authentication, authorization, exception handling, etc.). Keep startup predictable and short.

---

## 5. Database & Infrastructure Contract

### PostgreSQL is our application's source of truth

- `Infrastructure/Database/PharmacyDbContext.cs` contains the EF Core DbContext.
- Module entities live with their business module, e.g. `Modules/Products/Entities/Product.cs`.
- Fluent EF Core mappings live centrally in `Infrastructure/Database/Configurations/`, e.g. `ProductConfiguration.cs`.
- EF Core migrations live centrally in `Infrastructure/Database/Migrations/`; schema changes are version-controlled.
- `AddInfrastructure(configuration)` registers the DbContext, provider, connection resiliency as warranted, and other genuinely shared infrastructure.
- Keep configuration in environment-based settings; secrets must never be committed.
- Use explicit constraints, keys, unique indexes, appropriate foreign keys and `decimal` precision for financial values. Apply UTC time policy and document it; pharmacy expiry dates may be **date/month semantics** rather than timestamps.
- Include database-specific integration tests, not just EF Core InMemory tests.
- Paginate **every list endpoint** at the database level; define a common page/request/response contract with reasonable bounds. Prefer projection over loading full entities and use no-tracking queries for read-only operations.
- Avoid N+1 queries, uncontrolled includes, client-side filtering of entire datasets, and premature caching. Profile important queries and add indexes based on filters and joins.
- Use a consistent unit-of-work transaction around multi-table writes when required.

### What the legacy backup means (do not confuse these databases)

The supplied pharmacy backup (`.bak`) is a **SQL Server database backup**, not a PostgreSQL database. It cannot be attached to PostgreSQL or scaffolded with the Npgsql provider as-is.

We will eventually:

1. Restore the supplied backup into an **isolated development SQL Server database**.
2. Study its actual schema, relationships, data semantics, and business calculations.
3. Design the corresponding PostgreSQL entities/mappings **for our new application**; reuse concepts/data where sound, not blindly all legacy table shapes.
4. Build an isolated, testable `LegacyImport` adapter to extract, transform, validate, and import records.
5. Keep original source identifiers/mappings and import-run metadata so repeated imports are deterministic, idempotent, and traceable.
6. Reconcile counts, stock quantities, document totals, returns, and other critical figures; report rejects and discrepancies. A successful import command does **not** by itself prove correctness.
7. Before a final cutover, take the most recent backup, rehearse the import, verify balances and decide the authoritative system for each operation. Never overwrite data native to the new system without an explicit migration/cutover rule.

**Absolute protection rules:** never connect development code to the live pharmacy database; never write to the legacy production database; never commit real pharmacy customer/business data, backups, passwords, or connection strings. A future read-only production connector requires a separately approved deployment plan and least-privilege credentials.

**Important nuance:** EF Core is our ORM for PostgreSQL; it does **not** eliminate the need for a SQL Server-to-PostgreSQL transformation and reconciliation process.

---

## 6. Common — Shared Cross-Cutting Code

`Common` is intentionally small and generic. Organize only what the implemented app actually needs:

| Folder | Purpose |
|---|---|
| `Authentication/` | Shared authentication integration, identity context helpers |
| `Authorization/` | Reusable policies/requirements, access conventions |
| `Middleware/` | Exception/correlation/security request middleware |
| `Logging/` | Structured logging conventions, redaction, request correlation |
| `Exceptions/` | Central error handling and domain/application exception types |
| `Pagination/` | Standard list request bounds and paged response models |
| `Validation/` | Shared validation wiring and base primitives |
| `Responses/` | API problem/error response conventions |

Rules:

- Prefer platform capabilities (ASP.NET Core logging, authorization, ProblemDetails) before custom frameworks.
- Authorization must be enforced server-side on every protected operation; frontend guards are presentation only.
- Avoid recording medical/customer data, credentials, access tokens or secrets in logs.
- Do not make a universal `BaseService`, `BaseRepository`, `BaseController`, or `Utils` dumping ground.
- Promote duplication to Common only after a real cross-module use case shows it is broadly applicable.

---

## 7. Frontend Module Contract

Each frontend module owns its feature-specific assets. Example:

```text
frontend/src/modules/products/
├── pages/
│   ├── ProductsPage.tsx
│   └── ProductDetailsPage.tsx
├── components/
│   ├── ProductsTable.tsx
│   └── ProductFilters.tsx
├── hooks/
│   ├── useProducts.ts
│   └── useProduct.ts
├── services/
│   └── products.api.ts
├── types/
│   └── product.types.ts
├── schemas/                            # Only when needed
├── utils/                              # Only module-specific utilities
├── routes.tsx                          # Routes owned by this module
└── index.ts                            # Explicit public exports if needed
```

### Frontend ownership rules

- `app/router/`: composes route definitions exported from implemented modules; does not contain each module's page internals.
- `app/providers/`: global providers, such as auth/query/theme; initialize once.
- `app/layouts/`: application layout, navigation, shell.
- `modules/<name>/pages/`: route-level views, thin and composed from module hooks/components.
- `modules/<name>/components/`: feature-only UI.
- `modules/<name>/hooks/`: feature state/query orchestration.
- `modules/<name>/services/`: typed backend API calls through the one shared API client.
- `modules/<name>/routes.tsx`: this module's routes with lazy loading when appropriate.
- `common/components/ui/`: shadcn/ui primitives and genuinely reusable UI.
- `common/api/`: HTTP client, auth/error interception, shared API transport types.
- `common/guards/`: UI route-level access checks; never the sole security enforcement.
- `common/hooks|utils|types/`: generic reusable code **only**.

Do not import a private file deep inside another module (`modules/sales/components/...`). Use public module exports/explicit contracts only. Avoid circular imports.

### State/data rules

- TanStack Query for server state, caching, fetching, and invalidation.
- Form state lives close to its form. Do not add a global state store until there is a demonstrated cross-feature need.
- Never duplicate business accounting, stock, financial totals or permissions logic in React. Backend owns authoritative calculations and security decisions.
- All data tables have server-side pagination, sorting/filtering where relevant, loading/empty/error states, and predictable query keys.
- Keep large routes lazy-loaded; prioritize usable loading states over speculative performance tricks.
- Consistent design system, responsive layouts, keyboard accessibility, and clear Arabic support are expected. Do not hard-code text direction and layout in a way that prevents Arabic RTL (and optional English LTR later).

### Frontend dependencies / quality

Use shared design tokens and reusable UI primitives. Enforce module import restrictions via ESLint rules or another **simple** automated mechanism; avoid an additional framework solely for import boundaries.

---

## 8. API, Security, and Performance Standards

- REST endpoints with explicit DTOs, conventional HTTP status codes, and OpenAPI documentation.
- Central consistent error responses (`ProblemDetails` or equivalent); no raw stack traces to clients.
- Authentication and policy-based authorization in the backend, with object-level checks when needed.
- Passwords must use an approved secure password hasher; never copy legacy passwords or assume they can be reused safely.
- Validate user input, page size, filters, date ranges and sort fields via allowlists.
- Use `CancellationToken` for I/O and cancellation-aware queries where appropriate.
- All list results are paginated; unbounded exports run through a deliberate export workflow.
- Finance and stock calculations use well-defined numeric precision, rounding, unit conversions and date conventions—not `double` for money.
- Reporting may use optimized read-only projections and Dapper for measured slow queries. Do not route every report through dozens of unrelated services or write into other modules' tables.
- Reports & Analytics has an implemented, separately authorized metric scope in `docs/modules/reports-analytics/03_METRIC_DICTIONARY.md`. Keep financial, employee, migration-evidence, and export endpoints permission-separated; keep legacy evidence distinct from modern posted facts and do not invent unavailable accounting/valuation formulas.
- Do not expose SQL Server or PostgreSQL ports publicly. External access goes to the authenticated web application via a secure access method (e.g. private network or managed tunnel).
- Track performance with metrics and realistic test data before adding caching/background services.

---

## 9. Local Development and Deployment Boundaries

### During development (separate laptop)

- Create a **separate PostgreSQL development database** for the new application.
- Before designing a business module or entity, inspect its legacy SQL Server equivalent from a dated, isolated, read-only restore and document field, identifier, relationship, history, data-quality, and operational-semantic decisions. Do not require the legacy instance to run for ordinary app development, and never connect runtime code to it.
- Development may use Docker Compose for databases if convenient, but Docker is **not** a mandatory Windows production dependency.
- Do not include real database backups in Git, build artifacts, test fixtures, or CI.
- Provide a reproducible `README.md` with bootstrap, environment variables, migrations, start/test commands, and the local ports used.

### Future Windows pharmacy PC

- Publish ASP.NET Core as a Windows Service, with the frontend built to static assets served by the backend (or a simple local web host).
- Register service startup/recovery and store configuration/secrets securely.
- PostgreSQL runs locally alongside the existing SQL Server **if real hardware/usage testing shows acceptable impact**.
- Test on the actual pharmacy PC (8 GB RAM, SSD) before production deployment; avoid promising performance based solely on RAM size. Record current SQL Server edition, RAM consumption, and available disk space.
- Remote browser access works only when the pharmacy PC and internet are online; no 24/7 availability requirement.
- Package installation/upgrades later with backup, migration safety, startup checks, logs, and documented rollback conditions. Do not build a complex installer as part of initial scaffolding unless separately requested.

---

## 10. Implementation Sequence — No Feature Creep

1. **Repository bootstrap:** proper `.gitignore`, .NET solution + one API project, React/Vite app, README, this document. Baseline build/test/lint tooling.
2. **Database foundation and legacy analysis:** PostgreSQL DbContext/provider/configuration, safe forward migrations, isolated read-only legacy analysis, and no blind legacy schema mirroring.
3. **Common minimum:** centralized exceptions/validation/logging/pagination conventions; security foundation sufficient for the first approved endpoint.
4. **System Settings:** implement only the approved settings/profile contract and its audit requirements.
5. **Users, Roles, and Permissions:** approve the identity/security contract before implementing authentication workflows.
6. **Employees:** implement essential employee identity and lifecycle, with optional employee-to-user linkage.
7. **Additional pharmacy modules:** Products, Inventory, Sales, Purchases, Reports, LegacyImport, and other workflows require a task-specific approved scope. Reports & Analytics is implemented only for formulas and permissions documented in its metric dictionary.
8. **Quality gates:** unit + PostgreSQL integration + frontend test + a basic E2E smoke test for each approved vertical slice.

**Do not pre-create all module entities, controllers, DTOs, database tables, or frontend pages.** The long-term names in the tree are future module boundaries, not a request to implement them now.

---

## 11. Definition of Done / Agent Acceptance Checklist

An implementation claiming the foundation is complete must provide verifiable evidence:

- [ ] Single ASP.NET Core runtime project with `Modules`, `Infrastructure`, `Common`, short `Program.cs`.
- [ ] Module DI extension is demonstrated in an implemented slice; no service registration sprawl.
- [ ] One EF Core PostgreSQL `DbContext`, entity model in owning module, Fluent configuration/migration centrally managed.
- [ ] Frontend is genuinely module-based: route, page, components, hook, service, types under the module; shared API/layout/UI in Common/App.
- [ ] Backend and frontend compile/build; lint/format/type checking pass.
- [ ] Tests cover actual database access and module API; documented commands and results.
- [ ] Shared API errors, validation, authentication/authorization baseline and pagination are exercised by appropriate tests.
- [ ] No code imports private module implementation from another module; automated boundary checks when practical.
- [ ] No credentials, `.bak`, real pharmacy data, `.env` secrets, or production connection strings in the repository.
- [ ] A real user-visible end-to-end happy-path is verified once its business feature has been approved.
- [ ] Local development setup and deployment direction are documented, with any known limitations explicitly stated.
- [ ] Report changed files, migrations, command/test results and unresolved blockers; do not claim end-to-end completion on a build alone.

---

## 12. Non-negotiable Do / Don't

**DO**

- Keep modules cohesive and discoverable.
- Use DI entry points per implemented module.
- Keep EF Core infrastructure central, entities module-owned.
- Keep controllers thin, services focused, data access explicit.
- Use real reusable Common primitives rather than duplicating code.
- Require a clear reason for each abstraction and dependency.
- Protect the legacy production database and sensitive pharmacy data.
- Preserve simple deployment on one Windows PC and future cloud portability.

**DON'T**

- Create separate `Domain`, `Application`, `Infrastructure` `.csproj` files for every module.
- Introduce microservices, event brokers, Redis, generic repositories, mediator pipelines or a distributed data architecture by default.
- Build an entire pharmacy schema from guessed requirements or blindly copy legacy SQL Server tables into PostgreSQL.
- Place module-specific business logic into `Common` or `Program.cs`.
- Create two sources of truth for the same business entity without a migration/synchronization contract.
- Treat a `.bak` file as directly importable to PostgreSQL or promise lossless migration without reconciliation.
- Call a project "complete" with empty modules, mock-only results, or tests that do not exercise PostgreSQL.

---

## 13. Decisions That Require User Approval Later

- Exact pharmacy domain schema, business invariants, and report definitions.
- Which legacy source fields map to which new entities; invalid/duplicate data treatment.
- Initial authentication/roles and pharmacy-specific access policies.
- Import strategy: snapshot replacement, incremental sync, or final cutover; conflict rules and reconciliation thresholds.
- Exact Windows packaging/tunneling choice, backup retention, and restore procedure.
- Any extra dependency that significantly changes deployment or architecture.

**Rule for the agent:** follow the approved structure and engineering standards above. If implementation reveals a material trade-off that would change these decisions, document it and request an architectural decision rather than silently redesigning the platform. Ordinary implementation details should be resolved independently.
