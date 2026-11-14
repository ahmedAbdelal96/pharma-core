# PharmaCore Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build and verify a clean PharmaCore full-stack foundation with one PostgreSQL-backed technical module slice.

**Architecture:** One `PharmaCore.Api` ASP.NET Core 10 runtime project uses module-owned behavior and a centralized `Infrastructure/Database` EF Core boundary. A Vite React frontend uses `app/` for composition, `modules/platform/` for the technical slice, and `common/` for reusable transport/UI concerns.

**Tech Stack:** .NET 10, C#, EF Core 10, Npgsql/PostgreSQL, ASP.NET Core ProblemDetails/OpenAPI/health checks, React 19, TypeScript, Vite, Tailwind CSS 4, shadcn-style UI primitives, TanStack Query, React Router, Vitest, Testing Library, Playwright.

**Spec:** `docs/superpowers/specs/2026-11-14-pharmacore-foundation-design.md`

## Global Constraints

- Use the approved architecture contract at `docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`; this assignment explicitly approves the technical `Platform` module as its non-business verification slice.
- Use PharmaCore consistently in namespaces, project names, metadata, and documentation.
- Keep a single backend runtime project; do not add business modules without approved requirements.
- PostgreSQL is the primary database; do not use EF Core InMemory for integration verification.
- Do not connect to or modify the legacy SQL Server database; do not commit `.bak`, credentials, or real pharmacy data.
- Keep controllers thin, services focused, queries async/cancellation-aware, and list contracts bounded/paginated.
- Keep frontend module internals private and shared code in `common/` only when genuinely reusable.
- Do not add Redis, RabbitMQ, microservices, mediator/CQRS, generic repositories, or other infrastructure without a demonstrated need.
- Missing JWT signing configuration is a Development-only anonymous mode; non-Development startup must fail clearly when authentication cannot be configured.
- Use actual shadcn/ui setup and generated primitives, not merely lookalike components.
- OpenAPI output is a required backend acceptance check; Playwright is required when available and otherwise explicitly unverified.

## Review Focus

- Missing/invalid database configuration must fail safely with a clear startup or health signal rather than a raw stack trace; test configuration and health behavior.
- PostgreSQL connectivity must be tested against a real isolated database, not a fake provider; run migration and API tests with a real connection.
- API errors and cancellation must produce stable ProblemDetails/correlation behavior; exercise an invalid request and a failing database path.
- Frontend must show real loading/error/connected states without fake pharmacy data; test query behavior and rendered state transitions.
- Module boundaries must remain visible and enforceable; test/scan imports and keep all route/page/API types under the owning module.

---

### Task 1: Repository and toolchain bootstrap

**Files:**
- Create: `.gitignore`, `README.md`, `AGENTS.md`, `.editorconfig`
- Create: `backend/PharmaCore.slnx`, `backend/src/PharmaCore.Api/PharmaCore.Api.csproj`
- Create: `frontend/package.json`, `frontend/tsconfig*.json`, `frontend/vite.config.ts`, `frontend/index.html`
- Create: `frontend/src/` and `frontend/e2e/` skeletons through the Vite scaffold, then remove demo feature files
- Create: `docs/superpowers/specs/2026-11-14-pharmacore-foundation-design.md` and this plan

**Interfaces:**
- Produces a buildable empty API project and buildable empty React/Vite project for later tasks.

- [ ] **Step 1: Write the failing baseline checks**
  - Add a backend smoke test project with a placeholder test asserting the expected PharmaCore assembly namespace exists.
  - Add a frontend `src/test/setup.ts` and a placeholder test for the app title.
- [ ] **Step 2: Run baseline checks and record expected failure**
  - Run `dotnet test backend/tests/PharmaCore.UnitTests/PharmaCore.UnitTests.csproj` and `npm test -- --run` from `frontend`; confirm the missing scaffold behavior fails for the intended reason.
- [ ] **Step 3: Scaffold the solution and frontend toolchain**
  - Initialize Git, create the .NET solution/API/test projects, scaffold Vite React TypeScript, and add only the approved runtime/test dependencies.
  - Add scripts for `dev`, `build`, `typecheck`, `lint`, `test`, `test:e2e`, and formatting checks.
- [ ] **Step 4: Add repository guidance**
  - Write `README.md` with bootstrap, environment, migration, run, test, and observed verification commands.
  - Write `AGENTS.md` explicitly directing future agents to read the architecture contract and follow module ownership rules.
- [ ] **Step 5: Run bootstrap checks**
  - Run `dotnet build backend/PharmaCore.slnx` and `npm run build` from `frontend`; both must complete successfully before moving on.

### Task 2: Backend shared foundation and database infrastructure

**Files:**
- Create/Modify: `backend/src/PharmaCore.Api/Program.cs`, `appsettings.json`, `appsettings.Development.json`
- Create: `backend/src/PharmaCore.Api/Infrastructure/Database/PharmaCoreDbContext.cs`
- Create: `backend/src/PharmaCore.Api/Infrastructure/Database/Configurations/PlatformInstallationConfiguration.cs`
- Create: `backend/src/PharmaCore.Api/Infrastructure/Database/DependencyInjection.cs`
- Create: `backend/src/PharmaCore.Api/Infrastructure/Database/Migrations/*`
- Create: `backend/src/PharmaCore.Api/Common/Authentication/*`, `Authorization/*`, `Exceptions/*`, `Middleware/*`, `Logging/*`, `Pagination/*`, `Responses/*`, `Validation/*`
- Create: `backend/src/PharmaCore.Api/Extensions/*`

**Interfaces:**
- Produces `PharmaCoreDbContext`, `AddInfrastructure(IConfiguration)`, `AddCommonServices(IConfiguration)`, `UseCommonMiddleware()`, `PageRequest`, `PagedResult<T>`, and centralized ProblemDetails handling.

- [ ] **Step 1: Write failing unit tests for pagination and error primitives**
  - Test page-number/page-size bounds and the calculated skip count.
  - Test that an application validation exception maps to the expected ProblemDetails status/title through the handler.
- [ ] **Step 2: Run the focused unit tests and confirm RED**
  - Run `dotnet test backend/tests/PharmaCore.UnitTests/PharmaCore.UnitTests.csproj --filter FullyQualifiedName~Pagination`; expected failure is missing production types.
- [ ] **Step 3: Implement shared backend primitives**
  - Add bounded pagination contracts and a database-level `ToPagedResultAsync` extension.
  - Add ProblemDetails/IExceptionHandler wiring, correlation middleware, logging setup, auth policy constants/options, and API response conventions.
- [ ] **Step 4: Implement DbContext/provider/health configuration**
  - Configure Npgsql from `ConnectionStrings:PharmaCore`, UTC behavior, EF Core logging-safe defaults, health checks, OpenAPI output, and the Development-only anonymous/production-required JWT rule.
  - Add the `PlatformInstallation` model mapping and first migration with a technical PharmaCore metadata seed only.
- [ ] **Step 5: Run focused tests and build**
  - Run the unit test project and `dotnet build backend/PharmaCore.slnx`; expected result is green.

### Task 3: Database-backed Platform module

**Files:**
- Create: `backend/src/PharmaCore.Api/Modules/Platform/Entities/PlatformInstallation.cs`
- Create: `backend/src/PharmaCore.Api/Modules/Platform/DTOs/PlatformStatusResponse.cs`
- Create: `backend/src/PharmaCore.Api/Modules/Platform/Interfaces/IPlatformService.cs`
- Create: `backend/src/PharmaCore.Api/Modules/Platform/Services/PlatformService.cs`
- Create: `backend/src/PharmaCore.Api/Modules/Platform/Controllers/PlatformController.cs`
- Create: `backend/src/PharmaCore.Api/Modules/Platform/DependencyInjection.cs`
- Modify: `backend/src/PharmaCore.Api/Program.cs`
- Create: `backend/tests/PharmaCore.UnitTests/Platform/PlatformServiceTests.cs`
- Create: `backend/tests/PharmaCore.IntegrationTests/*`

**Interfaces:**
- `GET /api/platform/status` returns `PlatformStatusResponse` with product name, environment, provider, connected state, and UTC timestamp.
- `IPlatformService.GetStatusAsync(CancellationToken)` is the controller-facing service contract.

- [ ] **Step 1: Write the failing Platform service/controller tests**
  - Test the service returns seeded metadata and `DatabaseConnected=true` when PostgreSQL is reachable.
  - Test the HTTP endpoint returns 200 with a stable JSON shape and returns a ProblemDetails response for invalid requests.
- [ ] **Step 2: Run focused tests and confirm RED**
  - Run `dotnet test backend/tests/PharmaCore.UnitTests/PharmaCore.UnitTests.csproj --filter FullyQualifiedName~Platform`; expected failure is missing module implementation.
- [ ] **Step 3: Implement the module**
  - Add the entity, DTO, service, controller, and module DI entry point; use no repository because this single query adds no useful boundary.
  - Keep the controller limited to HTTP mapping and cancellation forwarding.
- [ ] **Step 4: Wire the module and real integration test host**
  - Register `AddPlatformModule()` in `Program.cs`.
  - Configure `WebApplicationFactory` to use `PHARMACORE_TEST_CONNECTION_STRING`; skip only when the variable is absent and report that explicitly.
- [ ] **Step 5: Run focused tests and build**
  - Run unit tests and `dotnet build backend/PharmaCore.slnx`.

### Task 4: Frontend shell, shared transport, and Platform module

**Files:**
- Create: `frontend/src/app/providers/*`, `app/router/*`, `app/layouts/*`, `App.tsx`, `main.tsx`
- Create: `frontend/src/common/api/*`, `common/components/ui/*`, `common/guards/*`, `common/hooks/*`, `common/types/*`, `common/utils/*`
- Create: `frontend/src/modules/platform/pages/PlatformStatusPage.tsx`, `components/*`, `hooks/*`, `services/platform.api.ts`, `types/platform.types.ts`, `routes.tsx`, `index.ts`
- Create: `frontend/src/index.css`, `frontend/eslint.config.js`, `frontend/vitest.config.ts`
- Create: `frontend/src/**/*.test.tsx`

**Interfaces:**
- `platformApi.getStatus(): Promise<PlatformStatusResponse>` calls `/api/platform/status` through the shared typed API client.
- `usePlatformStatus()` owns the TanStack Query key and request state.
- The app route `/platform` renders loading, connected, and error states without seeded pharmacy data.

- [ ] **Step 1: Write failing component/API tests**
  - Test the Platform page renders a loading state, then the real connected status returned by a mocked transport boundary.
  - Test the shared API client turns a non-2xx ProblemDetails response into a typed `ApiError` with correlation ID.
- [ ] **Step 2: Run frontend tests and confirm RED**
  - Run `npm test -- --run`; expected failure is missing components/client behavior.
- [ ] **Step 3: Implement shared app foundations**
  - Add React Router, QueryClientProvider, app shell/navigation, theme tokens, RTL-ready document direction, Tailwind, and actual shadcn/ui Button/Alert/Skeleton primitives generated through the shadcn setup.
  - Add a typed fetch client with base URL from `VITE_API_BASE_URL`, ProblemDetails parsing, and safe error display.
- [ ] **Step 4: Implement the Platform module**
  - Add module-owned types, service, hook, page, route, and tests. Do not add fake business rows, charts, or pharmacy metrics.
- [ ] **Step 5: Run frontend quality checks**
  - Run `npm run typecheck`, `npm run lint`, `npm test -- --run`, and `npm run build`; all must pass.

### Task 5: Real PostgreSQL verification and frontend/backend smoke test

**Files:**
- Create/Modify: `scripts/*`, `.env.example`, `README.md`, `docs/development/*`
- Create: `frontend/e2e/platform-status.spec.ts`, `frontend/playwright.config.ts`

**Interfaces:**
- Development environment supplies a dedicated PostgreSQL database and API/frontend URLs without committing secrets.

- [ ] **Step 1: Prepare an isolated PostgreSQL instance/database**
  - Prefer the local PostgreSQL service or a temporary local cluster; use a database named for PharmaCore integration only.
  - Do not inspect, connect to, or modify any legacy SQL Server backup/database.
- [ ] **Step 2: Apply the migration and run the API**
  - Run `dotnet ef database update --project backend/src/PharmaCore.Api --startup-project backend/src/PharmaCore.Api` with the dedicated connection string.
  - Start the API and verify `/health` and `/api/platform/status` against the real database.
- [ ] **Step 3: Run database-backed integration tests**
  - Run `dotnet test backend/tests/PharmaCore.IntegrationTests/PharmaCore.IntegrationTests.csproj` with `PHARMACORE_TEST_CONNECTION_STRING`; record the actual result.
- [ ] **Step 4: Run the browser smoke test**
  - Start the API and Vite dev server, then run `npm run test:e2e` against `/platform`; verify the connected state, no blank page, no framework overlay, and no relevant console errors.
  - If the Browser plugin is unavailable, use the configured Playwright fallback and record that reason; if Playwright cannot run, record the smoke test as unverified.
- [ ] **Step 5: Run the full quality gate**
  - Run backend restore/build/test, frontend typecheck/lint/test/build, migration verification, and E2E smoke; capture exit codes and counts.

### Task 6: Architecture checks, documentation, and delivery review

**Files:**
- Modify: `README.md`, `AGENTS.md`, `.gitignore`, architecture notes as needed
- Create: `backend/tests/PharmaCore.ArchitectureTests/*` only if the import checks add enforceable value

- [ ] **Step 1: Add a simple module-boundary check**
  - Scan frontend module imports and backend namespaces for forbidden private cross-module references; keep the check simple and documented.
- [ ] **Step 2: Run all tests and quality commands again**
  - Run the complete suite from a clean working tree state and read the full output.
- [ ] **Step 3: Inspect repository safety**
  - Confirm no credentials, `.env` secrets, `.bak`, real pharmacy data, or legacy connection strings are tracked.
- [ ] **Step 4: Perform final self-review against the architecture contract**
  - Verify structure, DI ownership, migration location, API error behavior, frontend ownership, OpenAPI output, authentication startup behavior, and documentation line by line; record any intentional limitations.
- [ ] **Step 5: Commit only after verification**
  - Create a concise Git commit containing the verified foundation. Do not push to any remote.
