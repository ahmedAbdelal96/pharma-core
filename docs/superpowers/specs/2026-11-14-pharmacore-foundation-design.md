# PharmaCore Foundation Design

## Intent

Establish the first maintainable PharmaCore repository foundation for a long-lived pharmacy platform: one ASP.NET Core 10 modular-monolith API, one React/Vite frontend, PostgreSQL as the application database, shared cross-cutting infrastructure, and reproducible quality checks. The foundation must be useful without inventing pharmacy business rules that the approved architecture explicitly leaves undecided.

## Goals

- Initialize the repository, solution, API project, frontend application, documentation, and quality tooling.
- Implement central PostgreSQL/EF Core infrastructure, migrations, health checks, and environment-based configuration.
- Implement genuinely shared API concerns: ProblemDetails error handling, correlation, pagination primitives, structured logging, and authentication/authorization foundations without deciding pharmacy roles or login workflows.
- Demonstrate module-level DI and a real database-backed technical vertical slice through a small `Platform` module.
- Establish a module-based frontend shell with routing, TanStack Query, typed API transport, RTL readiness, loading/error/empty states, and shared UI primitives.
- Verify the API against an isolated PostgreSQL instance and verify that the frontend can communicate with it.

## Non-goals

- No Products, Inventory, Sales, Purchases, Reports, or LegacyImport business workflows.
- No guessed pharmacy schema, migration of legacy SQL Server data, or connection to a live/legacy database.
- No production authentication UX, user/role model, password migration, or final authorization policy matrix.
- No Redis, queues, microservices, mediator/CQRS framework, generic repository, or cloud-specific infrastructure.
- No fake pharmacy data merely to populate a UI.

## Anti-goals

- Do not create empty feature modules or ceremonial controllers.
- Do not expose EF entities directly as API contracts.
- Do not claim PostgreSQL or end-to-end verification without executing it against a real database.
- Do not commit credentials, `.bak` files, real pharmacy data, or environment secrets.

## Constraints

- The approved architecture document at `docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md` is authoritative.
- The official product name is PharmaCore; namespaces, project names, metadata, and documentation use that name.
- Work happens directly in the requested project directory; no worktree is introduced.
- The backend has one runtime project. Domain/entity classes remain in their owning module; EF mappings and migrations remain centralized.
- PostgreSQL is the primary database. EF Core 10/Npgsql is used for ordinary access.
- Every list contract is database-paginated even though this foundation has no business list endpoint yet.
- Arabic RTL is a readiness requirement, not a translated-content requirement.

## Approaches

### A. Technical Platform slice (chosen and approved by this assignment)

Implement a small `Modules/Platform` module that owns a technical installation metadata entity, service, DTO, controller, and DI registration. This is explicitly approved by the present foundation assignment as a technical verification boundary, not as a future pharmacy business module. The API exposes `GET /api/platform/status`, which checks the real PostgreSQL connection and reads the seeded technical metadata row. The frontend renders that status through its module route. This proves composition, EF Core, migrations, module DI, typed API calls, TanStack Query, and rendered error/loading states without pretending that a pharmacy business workflow has been approved.

### B. First business slice (rejected)

Implement Products or Auth login as the representative slice. This would produce a more business-looking demo, but it would require inventing schema, validation, roles, or workflows that the architecture marks as undecided.

### C. Database-free shell (rejected)

Create only health/configuration endpoints and a frontend shell. This reduces implementation work but fails the requirement for a meaningful PostgreSQL migration and database-backed API verification.

## Decisions

- Use `PharmaCoreDbContext` as the official product-named DbContext, despite the architecture example using `PharmacyDbContext`.
- Use a `PlatformInstallation` metadata entity only for foundation verification. It is not pharmacy business data and is not a precedent for future domain modeling.
- Keep `/health` for infrastructure health and `/api/platform/status` for the typed technical slice.
- Use ASP.NET Core ProblemDetails/IExceptionHandler primitives rather than a custom response framework.
- Configure JWT bearer/authentication plumbing only when a signing key is supplied. In Development, the technical endpoints remain explicitly anonymous until the authentication decision is approved; outside Development, a missing signing key fails startup. Leave exact login and roles for a later approved assignment.
- Use Vite + React + TypeScript, React Router, TanStack Query, Tailwind CSS v4, and actual shadcn/ui-generated primitives with no generated demo data.
- Include OpenAPI output in the backend verification. Treat Playwright smoke coverage as required when the runtime is available; otherwise record it as unverified, never as passed.

## Remaining builder work

Create the files and tests described by the implementation plan, run each quality gate, create and apply the initial migration to an isolated PostgreSQL database, record any environment limitation honestly, and update the README/AGENTS.md with the exact commands and observed verification results.
