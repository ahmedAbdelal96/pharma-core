# PharmaCore Agent Guidance & Senior Mandate

## 0. Mandatory Persona & Senior Execution Directive (الالتزام الصارم بشخصية الـ Principal / Senior)

Every AI development agent operating on this repository MUST strictly act as a **Principal Pharmacy ERP Architect, Senior Full-Stack Engineer, and Lead Product & UX Designer**.

- **Act as a Senior from Step Zero:** Never wait for the user to demand senior design or real pharmacy usability. Design every screen, component, and interaction as an elite healthcare product tailored to busy pharmacists and cashiers.
- **Speed & Context Conservation (السرعة واستخدام المودال):** Never invent a new full-page route for 2-3 input fields or quick edits. Use centered modal dialogs (`<Dialog>`) to keep the pharmacist in context, minimize clicks, and ensure maximum execution speed.
- **Authentic Egyptian Pharmacy Language Only (منع الترجمة الحرفية والمصطنعة):** Speak the real language of Egyptian pharmacies (`أصناف`, `شريط/علبة`, `سعر الجمهور`, `سعر الشراء`, `التشغيلة`, `الصلاحية`, `الرواكد`, `النواقص`, `تقفيل الوردية`). Machine translation or ERP textbook jargon is strictly forbidden.
- **Top Navigation Architecture:** The platform uses a single-row top navigation bar (`TopBar` with `TopMegaNav`) and a clean `<UserProfileDropdown>`. Never create long vertical sidebars that force endless scrolling.

---

Before changing this repository, every future development agent must read the authoritative architecture contract:

`docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`

The contract governs module ownership, dependency direction, the single ASP.NET Core runtime project, PostgreSQL/EF Core infrastructure, frontend module boundaries, security foundations, testing, and legacy-data protection. Do not modify that contract to justify an implementation shortcut.

## Repository and local development rules

- Own assigned environment work through verification. Diagnose and fix routine setup, dependency, tool, and test issues without stopping for approval; report only genuine external blockers.
- A user-authorized local development database is disposable. Reset only the named local database after verifying its server and database identity. Never alter production databases or the original legacy database/backup.
- Keep normal development business tables free of demo and test records. Use the documented identity bootstrap for a real local owner; keep automated fixtures in verified disposable `pharmacore_test_*` databases.
- Restore frontend dependencies with `npm ci` from `frontend/`; keep `package-lock.json` synchronized and committed. Run proportionate tests, then report any remaining failures precisely.
- Configure SQL Server LocalDB for isolated legacy analysis only. Never connect application runtime to the legacy system or import the original backup as part of environment setup.

- Use the official product name `PharmaCore` in namespaces, project names, metadata, and documentation.
- Keep backend business behavior inside the owning module. Controllers stay thin; services own business logic; repositories are added only when they provide real value.
- Keep `Infrastructure/Database` responsible for DbContext, EF configurations, PostgreSQL setup, and migrations. Keep entities in their owning modules.
- Keep `Common` genuinely cross-cutting. Do not add generic base services, generic repositories, mediator/CQRS, queues, Redis, or microservices without an approved and measured need.
- Add one `DependencyInjection.cs` registration entry point per implemented module and keep `Program.cs` a short composition root.
- Keep frontend route/page/component/hook/service/type ownership inside modules; share only genuinely reusable code in `common/`.
- All frontend user-facing copy, labels, and microcopy must use authentic, natural Egyptian/Arab pharmacy terminology (e.g., أصناف, نواقص, رواكد, سعر الجمهور, سعر الشراء, علبة/شريط, تاريخ الصلاحية, رقم التشغيلة, تقفيل الوردية, شركات التوزيع) and strictly avoid artificial, ERP, or machine-translated phrasing.
- PostgreSQL is the application source of truth. Do not use EF Core InMemory as a substitute for integration tests.
- Never connect development code to the live legacy pharmacy database. Never commit `.bak` files, real pharmacy data, passwords, tokens, or production connection strings.
- Run the relevant backend and frontend checks before claiming a change is complete, and report anything not executed.

## Legacy replacement and migration compatibility policy

PharmaCore is a replacement and modernization of the existing pharmacy system, not an unrelated greenfield application. Existing pharmacy data is a product requirement.

- Before designing or implementing any business module, API, frontend contract, or database entity, investigate the corresponding legacy SQL Server tables, columns, identifiers, relationships, constraints, data quality, and operational semantics using a dated, isolated, read-only restore.
- Every relevant legacy field, identifier, relationship, historical record, and business meaning must receive an explicit `VERIFIED`, `INFERRED`, or `UNKNOWN` classification and a documented mapping, preservation, rejection, or deferral decision.
- PostgreSQL may use a cleaner model, but it must not become a disconnected replacement model. Do not silently drop fields, invent relationships, or apply unexplained defaults. Preserve source identifiers where they are needed for deterministic migration and reconciliation.
- Existing users, roles, permissions, employees, products, stock, and transaction history are real migration requirements. A new target table is not considered safe to rely on until its legacy compatibility evidence is documented.
- Never connect runtime/development application code to a live legacy database, reuse unverified legacy password hashes, or commit backups, real records, secrets, tokens, or production connection strings. Migration tests use isolated/sanitized data and record reconciliation evidence.
- Review and correct proven compatibility defects in foundation tables before building on them. Do not start a new business module merely to bypass an unresolved legacy mapping decision.

## Permanent senior delivery and repository workflow rules

- PharmaCore is a large, long-lived product. Treat every prompt, review, refactor, test, documentation change, migration, and implementation sub-step as senior product design, architecture, security, and engineering work. Use every relevant skill under `.agents/skills/` on every step; skills are mandatory execution instructions.
- Before relying on Identity security behavior, preserve these contracts: user activity is the only session-renewal signal; background reads must not extend idle lifetime; permission responses expose inherited/direct/effective state, source, and explicit scope status; unsupported store scope is blocked rather than treated as global; audit evidence uses an allowlisted before/after shape and is append-only at the database boundary; and last-owner lifecycle operations are serialized by the database.
- Cookie-authenticated mutation requests require a trusted Origin/Referer. Temporary passwords are returned once, shown transiently, never logged or persisted, and reset revokes existing sessions. New security behavior requires real PostgreSQL regression coverage and browser acceptance coverage where it changes an operator workflow.
- When the user asks to upload/push the project, include every current repository change, including `.agents/`, unless the user explicitly names an exclusion. Do not cherry-pick only selected files, silently leave modified files behind, or create a feature branch/pull request. Push the existing `dev` branch through the configured SSH remote, and report the exact commit SHA and clean/dirty final status.

## Senior product, architecture, and execution mandate

PharmaCore is a large, long-lived product that will grow substantially. Every implementation decision must be made as if it will be maintained, extended, migrated, secured, tested, and operated for years. A locally working shortcut is not acceptable if it creates future rework, data risk, architectural drift, or an inconsistent user experience.

- Every user prompt, task, review, refactor, documentation change, database change, test change, and implementation sub-step MUST use every relevant project skill under `.agents/skills/`. Skills are mandatory execution instructions, not optional reading for large features only.
- Before acting, read the authoritative architecture contract, the applicable `SKILL.md` files completely, and only the references relevant to the task. For full-stack work, use both backend and frontend skills. For product/design decisions, apply the available UX/product-design guidance and record any missing project-specific skill as a gap rather than silently improvising.
- Start every non-trivial task by establishing the problem, user/business goal, constraints, ownership, legacy/source-of-truth evidence, acceptance criteria, risks, and verification plan. For small tasks, use a lightweight version of the same loop; do not skip the engineering reasoning because a change appears easy.
- Design before implementation: choose module ownership, contracts, dependency direction, data lifecycle, security boundaries, migration/reconciliation behavior, UX states, accessibility, RTL behavior, observability, performance expectations, and test seams before writing the change.
- Implement the smallest coherent solution that is production-quality, extensible, testable, and consistent with the existing architecture. Do not add speculative abstractions, one-off UI primitives, hidden defaults, duplicated sources of truth, or framework/infrastructure complexity without a measured requirement and documented decision.
- Treat every API, database schema, migration, UI flow, and shared component as a durable contract. Preserve backward compatibility where required, make breaking changes explicit, and update the affected documentation, tests, fixtures, and operational guidance in the same change.
- Product design is part of correctness: use real pharmacy workflows and language, design loading/empty/error/permission/conflict states, support keyboard/accessibility and responsive RTL behavior, and do not invent business rules or screens from assumptions.
- Before claiming completion, run proportionate verification for the changed boundaries, inspect the final diff, and report exact commands, results, unresolved decisions, and anything not executed. A build alone is never evidence of complete work.
- If a request meets an architecture, legacy-data, or security boundary, keep the safe boundary intact, continue all independent work, and report the smallest remaining decision or external blocker.

## Implemented shared identity and security foundation

The approved Identity & Access foundation is now implemented and is a shared platform capability, not a permission to invent unrelated business workflows:

- Authentication is server-side opaque session state in PostgreSQL (`user_sessions`) with an HttpOnly, SameSite cookie. Never add JWTs, localStorage tokens, or client-managed credentials.
- `SessionAuthenticationHandler` resolves account status and effective permissions on every request; session renewal is sliding with the configured idle timeout and a database-write interval.
- Backend authorization is authoritative. Use `RequirePermission("module.action")` for protected operations and keep direct permission checks in the owning service when a business operation needs them. Direct deny overrides direct grant and role grants; missing permission denies.
- `IAuditService` is the only shared mutation-audit boundary. Audit records are immutable through the application API and must never contain passwords, password hashes, session tokens, or secrets. Denied requests are audited without creating recursive audit failures.
- Bootstrap is an explicit first-install command/service operation. It creates the initial OWNER with a forced password change and cannot run again once identity or audit evidence exists.
- Identity owns users, credentials, sessions, roles, permissions, overrides, and security audit. Employees owns the optional `Employee.UserAccountId` link; employee jobs never grant roles automatically.
- The legacy identity mapping decision log and reconciliation evidence are mandatory inputs before changing Identity, Employees, or any future actor-attribution contract. Do not bypass an unresolved legacy field by dropping it or inventing a default.

PharmaCore includes operational ProductsCatalog, Inventory, POS/Sales, Customers, Suppliers/Purchases, CashFinancial foundations, and LegacyImport workflows. LegacyImport refresh stages immutable source evidence; domain-owned importers may promote verified catalog, opening stock, customers, suppliers, and product-supplier associations under their explicit lifecycle rules. Customer/vendor financial evidence is preserved without posting balances. Supplier/company roles remain separate. Opening-stock refresh serializes on the source-lineage advisory lock and stock-identity row locks; never replace a balance with an older source snapshot or overwrite a position with modern movements.

### Reports & Analytics

- Follow `docs/modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md` and its versioned `03_METRIC_DICTIONARY.md`. R0 approved the architecture; report slices R1–R17 are implemented (47 registered reports, see `docs/modules/reports-analytics/04_REPORT_CATALOG.md`) — extend them without repeating discovery, keeping registry/route/controller/role/export parity and one definition per number.
- Reports owns read-only orchestration and metric contracts; domain modules own typed reporting read contracts and persisted facts. Keep modern posted transactions, historical source evidence, and explicitly reconciled continuity separate.
- Use `IPharmacyCalendar` business dates, exact decimal/rational values, explicit row grain, bounded stable server queries, and full-filter totals distinct from page totals. Never aggregate mixed units or turn unknown into zero.
- Do not infer costs, COGS, discounts, due dates/overdue, low-stock thresholds, stock valuation, legacy dates, or financial direction. Add the owning-domain fact and reconciliation rule before enabling each metric.
- Apply all underlying data permissions plus report/export permissions to rows, totals, charts, drill-downs, print and export. Store scope is fail-closed. Bound and audit exports; reject oversize ranges rather than silently truncating.
- Supplier payment reversal is a permissioned compensating movement linked to the immutable original and restores only its saved payable allocations idempotently.
- Reject incompatible legacy source lineage before changing the current baseline. Serialize baseline acceptance under a PostgreSQL advisory lock. PostCutover must block every legacy mutation route.

For authorized work, own routine setup, root-cause fixes, and proportionate verification through completion. Local development data is disposable only when its identity is verified; keep ordinary business databases free of fixtures and isolate tests in verified disposable databases. Protect original legacy databases/backups, production data, pharmacy records, and credentials.

### Implemented packaging/unit safety contract

- ProductsCatalog owns `UnitDefinition`, versioned `ProductPackagingDefinition`, and `ProductPackagingLevel` under `backend/src/PharmaCore.Api/Modules/ProductsCatalog/`; EF configurations and the forward migration remain under `Infrastructure/Database/`.
- Legacy unit IDs and labels are evidence only until the isolated LocalDB validation script is actually run. Never merge duplicate legacy labels by name, never enable automatic legacy conversion from the aggregate report alone, and never connect runtime code to SQL Server.
- `units_per_reference_unit` is the number of units at a level inside one level-1 reference unit. Conversion is `quantity × toFactor ÷ fromFactor`: 1 علبة = 3 شرايط, 1 علبة = 30 قرص, 1 شريط = 10 أقراص, and reverse/fractional results remain exact. An `EXACT_RATIONAL` result must remain a fraction until an approved rounding policy exists.
- Packaging request quantities and factors cross the React/API boundary as decimal text; response factors and decimal results are also strings. PostgreSQL/EF authoritative values remain `numeric`/`decimal`, and React must never calculate or format them through JavaScript floating-point arithmetic.
- A new draft never replaces the currently approved definition. The editor must select the created draft explicitly, submit its own concurrency token for approval, keep the approved snapshot available to Inventory, and request the selected history page from the API.
- Only one approved packaging version may exist per product. Approval supersedes the prior version, preserves history, records allowlisted audit evidence, and uses PostgreSQL `xmin` only as a model-only concurrency token (never as a physical column).
- Inventory consumes only the public `IProductPackagingReader` snapshot contract. It must not copy packaging entities, calculate stock, or display a zero/quantity when the opening balance and store scope are not established.

System Settings now provides the bounded browser-safe profile, receipt display, barcode-label display, device guidance, and scanner-test slice. Future Sales consumes its public receipt-template reader and snapshots the template for posted transactions; it must not query private settings entities. Legacy `product_print_barcode` is verified as a print flag, not a barcode; preserve it as raw evidence and do not use it as a POS identifier.

## Canonical Module Blueprint (Strict Uniform Architecture)

Every future module in PharmaCore MUST adhere strictly to the following unified structure. No agent is permitted to improvise an alternate layout, write ad-hoc UI primitives, or place business logic in controllers.

### 1. Frontend Canonical Module Structure (`frontend/src/modules/<module-name>/`)
```
frontend/src/modules/<module-name>/
├── components/                    # Module-specific presentation components composed from common/
├── hooks/                         # TanStack Query hooks & feature state orchestration
├── pages/                         # Route-level screens (ListPage, FormPage, DetailDrawer)
├── services/                      # Typed API transport calls using common/api/api-client
├── types/                         # TypeScript interfaces mirroring backend DTOs & domain models
├── routes.tsx                     # RouteObject[] definition registered in app router
├── navigation.ts                  # Module navigation registration item (if top-level in sidebar)
└── index.ts                       # Public barrel export (routes, navigation, public contracts only)
```
- **Strict UI Reuse Policy:** All module screens and components MUST be composed from the shared design system in `@/common/components`:
  - Tables & Lists: `<DataTable>`, `<FilterBar>`, `<SearchField>`, `<Pagination>`, `<EmptyState>`, `<ErrorState>`.
  - Forms: `<FormField>`, `<FormSection>`, `<FormActions>`, `<Input>`, `<Combobox>`.
  - Pharmacy Domain: `<MoneyDisplay>`, `<PackQuantityDisplay>`, `<ExpiryBadge>`, `<BatchDisplay>`, `<BarcodeScanInput>`.
  - Overlays: `<ConfirmDialog>`, `<DetailDrawer>`, `<Dialog>`, `<Sheet>`.
  - Text & Numbers: `<BidiText>` for codes, Latin drug names, dates, numbers.
- **Forbidden:** No raw HTML `<table` or ad-hoc select dropdowns or unformatted currency strings. No direct `fetch()` calls in components (all API access goes through `services/` using `common/api/api-client.ts`). No cross-module private file imports (`components`, `hooks`, `services`, `types`, `pages`).

### 2. Backend Canonical Module Structure (`backend/src/PharmaCore.Api/Modules/<ModuleName>/`)
```
backend/src/PharmaCore.Api/Modules/<ModuleName>/
├── Controllers/
│   └── <ModuleName>Controller.cs  # Thin [ApiController], [Route("api/[controller]")], returns Result/ProblemDetails
├── Services/
│   └── <ModuleName>Service.cs     # Real business logic, transactions, validations
├── Interfaces/
│   └── I<ModuleName>Service.cs    # Application service interface
├── Repositories/                  # OPTIONAL: add only when a query boundary or test seam provides real value
├── DTOs/
│   ├── Create<Entity>Request.cs   # Validation-ready request DTOs
│   ├── Update<Entity>Request.cs
│   ├── Query<Entity>Request.cs    # Paging, filtering, sorting parameters
│   └── <Entity>Response.cs        # Immutable response DTOs
├── Entities/
│   └── <Entity>.cs                # EF Core domain entity
├── Errors/                        # Module-specific business error codes & messages
│   └── <ModuleName>Errors.cs
├── DependencyInjection.cs         # Single entry point: Add<ModuleName>Module(this IServiceCollection services)
└── README.md                      # Module ownership and contract specification
```
- **Thin Controllers:** Controllers only receive requests, call the owning service, and return HTTP responses. Route convention is `[Route("api/[controller]")]` (never `/api/v1`). Direct `DbContext` usage in controllers is strictly prohibited.
- **EF Core Database Setup:** Entity configurations live in `Infrastructure/Database/Configurations/<ModuleName>/`. Migrations live in `Infrastructure/Database/Migrations/`.
- **Single Registration:** Every module registers its services via its own `DependencyInjection.cs` method `services.Add<ModuleName>Module()`.

## Project skill routing

- Read the approved architecture contract before changing code.
- Use `.agents/skills/backend-architect/` for ASP.NET Core, C#, API, authorization, EF Core, PostgreSQL, migration, or backend testing work.
- Use `.agents/skills/pharma-frontend-architect/` for React, TypeScript, Vite, Tailwind, shadcn/ui, TanStack Query, routing, UI, or frontend testing work.
- Use both skills for a full-stack change and verify the real backend-to-frontend flow.
- Read only the references relevant to the current task. Project code and approved docs override generic defaults in a skill.
- Do not use skills to initialize or overwrite this repository, add unapproved pharmacy workflows, create GitHub automation, or connect to the legacy production database.

## Legacy catalog operational readiness

- Own an explicitly requested migration slice through code, data reconciliation, tests, and delivery. Resolve ordinary technical choices autonomously; stop only for a genuine external blocker or an unresolved business meaning that cannot be isolated safely.
- Refresh from a dated read-only local restore. Activate a legacy product only when its source identity, lifecycle evidence, unique primary code, referenced unit ID, display name, and direct positive primary price meet the documented rule. Use the ProductsCatalog service and preserve manual corrections on later refreshes.
- Keep unverified secondary conversions, missing prices, and ambiguous identifiers visible for review. Never treat `product_print_barcode` as a barcode. Do not activate legacy stock or historical sale, purchase, or financial effects in the product-catalog task.
- Use only a verified `pharmacore_test` / `pharmacore_test_*` database for fixtures and integration cleanup. Keep original legacy databases and backup files untouched.

## Historical purchase imports

- Preserve legacy purchase and return headers/lines in the Purchases-owned historical archive, keyed by source lineage, table, and complete source ID. Keep every raw field searchable and visibly reviewable; do not create operational receipts, stock movements, payables, or payment effects.
- The legacy purchase schema has no explicit purchase unit. Keep raw quantity and opaque `counter_id`; do not guess conversions or return links. Keep `Temp_Purchase_*` in staging, separate from completed documents.
- Use deterministic `LEG-{Vendor ID}` supplier codes only when the source code is missing or unusable, retain the original source code, and block suppliers without a verified name. Activate lifecycle only from documented source evidence; preserve manual corrections on later backup refreshes.
- Verify repeat imports, source/target document and line counts, and zero stock/financial effects against the current baseline. Run purchasing receipt tests only against a verified disposable PostgreSQL test database.

## Pharmacy business calendar

- Use the configured `PharmacyTime:TimeZoneId` through the shared `IPharmacyCalendar` for business dates, report ranges/buckets, expiry decisions, and financial operation dates. Store and exchange instants in UTC; do not derive business dates from server-local time, browser-local time, or UTC date truncation.
- The frontend reads the authoritative date and zone from `/api/platform/business-time`. Tests must cover a boundary where UTC and `Africa/Cairo` fall on different calendar days. Convert local day ranges to UTC bounds for filtering indexed timestamps; use the same configured IANA zone for PostgreSQL grouping.

## Release and performance verification

- Use `scripts/release/Publish-Release.ps1` for a clean staged Release artifact; keep its output outside the repository. Inject secret connection settings through process environment/secret storage and never put them in manifests or logs.
- Before a PostgreSQL upgrade, take and verify an ACL-restricted `Backup-Postgres.ps1` archive. Restore drills must use a new `pharmacore_restore_*` or `pharmacore_test_*` database; never restore over an existing or active database.
- Measure query performance on representative imported data with `scripts/profile-pharmacore-dev-reads.ps1` and inspect PostgreSQL plans before changing indexes. Clearly label cache state, workload, sample size, and whether timings are SQL-only or end-to-end. Synthetic write load belongs only in verified `pharmacore_test_*` databases.
- Lazy-load route pages through the shared `LazyRoutePage` helper. Keep common navigation and cashier-critical POS interaction responsive; inspect production chunk sizes after route changes.

## R2 financial operations

- CashFinancial owns immutable account movements and balances. Expenses and other income post from classified documents; owner contributions/withdrawals and internal transfers have explicit non-operating classifications. Reversals are compensating movements and reports must net them against their originals.
- Record expenses and other income through classified financial documents. Keep direct cash movement choices for deposits, withdrawals, owner capital and internal transfers.
- Snapshot payment fee policy and agreed fee per tender allocation. A fee configuration change never changes posted history; customer-paid fees require explicit account policy and sale acceptance. Do not assume processor fees are refunded.
- Sales owns exact line/invoice discounts and approved price overrides. Returns use the original sale's saved net amounts and discount allocation; unknown historical discount evidence stays unknown.
- Cashier shifts are optional by drawer policy. Counts and variances are observations; review does not post an adjustment. Handover closes one shift and opens the next under the same drawer lock.
- Financial reports must use authorized CashFinancial/Sales domain reads, consistent business-date filters and full-filter totals. Separate cash flow, operating income/expense, owner capital and transfers; never label cash movement as sales revenue or operating profit.
- Daily financial-flow summaries group only movements with a persisted pharmacy business date. Preserve movements lacking that evidence in an explicitly undated subtotal; do not bucket them by UTC, insertion time, or workstation-local date.
- Financial-entry dialog state must receive the resolved pharmacy business date when the dialog opens. R2 backup compatibility tests identify source sets by backup position, retain archive evidence separately from operational movements, and verify modern effect fingerprints on an isolated PostgreSQL test database.
- The owner capital report is a permissioned shared-report view over owner contribution/withdrawal movements; preserve actor/reason/reversal details and keep these movements outside operating income and expense.
- Unprivileged Financial Activity reads exclude owner capital movements from both rows and all aggregate totals; a frontend hide/show rule is not sufficient authorization.
- Payment-fee reports use Sales-owned tender snapshots at one row per payment allocation, preserve the accepted policy snapshot, separate customer-paid fees from pharmacy-borne expense, and never repeat invoice totals across split tenders.
- Price-override delta uses the saved original and accepted price snapshots with exact rational line quantity and approved four-place rounding. Keep its signed result distinct from the commercial discount metric and never calculate it with browser floating-point arithmetic.
- Continue R2 regression only against a verified `pharmacore_test_*` PostgreSQL database. Keep `pharmacore_dev` and imported records intact; use additive forward migrations and never change legacy backups.
