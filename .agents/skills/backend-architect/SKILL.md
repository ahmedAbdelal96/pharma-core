---
name: backend-architect
description: Use when building, changing, reviewing, or debugging PharmaCore ASP.NET Core 10 backend, API, authorization, EF Core, PostgreSQL, migration, module, or backend test work.
---

# PharmaCore Backend Architect

Guide backend work inside the existing PharmaCore modular monolith. This skill is project-specific: it does not initialize, replace, or redesign the application.

## Authority and discovery

Apply decisions in this order:

1. The user's current request.
2. `AGENTS.md` and `docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`.
3. The actual code, configuration, migrations, tests, and `README.md`.
4. This skill and only the references relevant to the task.

Before non-trivial work, inspect the relevant module, `Program.cs`, `Common/`, `Infrastructure/Database/`, tests, and the verification record. Do not create `.backend/profile.md`; this repository uses its existing docs and code as the source of truth. Do not ask about choices the repository already answers.

## Senior execution standard (mandatory for every prompt)

PharmaCore is a large system with a long product lifetime. Apply this skill to every backend-related prompt and sub-step, including small fixes, reviews, documentation, migrations, tests, and refactors. Do not treat the skill as optional because the code change is short.

- Read this complete `SKILL.md`, the authoritative architecture contract, and the relevant references before acting. For a full-stack task, coordinate with the frontend skill; for product/UX decisions, apply the available product-design guidance instead of inventing a backend contract in isolation.
- Establish the business goal, legacy/source evidence, module ownership, API/data contract, security implications, operational risks, acceptance criteria, and verification plan before implementation. Use a short written plan or decision note when the change is non-trivial or materially affects architecture, data, security, performance, or compatibility.
- Design for the durable system: explicit boundaries, stable contracts, safe migrations, source identifiers, deterministic reconciliation, observability, testability, performance, and future extension. Never hide uncertainty behind defaults, nullable shortcuts, copied legacy hashes, or an unowned shared abstraction.
- Keep controllers thin and module behavior cohesive. Prefer the smallest complete implementation that fits existing conventions; do not introduce CQRS, MediatR, generic repositories, queues, caches, microservices, or extra projects without measured need and an approved decision.
- Verify the real boundary affected by the change: PostgreSQL integration for database behavior, authorization/security tests for access behavior, API contract tests for endpoints, and build/format/architecture/audit checks for structural changes. Inspect the final diff before claiming completion and report exact results and unresolved decisions.
- Resolve routine implementation choices independently. Preserve real/production data and escalate only a genuine external blocker or an irreversible action that the user has not authorized.
- Treat local development databases as disposable only when the user or task explicitly authorizes reset. Keep test fixtures in clearly named disposable test databases and keep normal business tables free of demo data.
- For CashFinancial, keep EGP amounts as exact decimal text at the API boundary and PostgreSQL `numeric(20,4)` in storage; reject unsupported precision rather than round. Post immutable movements with idempotency and an actor/reason, correct with compensating movements, and never promote ambiguous LegacyImport evidence to a live balance. Run PostgreSQL behavior tests only against a verified `pharmacore_test_*` database.
- Financial activity's daily flow is grouped server-side by the persisted pharmacy `BusinessDate` using the same movement/account/store/type/search filters. Keep null business dates in a separate undated count and inflow/outflow subtotal instead of fabricating a date from UTC or creation time.
- The owner capital report is a permissioned view over authoritative owner contribution/withdrawal movements. Filter both classifications together without reclassifying them as operating revenue or expenses; retain actor, account, reason, and reversal evidence.
- Unprivileged financial activity queries must filter owner contribution/withdrawal rows before aggregation, pagination, search, export, or daily totals. Masking the two summary fields after a broader query is insufficient.
- Payment-fee reporting reads immutable Sales tender-allocation snapshots at payment-allocation grain. Report saved total/customer/pharmacy fee amounts and override evidence under finance and fee-management permissions; do not derive past fees from current policy or duplicate invoice values on split tenders.
- Sales price-override delta is signed and computed from the original and accepted unit price snapshots multiplied by the exact rational line quantity, then rounded once to the approved four-place money precision. It is a price comparison, not the recorded discount total; preserve override reason and actor evidence.

## Fixed PharmaCore architecture

- ASP.NET Core 10 / C# in one runtime project: `backend/src/PharmaCore.Api/`.
- Modular monolith. Controllers, services, DTOs, entities, interfaces, and module DI live under `Modules/<Feature>/`.
- `Program.cs` is a short composition root. Each implemented module exposes one `DependencyInjection.cs` entry point.
- `Common/` contains only cross-cutting code. It must not depend on a business module.
- `Infrastructure/Database/` owns the single `PharmaCoreDbContext`, Npgsql registration, EF configurations, migrations, and design-time factory.
- PostgreSQL is the runtime application source of truth for new records, but the legacy SQL Server system is a mandatory product-requirements and compatibility source before designing any corresponding module or entity. Use only a dated, isolated, read-only restore for investigation; never connect application runtime code to it.
- Before relying on a target table, document the legacy field, identifier, relationship, history, data-quality, and operational-semantic mapping as VERIFIED, INFERRED, or UNKNOWN. Cleaner PostgreSQL structure is allowed, but silent drops, unexplained defaults, invented relationships, unverified password reuse, and disconnected replacement models are forbidden.
- Current implemented slice includes Platform, Identity & Access, Employees, ProductsCatalog, and the approved Inventory foundation. Inventory modern synthetic posting is allowed only under the explicit contracts below; legacy import, legacy replay, and unresolved source semantics remain blocked until mapping evidence and owner decisions are recorded.

### Layer responsibilities

- Controller: HTTP binding, DTOs, policy metadata, status codes, cancellation-token forwarding, and response mapping. No queries or business rules.
- Service: business/application rules and orchestration. It may use `PharmaCoreDbContext` directly when a repository adds no value; do not create repositories or interfaces ceremonially.
- Repository: add only for a useful query boundary, reuse, or test seam. Never add a generic repository.
- Entity: module-owned persistence model, never a public HTTP response.
- DTO: explicit API contract; never expose EF entities directly.

### Canonical Backend Module Structure (Mandatory Blueprint)

Every backend module inside `backend/src/PharmaCore.Api/Modules/<ModuleName>/` must strictly follow this folder structure:

```
Modules/<ModuleName>/
├── Controllers/
│   └── <ModuleName>Controller.cs  # Thin controller, [ApiController], [Route("api/[controller]")]
├── Services/
│   └── <ModuleName>Service.cs     # Business logic & orchestration
├── Interfaces/
│   ├── I<ModuleName>Service.cs    # Application service interface
│   └── I<ModuleName>Repository.cs # If repository is needed (optional)
├── Repositories/                  # Optional: only when providing measurable query encapsulation
│   └── <ModuleName>Repository.cs
├── DTOs/
│   ├── Create<Entity>Request.cs   # Request contracts with validation
│   ├── Update<Entity>Request.cs
│   ├── Query<Entity>Request.cs    # Paging / filtering parameters
│   └── <Entity>Response.cs        # Immutable response DTOs
├── Entities/
│   └── <Entity>.cs                # Domain EF Core entity
├── Errors/                        # Module error constants / results
│   └── <ModuleName>Errors.cs
├── DependencyInjection.cs         # Single registration method: Add<ModuleName>Module(this IServiceCollection services)
└── README.md                      # Module contract and responsibilities
```

## Contracts that already exist

- Routes use the existing `/api/<module>` convention; do not add `/api/v1`, response envelopes, or new headers unless the user approves a contract change.
- Successful responses are the direct DTO/object shape currently used by the API. `PagedResult<T>` is the approved shape for paginated lists; use `PageRequest` and its existing bounds/behavior rather than silently inventing a different contract.
- Errors use ASP.NET Core `ProblemDetails`/`ValidationProblemDetails`. The shared handler returns a generic 500, safe 503 responses for known unavailable application state, and a `traceId` extension. Validation may include the existing `errors` extension.
- `CorrelationIdMiddleware` owns `X-Correlation-ID`; preserve it in responses and frontend error handling. Do not rename it to `X-Request-Id` without an approved contract migration.
- `GET /health` is intentionally operational and low-information. Detailed platform/database status is protected outside Development by `AuthPolicies.ProtectedApi`.
- Development may allow the technical Platform status policy anonymously. Identity APIs use the server-side session cookie in every environment; do not restore JWT authentication or add client-side token storage.
- Protected module operations use `RequirePermission` and the effective-permission resolver. A missing permission denies; direct DENY overrides direct GRANT and role grants. Keep the `legacy.cutover.authorize` run-bound approval artifact outside normal role/permission assignment.
- Passwords use the official ASP.NET Core `PasswordHasher<UserAccount>`. Temporary credentials force a change; never import or verify an untrusted legacy password hash.
- `IAuditService` is the shared mutation-audit boundary. It records allowlisted actor/context/event data and structured before/after evidence in the owning transaction; denied/failed requests are separate results; it never stores credentials, hashes, session tokens, or secrets. The PostgreSQL append-only trigger is part of the security contract.
- Session authentication uses an opaque HttpOnly cookie. Only requests marked `X-PharmaCore-Activity: user` qualify for the renewal write; background reads must not refresh `LastSeenAtUtc` or extend the idle expiry. Use `IClock` in tests and keep the cookie expiry aligned with the server-side session expiry.
- For module query flows, classify only a genuine user action (submitted search/filter, explicit row/detail navigation, or a user-triggered retry) as `user`; initial loads, cache refetches, invalidation refetches, and background reads stay `background`. Do not add timers, heartbeats, polling, or blanket `user` defaults to keep sessions alive. Document and test the policy at the API-client/module boundary.
- Canonical permission editor state is `INHERIT`, `GRANT`, `DENY`, effective state, source (`ROLE`, `DIRECT`, `DEFAULT`, or `SCOPE_BLOCKED`), and scope status. A store-scoped request is fail-closed and explicitly blocked until an approved user/store assignment model exists; never interpret it as an implicit all-store grant.
- Last-owner disable/remove-role operations require a database transaction plus an advisory lock. A conflict must preserve at least one active owner. Password reset revokes sessions and returns a temporary secret only through the immediate response.
- Cookie-authenticated mutations require a trusted configured Origin/Referer. Keep the CSRF/origin boundary in middleware and cover accepted, rejected, and missing-origin cases.

## Database and data rules

- Keep module entities under their owning module; keep Fluent mappings and migrations under `Infrastructure/Database/`.
- Use EF Core 10 + Npgsql and cancellation-aware async queries. Query lists in the database, order before `Skip`/`Take`, project only needed fields, and avoid N+1 queries.
- Use `decimal` for money and explicit precision when financial entities are approved. Use UTC instants and preserve pharmacy month/year expiry semantics when the domain is specified.
- Enforce integrity with database constraints, unique indexes, transactions, optimistic concurrency, and idempotency where the approved workflow requires them. Do not add tenant columns, RLS, multi-branch accounting, SaaS infrastructure, queues, or caches speculatively.
- Migrations are forward-only and reviewed. Never rewrite an applied migration or use destructive schema shortcuts. Use the design-time connection environment described in the README.
- Integration tests must use an isolated real PostgreSQL database. EF Core InMemory is not an accepted substitute.

## Risk-based workflow

- Small fix: inspect the affected path, make the narrow change, run focused verification.
- Feature/module: confirm the approved contract, design data ownership and edge cases, implement end-to-end, and run backend plus relevant frontend verification.
- Security, authorization, financial, concurrency, or migration work: write a short decision note when the trade-off is non-obvious, add a regression test first, and verify against real PostgreSQL where data is involved.
- Migration compatibility work: review the legacy equivalent before changing an entity, preserve source identifiers where reconciliation needs them, and record unresolved business decisions instead of guessing.
- For Employees work, keep employment lifecycle separate from Identity account status, preserve ambiguous legacy active/deleted flags as source evidence, use `employee_jobs` only with verified source identifiers, and call the Identity public lifecycle contract for linked-account suspension/session revocation. Do not seed unverified job names or migrate legacy credentials.
- Before delivery, review `git status --short` and the complete diff, stage all safe assignment changes (including `.agents/` and documentation), and push them to `origin/dev` over SSH. Leave only explicitly forbidden secrets/local configuration uncommitted and report them.

For every change, use test-first regression coverage when behavior changes. Preserve unrelated local work and do not run project initialization or overwrite commands.

## Verification commands

Run only the checks relevant to the change, and report each as `PASSED`, `FAILED`, or `NOT RUN` with the environment:

```powershell
    dotnet build backend/src/PharmaCore.Api/PharmaCore.Api.csproj --no-restore
    dotnet test backend/tests/PharmaCore.UnitTests/PharmaCore.UnitTests.csproj --no-restore
    dotnet test backend/tests/PharmaCore.IntegrationTests/PharmaCore.IntegrationTests.csproj --no-restore
& .\scripts\check-architecture.ps1
& .\scripts\test-architecture.ps1
```

For database work, set `PHARMACORE_TEST_CONNECTION_STRING` to a dedicated UTF-8 PostgreSQL database and run the integration tests. Apply migrations with `PHARMACORE_MIGRATION_CONNECTION_STRING`; never use a production or legacy connection. Identity changes must include bootstrap, forced-password-change, permission precedence, revocation/replay, and audit assertions against real PostgreSQL. Run `python .agents/skills/backend-architect/scripts/audit_backend.py . --changed` when backend files change and review its findings rather than treating heuristics as proof.

## Reusable System Settings contracts

The implemented browser-safe System Settings slice owns `pharmacy_profiles`, `receipt_print_configs`, and `barcode_label_configs`. It exposes `IPharmacyIdentityReader` and `IReceiptTemplateReader` as narrow in-process contracts for future modules. Receipt snapshots are the responsibility of Sales when that module is approved; no module may query System Settings private entities directly. The module uses `IAuditService`, canonical `settings.*` permissions, and provider-backed `xmin` concurrency. Real PostgreSQL integration covers migration application, validation, authorization, audit behavior, stale-token conflicts, preservation, and absence of a physical `xmin` column. Legacy `co_inf` print/barcode/operational flags remain evidence only until separately verified.

## Reusable Products & Catalog contracts

The implemented ProductsCatalog operational slice owns product identity, Arabic/English names, candidate scientific-name text, source identity `(legacy_source_system, legacy_source_table, legacy_source_id)`, candidate identifiers, exact identifier resolution, duplicate review candidates, lifecycle, versioned packaging/unit definitions, and mutation audit evidence. It does not own stock, prices, expiry, batch, supplier, company, or transaction snapshots.

- Preserve identifier raw values and leading zeroes. Normalize only for exact lookup and keep normalized values non-unique so `NO_MATCH`, `SINGLE_MATCH`, and `AMBIGUOUS_MATCHES` remain explicit outcomes; never auto-select an ambiguous product.
- Preserve legacy flags, unit-like values, and numeric references as evidence only. Expose migration evidence only to an authorized `legacy.staging.view` or `products.import` operator; do not map evidence to lifecycle, stock, pricing, or conversion behavior.
- The source tuple is deterministic and unique only when all three values are present. Do not introduce global product-code uniqueness or infer company/vendor semantics.
- Product row optimistic concurrency uses PostgreSQL provider `xmin` as a model-only shadow property. Never create a physical `xmin` column in a migration; add a real PostgreSQL assertion that the target table has no such column.
- Replacement of identifier rows must use explicit `DbSet<ProductIdentifier>` state changes so an old tracked identifier is not accidentally marked `Modified`. Cover this path with real PostgreSQL tests.
- Product mutation audit evidence is allowlisted and append-only through `IAuditService`; do not serialize passwords, tokens, raw secrets, or unbounded legacy payloads.
- Packaging is an explicit ProductsCatalog boundary: `UnitDefinition` is a source-aware dictionary row, while `ProductPackagingDefinition` and `ProductPackagingLevel` are versioned per-product evidence-backed levels. Do not infer a unit from its Arabic label, do not use an unapproved version for posting, and do not overwrite a previous approved definition.
- Conversion factors use `decimal` plus exact rational fallback (`EXACT_RATIONAL`) and never silently round. Preserve source unit/factor snapshots in future transaction owners; Inventory reads the narrow `IProductPackagingReader` contract and never imports ProductsCatalog entities.
- The factor invariant is `units_per_reference_unit = units at this level per one level-1 unit`; therefore conversion is `quantity × toFactor ÷ fromFactor`. Regression examples must independently prove box/strip/tablet (`1→3`, `1→30`, `3→30`, and reverses), same-level identity, fractions, non-divisible factors, zero/invalid input, and large valid decimal text.
- Decimal request values may be read from JSON strings with explicit number handling, while response factors/input/decimal results are serialized as invariant decimal strings. Exact rationals expose numerator/denominator; do not convert them to an approximate decimal or silently round.
- Packaging approval is version-scoped: draft creation does not change the approved reader result; approval uses the selected draft's `xmin`, serializable PostgreSQL transaction, unique approved-version constraint, and maps serialization/unique conflicts to `409`.
- The legacy packaging validation report is not, by itself, a SQL Server execution receipt. The 2026-11-22 guarded run now executes `docs/database/PHARMACORE_LEGACY_UNIT_VALIDATION_READONLY.sql` on the isolated read-only LocalDB restore; its aggregate evidence remains bounded and automatic conversion/posting is still blocked until product mappings and owner policy are approved.
- On 2026-11-22 the inventory profiler and guarded unit-validation script were executed through .NET SqlClient against `PharmaCoreLegacyAnalysis_20261117` (`ONLINE`, `READ_ONLY`); all 20 aggregate CSV result sets matched the scripts. Verified evidence is product-specific: 166 box/strip/tablet definitions had 164 divisible and 2 exception factor pairs; sales matching was 39,685/39,747 and returns 1,381/1,388. Preserve raw quantities and historical factor snapshots; exceptions remain reconciliation evidence, not automatic posting rules.

## Reusable Inventory Core contracts

The implemented Inventory foundation owns `store_locations`, `stock_identities`, `stock_balances`, `stock_movements`, `opening_stock_baselines`, `stock_count_sessions`, `stock_count_lines`, and `legacy_stock_snapshots`. It preserves `(source_system, source_table, source_id)` and raw legacy quantities; `counter_id` is opaque evidence and is never silently promoted to a batch. Inventory consumes `IProductsCatalogReader` and `IProductPackagingReader` only, never ProductsCatalog private entities or a duplicate converter.

- The factor invariant remains `units_per_reference_unit = units at this level per one level-1 unit`; any future Inventory conversion must use the shared exact converter and `quantity × toFactor ÷ fromFactor`. Examples: 1 box→3 strips, 1 box→30 tablets, 1 strip→10 tablets, 10 tablets→1 strip, 1 strip→1/3 box, and 1 tablet→1/30 box.
- API decimal quantities are invariant strings at the boundary. Parse with explicit invariant decimal rules, persist PostgreSQL `numeric(38,18)` only where an approved operational scale exists, preserve raw text for evidence, and never silently round or turn an exact rational into a binary floating-point approximation.
- Keep raw legacy text such as `0.333` distinct from the exact rational `1/3`, any approved operational decimal scale, a reference-unit display decomposition, and the reconciliation difference. Never rewrite source evidence to match a mathematically exact conversion.
- A modern Inventory stock identity requires its unit in the product-specific approved packaging snapshot. A legacy evidence identity preserves the complete source tuple and must remain `LEGACY_EVIDENCE`/unresolved until mapping is approved.
- A position without an approved baseline is `quantity=null`, not zero. `StockBalance` is derived from one approved opening baseline plus posted movements. The modern synthetic/approved path supports opening activation, receipts, sales, signed adjustments, counts, transfers, returns, and reversals; LegacySnapshot/ReconstructedHistory and unresolved legacy store/batch/cutover paths remain fail-closed with explicit decision codes.
- Draft store/identity/baseline/count workflows must be explicit and auditable. Opening-baseline idempotency compares the full canonical payload before insert; the unique key is the database backstop, and same-key retries/competing inserts return a safe `409` without a duplicate or stock effect. Immutable movement keys are unique; approvals use provider `xmin` concurrency and return `409` on stale state. Business policy gates return `422` with `decisionCodes` and leave the database unchanged.
- Inventory reads must use the actual store/balance read model and an explicit store filter. Never aggregate multiple units, batches, or expiry positions without an approved scope; return unresolved evidence instead. Count sessions require permission-protected list/detail retrieval, exact string quantities, and line-level concurrency/unique-key coverage.
- Inventory, Sales, and Purchases must use the shared converter and public packaging snapshot. A movement must preserve the approved packaging definition/version and conversion outcome; never implement a second quantity conversion in a module or mutate Inventory during product/packaging edits.
- Every Inventory backend change requires real PostgreSQL tests for source preservation, exact decimal strings, idempotency, authorization/direct deny, concurrency, migration shape, no physical `xmin`, and no unauthorized stock changes. Guarded SQL Server validation remains an explicit `NOT RUN` gate when the isolated restore/tooling is unavailable; report it and do not infer operational conversion or rounding policy from report extraction alone. Legacy import remains blocked until the dated isolated read-only restore and reconciliation evidence are available.

- Exact quantity rules are permanent: factors mean units at a level per one level-1 reference unit; conversion is `quantity × toFactor ÷ fromFactor`; `ExactRational` numerator/denominator is authoritative, PostgreSQL `numeric(38,18)` is nullable display/operational scale only, and `0.333` is never rewritten to `1/3`.
- Inventory, Sales, and Purchases must submit the original transaction unit and source snapshot; Inventory converts through the shared approved ProductsCatalog snapshot, stores packaging definition/version and conversion outcome on the movement, and never changes stock during packaging edits or approvals.
- Posted quantity changes require an active modern store, approved packaging/unit, either one activated modern opening baseline or a trusted Purchases first-receipt zero-balance establishment, positive stock after the delta, source document/idempotency, database row locks, immutable movement history, and audit in the same unit of work. Generic `TransferIn`/`TransferOut` requests are rejected; transfers use one paired atomic boundary and one paired reversal boundary. Expired sales/receipts and unsafe returns are blocked; return-to-available requires a posted original source movement, matching source line, approved source module, and explicit eligible disposition. Return eligibility and cumulative returned quantity must run inside the PostgreSQL transaction after a deterministic lock on the original movement; competing return keys serialize there before balance locking. An original sale/receipt with an active attributed return cannot be reversed until that return is reversed. Repeating quantities expose exact rational text plus an optional finite operational decimal; `null` means no established balance only.

### Inventory integrity additions

- PostgreSQL `xmin` is a model-only concurrency token. For every Inventory `AsNoTracking` read that returns a concurrency token (stores, stock identities, opening baselines, count sessions, or stock detail), project `EF.Property<uint>(item, "xmin")` explicitly, preferably in the same projection as the entity key. Never add a physical `xmin` column and never depend on `Entry` for a detached read.
- Separate modern operational identity from legacy source-row identity. Preserve the complete `(source_system, source_table, source_record_id)` tuple; `counter_id` is opaque evidence and is never inferred as a batch. Allow distinct source rows with identical operational dimensions, and make mapping retries unique by source tuple plus mapping version.
- Opening-baseline idempotency uses the database key as a hard duplicate boundary. Existing or competing same-key requests return safe `409` responses with cleared pending state, no duplicate audit, and no stock effect; callers must use the original response to continue approval.
- Count-session list/detail reads must be server-paged and must not use unbounded `Include(Lines)`. Preserve line count and expected/counted/variance snapshots in the paged response.
- Regressions must cover nonzero/current/stale `xmin`, physical-column absence, duplicate source rows, mapping-version retries, concurrent idempotency, bounded count pages, exact decimal text, and zero unauthorized stock changes.
- Any AsNoTracking `xmin` projection must include the entity key with the token (`new { item.Id, Token = EF.Property<uint>(item, "xmin") }` or equivalent). Scalar-only provider projections have produced intermittent materialization failures and are not an accepted pattern.
- The opening-baseline idempotency path uses a keyed scalar lookup before insert and maps concurrent unique-key races to `409`; it avoids the observed Npgsql materialization failure under concurrent read/insert while still using model-only `xmin` and never creating a physical column.

## Sales, POS, Customers, and CashFinancial permanent contracts

- ProductsCatalog owns approved selling prices and packaging. Sales consumes the public reader and snapshots product name, unit, price, packaging definition, and packaging version on every posted line. Never calculate a second conversion in Sales or mutate stock during price/packaging edits.
- The factor invariant is `units_per_reference_unit = units at this level inside one level-1 reference unit`; conversion is always `quantity × toFactor ÷ fromFactor`. Box/strip/tablet examples are 1 box = 3 strips, 1 box = 30 tablets, 1 strip = 10 tablets, 10 tablets = 1 strip, 1 strip = 1/3 box, and 1 tablet = 1/30 box. `ExactRational` numerator/denominator remains authoritative for non-terminating results.
- Sales and CashFinancial request/response quantities and money use invariant decimal text. PostgreSQL money is explicit `numeric(20,4)` and exact rational quantities are preserved as text; never parse through JavaScript floating point, silently round, or claim stock-posting readiness merely because a mathematical conversion exists.
- `POST /api/sales/checkout` is the one authoritative cash checkout command. With no allocations, CashFinancial must resolve exactly one active, permitted default cash drawer in the requested store. Explicit Cash, manual InstaPay, manual Wallet, Credit, and split allocations must sum exactly to the server total. Digital entries are `OPERATOR_ATTESTED`, never provider-verified; Visa/provider integrations are out of scope.
- Credit requires an active registered customer explicitly marked credit-eligible with a finite limit. Lock the customer row before evaluating outstanding receivables so competing credit checkouts cannot oversubscribe the limit. Credit is not a cash balance. Credit refunds use a durable idempotent adjustment ledger; cash/digital refunds use immutable negative account movements.
- Sale/return idempotency keys are database-backed. Same key plus same canonical payload returns the original effect; same key with material differences returns `409`. A retry, reload, or reprint must never duplicate stock, cash, receivable, or refund effects.
- Returns must reference a posted sale and individual sale line plus the original Inventory movement. Inventory locks the original movement before cumulative-return validation, then locks the stock identity/balance in deterministic order. Available returns increase available stock; Quarantine/Rejected returns preserve posted attribution but never increase available stock. Invalid source attribution, reversal state, negative/zero quantities, and over-returns fail closed.
- Inventory, Sales, Purchases, and CashFinancial must use typed public contracts and one transaction boundary. Do not query another module's private tables, duplicate the converter, or post a sale/return partially. Concurrent last-stock sales and concurrent returns require real PostgreSQL tests proving one winner and bounded final totals.
- Required POS regressions cover independent factor examples, fractional/non-divisible/large quantities, exact money, default-drawer resolution, split tender, credit-limit locking, manual digital attestation, checkout idempotency and changed-payload conflict, last-stock races, original-line return attribution, cumulative/concurrent returns, quarantine/rejected disposition, duplicate refund prevention, immutable receipt snapshots, and no unauthorized stock changes. A mocked browser test is not real E2E.

### Sales/POS integrity closure additions

- The typed `InventorySalePostingRequest` must carry the sale-line product, sale store, selected unit, approved packaging definition/version, exact quantity, and selected stock identity. Inventory locks the stock identity first and validates product/store/lifecycle/unit/packaging/batch/expiry/balance inside the posting transaction; never trust a client-selected identity by ID alone.
- Explicit sale identities with `Unknown`/`NotSupplied` batch state, missing verified expiry, expired date, inactive store, missing balance, or mismatched product/store fail closed and create no sale, stock, cash, or receivable effect. Null expiry is not proof of verified expiry.
- Refund eligibility is derived from the captured sale-line price and exact returned quantity, capped again by cumulative posted cash refunds and credit adjustments. Mixed-tender refunds require explicit routing/account; pure-credit refunds adjust only the original outstanding receivable and are blocked after collection without an approved correction policy.
- A pure-credit sale is financially `POSTED` when its receivable exists even when no cash `AccountMovement` exists. Financial status must be derived from confirmed settlement/receivable effects, not movement-row count.
- Customer collections use a deterministic locked allocation list. A payment spanning multiple invoices must include explicit allocations whose exact sum equals the payment; one collection movement plus allocation rows is the source of truth, and same-key retries return the original allocation evidence.
- The bounded cashier read contract is `GET /api/sales/pos/products`, `GET /api/sales/{id}/return-eligibility`, paged financial movements, and paged customer receivables/collection allocations. It must not expose broad inventory-management permissions or load the catalog into React. Default cash checkout resolves only the unique authorized default drawer.
- POS recovery is database evidence, not a browser flag: persist a canonical checkout attempt before posting, serialize the attempt and the checkout with the same PostgreSQL advisory key, and expose explicit `POSTED`, `REJECTED`, `PROCESSING`, `ESCALATION_REQUIRED`, `ABANDONED`, and `NOT_OBSERVED` outcomes. A `NOT_OBSERVED` or transient failure never releases the cashier or permits a second transaction. Only the explicit `sales.recovery.resolve` permission may release an aged pending attempt after a second sale lookup and an allowlisted audit event; never use the owner account as a cashier authorization substitute in acceptance tests.

## Suppliers & Purchases permanent contracts

The modern Suppliers/Purchases slice owns supplier master data, supplier-product associations, purchase documents and line snapshots, goods receipts, and purchase returns. Keep legacy `Vendor` separate from `Companys`; preserve source tuples and raw `Product_Vendor` price/discount evidence through the Suppliers/Purchases importer. Imported suppliers stay blocked and imported associations inactive until approved; never treat raw commercial fields as effective prices or post `Gedo_Vendors` balances.

- Purchase state is `Draft → Review → Approved → Receiving → Posted`; rejected/cancelled/posting-failed states are explicit. Draft, review, and approval have no stock or financial effect.
- Products owns canonical product and approved packaging definitions. Purchases stores the selected unit, original decimal quantity text, approved packaging definition/version/snapshot, expiry/batch evidence, and line source identity. It never normalizes every purchase to tablets and never duplicates packaging conversion.
- Receipt/return posting calls the public Inventory contract. Inventory alone owns stock identities, balances, movements, exact rational conversion, expiry/batch gates, source attribution, and movement idempotency. Purchases must never mutate Inventory tables directly.
- Receipt and return eligibility plus cumulative quantity checks are serialized with a deterministic PostgreSQL advisory lock for the purchase document before the check and before invoking the idempotent Inventory effect. Return lines must point to a posted original receipt line and its original Inventory movement; wrong store, unit, identity, missing source attribution, double return, and over-return fail closed.
- Receipt/return effects are recoverable: an Inventory failure persists `PostingFailed` and an error, never `Posted`; retrying the same canonical request key resumes only missing lines and reuses the same source-specific Inventory movement idempotency key. A successful stock effect is immutable and is never duplicated by a repeated HTTP request.
- Money is server-calculated with explicit PostgreSQL numeric precision. Quantity request/response values are decimal strings; `ExactRational` is authoritative. A non-terminating exact result cannot be silently rounded into a money or stock value; it is rejected until an approved operational scale exists.
- CashFinancial owns modern supplier payables, payments, return credits/refunds, immutable cash-account movements, verified opening balances, and cash count reconciliation. Final purchase receipt posts its payable and any explicitly requested partial/full cash-drawer payment in one transaction; the same receipt key makes retries safe. Never infer opening balances from unclassified legacy evidence.
- Required regression coverage is real PostgreSQL: supplier uniqueness/association, draft no-effect, server totals, unit/packaging snapshot, partial receipt, same-key idempotency and changed-payload conflict, concurrent receipt/return serialization, original-line attribution, recovery, direct DENY, expiry/batch gates, no physical `xmin`, and no unauthorized stock change. A mocked browser test is not real E2E.
- Purchases-to-Inventory is a narrow typed permission boundary: `inventory.purchase.receive` and `inventory.purchase.return` are required by the in-process contract, while generic `inventory.stock.adjust` is not required for trusted receipt/return posting. `sourceModule=Purchases` from an arbitrary API caller is never trusted. A first receipt can establish only an exact zero balance owned by Inventory; it cannot fabricate an opening baseline or authorize a Legacy identity.
- Receipt lifecycle tests must include the current persisted receipt when deciding `Receiving` versus `Posted`; posting failures and permission denials persist recoverable state without a false success. Supplier/purchase detail and edit tests must cover paged reads, model-only xmin tokens, stale-token conflicts, approved packaging re-resolution, cancellation gates, line received/outstanding/returnable values, and no eager-loaded unbounded list lines.
- Any destructive real-PostgreSQL test cleanup must first query `current_database()`, `current_setting('application_name')`, and `current_user`; it may proceed only for a disposable `pharmacore_test[_...]` database with the exact `PharmaCoreIntegrationTests` marker and non-empty user. Environment variables alone are insufficient, and unsafe identities require a negative regression test.

## Relevant references

- `references/architecture.md`: module ownership and layer decisions.
- `references/api-contract.md`: the existing direct response, ProblemDetails, pagination, and date/money contract.
- `references/database-postgres.md`: PostgreSQL, EF Core, constraints, migrations, and query guidance.
- `references/dotnet.md`: ASP.NET Core 10 implementation patterns.
- `references/errors-logging-audit.md`: current error, correlation, denied-request, and append-only audit behavior.
- `references/security.md`: backend authorization and configuration boundaries.
- `references/performance-scalability.md`: measured query/performance practices.
- `references/testing-quality.md`: test and reporting requirements.
- `references/reports-analytics.md`: report metric, aggregation, date, permission, and export boundaries.

## CashFinancial legacy history

- Preserve legacy finance rows in the CashFinancial-owned immutable versioned evidence archive. Use stable source lineage/table/record identity and keep exact raw amount/code/date evidence.
- Link source financial IDs to imported documents only as references. Reused IDs and amount matches do not establish transaction type, direction, settlement, or accounting date.
- Never create live account movements, customer receivables, supplier payables, or opening balances from `Gedo_Financial`, `Gedo_customers`, `Gedo_Vendors`, `Account_Tree`, or `Cash_depots` without verified accounting semantics and an approved opening-balance basis.
- Preserve review notes through later snapshot refreshes. All importer tests use verified disposable PostgreSQL databases.

## Reports & Analytics

- Reports R0 is approved in `docs/modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md`; `03_METRIC_DICTIONARY.md` is the formula/date/scope contract. Treat its delivery-status notes as authoritative: a roadmap definition is not implemented merely because it is specified. Reports is read-only; use typed source-domain read contracts and never write another module's records.
- Persisted default report columns are user-owned presentation preferences, separate from named saved views. Validate every report and column against the static definition and effective permissions on writes; remove unavailable report/column selections when reading preferences for a restricted user.
- Add reports through the static typed registry with a stable ID/version, Arabic purpose, population, supported filters, exports, and every required permission. Advertise a report only after its query and route are usable. Discovery checks all required permissions; protected endpoints and exports compose all data and export permissions.
- Keep result rows, complete filtered totals, counts, and exports on the same bounded filter/query scope. Use stable tie-break ordering, server paging, cancellation, no-tracking projections, escaped search, hard export caps, formula-safe CSV text, and metadata-only audit events. Use a consistent read snapshot when separate page/total queries must agree.
- Apply `IPharmacyCalendar` to business-date boundaries. Preserve money as exact invariant strings and quantities as exact decimal/rational strings with their unit. A missing or unverified value is unavailable, not zero. Historical source chronology, operational postings, and reconciled continuity remain distinct populations.
- Inspect existing PostgreSQL indexes and query plans before adding any. Measure application/API and database time separately under cold/warm conditions and concurrent readers; do not claim targets from a build or empty browser fixture. Run synthetic write scenarios only against a verified `pharmacore_test_*` database.
- Grouped analytics use typed module-owned read contracts (Sales operational/archive, Inventory stock and LegacyImport source-coverage); Reports maps contracts to API DTOs and does not reimplement source facts. Keep rows, group expansion, subtotals, full-scope totals, comparisons and exports on the same authorized filters. Aggregate invoice, line and payment facts at separate grains; never copy a parent total through a one-to-many join.
- Paginate groups and details in PostgreSQL with stable tie-breaks. Return metric availability explicitly. Inventory groups must preserve unit boundaries and distinguish position counts, available/sellable positions and physical/sellable quantities; mixed-unit or unknown rational totals are unavailable, not approximated. Historical source chronology is insertion evidence, never a sale date or financial metric.
- Keep R1 delivery status honest: grouped backend contracts and endpoints are delivered under R1-A, while grouped React presentation, full-result print, concurrent write acceptance and the cost foundation remain separate R1 work. CSV/print and browser-local state are not substitutes for API-backed grouped results or saved preferences.
- Keep modern operational facts, legacy evidence, and reconciled continuity separate. Respect operational, financial, employee, migration, and export permissions at the API boundary.
- Keep amounts as exact decimal strings. Bound periods, result rows, and export size. CSV exports are audited, formula-safe, and reject oversize requests rather than silently truncating.
- Unsupported cost/profit, discount, due-date/overdue, low-stock, valuation, mixed-unit quantity, and legacy financial balance metrics stay unavailable until an owning-domain contract, policy and reconciliation rule exist.
- Validate accepted LegacyImport source lineage before baseline mutation and serialize global baseline acceptance. Test mismatches and retry paths against isolated PostgreSQL.

## Final report

Report the outcome in the user's language, changed files, contracts or decisions, exact commands and status, database environment, and remaining limitations. Never claim authorization, migration, or real-database verification from a build alone.

## LegacyImport permanent rules

- Unified owner refresh is coordinated by a durable PostgreSQL execution record and one advisory lock. Persist source, product, opening-stock, and business stage results before moving forward; retries skip completed stages and reuse domain idempotency. Validate source lineage and chronology before any promotion. `LegacyImport:Mode` defaults to fail-safe `PostCutover`; after cutover, all legacy mutation routes must remain blocked. Preserve receiving-module ownership and never post historical finance evidence as current movements.

- LegacyImport reads only an isolated, dated local SQL Server/LocalDB backup restore. Runtime code must reject live/non-local SQL Server data sources, never store a `.bak` in the repository, and must verify the restored analysis database is `ONLINE` and read-only before reading it.
- LegacyImport backup selection must inspect every `RESTORE HEADERONLY` row, choose one unambiguous complete database backup, preserve its source database identity/creation time and FILE position, and pass that same FILE position to `VERIFYONLY`, `FILELISTONLY`, and `RESTORE DATABASE`. Never silently choose the first set or restore a differential/log-only set.
- Stable source identity is `(source_lineage_id, source_table, source_record_id/canonical_source_key)`; a backup fingerprint and immutable snapshot bind every observation. Preserve raw source text, raw identifiers, and row fingerprints. A new fingerprint creates a new snapshot; an identical lineage/fingerprint refresh is idempotent.
- Product canonical source key is only the verified legacy product ID; names, prices, barcodes, and other payload fields belong in the row fingerprint, not in logical identity. Inventory canonical identity is the verified composite source key (store/product/counter) and remains separate from the observation payload.
- Refresh stages immutable evidence. The explicit ProductsCatalog promotion may activate only a product with a unique source product code, source-active lifecycle evidence, an approved stable-ID base unit, and a direct positive primary selling price. Use the ProductsCatalog packaging/price domain service. Keep unverified secondary factors visible for review; never derive a missing factor or price.
- PostgreSQL must enforce non-empty source identity, snapshot/run uniqueness, observation uniqueness, and review/status constraints. Serialize same-lineage/fingerprint refreshes with a transaction-scoped advisory lock before the idempotency check; unique indexes remain the final backstop.
- `product_print_barcode` is an integer print flag, not a barcode. Never index it as a product identifier. Keep colliding internal codes as evidence and block ambiguous POS selection. Missing rows, invalid quantities, and unknown relationships remain explicit review evidence; historical snapshots are immutable and missing is not delete.
- Daily refresh comparison follows verified source backup chronology, not PostgreSQL import time. Serialize all refreshes for a source lineage, reject equal-time/different-fingerprint ambiguity, retain older/unknown-time backups as history, and do not let an older refresh overwrite the current mapping fingerprint or baseline.
- A local deployment may expose one authorized multipart `.bak` upload endpoint. Stream to a generated safe filename under the configured import directory, enforce a configured size limit and disk-space check, never accept arbitrary paths or overwrite files, delete partial uploads, and keep SQL credentials server-side.
- Required LegacyImport regression coverage uses real disposable PostgreSQL and sanitized source fixtures for refresh/idempotency, duplicate identifier handling, eligible product promotion, no stock/financial effects, and authorization. Test the isolated LocalDB restore separately. Never run fixtures against the operational database or original backup.
- Historical sales/returns belong to Sales' separate read-only archive and use bounded server-side search, date/customer filters, and pagination. Preserve source values as evidence; resolve return lines only with `(sales_id, details_id)` and retain every repeated pair occurrence. Never replay historical rows into Inventory, Sales, Customer balances, CashFinancial, refunds, or payments.
- For historical cashier attribution, stage only the minimum employee ID/code/name fields needed for display. Never read or persist legacy usernames, passwords, contact details, salary, or permission flags; archived attribution creates no user account or authorization grant.
- Business master import: `Customer` and `Vendor` are distinct domain identities, keyed by `(lineage, table, source ID)`. Treat customer ID `0` as the legacy cash-sale sentinel, not a customer. Preserve raw lifecycle flags; activate only when documented source evidence supports it, and preserve manual lifecycle decisions on refresh. Generate stable `LEG-{Vendor ID}` internal supplier codes only for missing/unusable codes; preserve source code raw. Keep missing-name suppliers blocked with source-ID placeholders. Enable a supplier/product link only when source IDs map and the product is operationally ready; this does not unblock the supplier or approve raw prices. `Companys` remains separate. Keep `Gedo_customers`/`Gedo_Vendors` as restricted evidence; no receivable/payable or account movements are created.
- Legacy CashFinancial history is a versioned read-only archive. Preserve stable source IDs, raw amounts/codes/dates, actor evidence, and relationship occurrences; compare amounts only as reconciliation evidence. Never infer movement direction, post party/account opening balances, or replay historical source documents from arithmetic matches. Any review endpoint must be auditable and may record a reasoned deferral only unless separate verified accounting evidence supports an approved posting contract.
- Historical purchases: `Purchase_header`/`Purchase_details` and return tables belong in a Purchases-owned read-only evidence archive keyed by lineage, table, and complete source key. Preserve full raw source fields and exact source IDs. Do not create modern purchases, receipts, movements, payables, or payment effects. The source has no explicit purchase-unit field; `counter_id` is opaque. Retain unknown units and return links as actionable exceptions. Keep `Temp_Purchase_*` separately staged, not completed invoices. Repeated current-backup imports update the same source identities; stale baselines are rejected.
- Daily business refreshes update only fields still owned by the prior source snapshot and preserve manual edits and lifecycle decisions. Product-supplier raw prices and discounts remain evidence; never set `LastBuyPrice` from them. Reconciliation exceptions must include source table and ID without exposing contact PII in audit logs.
- Opening-stock refresh and stock posting lock the same `stock_identities` rows `FOR UPDATE` in stable ID order, within transactions. Acquire the source-lineage advisory transaction lock before applying a snapshot. Reject a non-current source baseline, and if posted movements exist, preserve the existing identity and balance even when expiry/source identity changes; mark the source reconciliation discrepant instead of creating a second opening position.
- A backup file may contain multiple SQL Server backup sets. Persist `backup_set_position` as part of snapshot identity, accept only the latest set in normal operation, and exercise older-to-newer behavior through an explicitly selected test source on a disposable PostgreSQL database. Historical financial evidence links stay separate from posted `AccountMovement` rows and operational sales.
## Delivery ownership and local data

For explicitly authorized bounded work, own routine environment setup, investigate and fix root causes, and continue through proportionate verification without waiting on ordinary technical issues. Local development data may be reset only after verifying the exact disposable database identity. Keep normal business databases free of demo and test records; execute fixtures only on verified disposable test databases. Protect production data, original legacy databases/backups, and credentials. Keep unresolved legacy meanings as review evidence and do not turn them into operational stock or financial facts.

## Pharmacy business calendar

- Resolve business dates via `Common/Time/IPharmacyCalendar` and `PharmacyTime:TimeZoneId`; keep persisted instants UTC. This applies to report boundaries and day buckets, expiry decisions, and financial operational dates. Do not use `DateTime.UtcNow.Date`, server-local time, or browser date as a business calendar.
- Filter timestamp columns with UTC bounds derived from the configured local business date; PostgreSQL aggregation uses the calendar's corresponding IANA zone. `/api/platform/business-time` is the frontend contract for current business date/zone. Add a regression for a UTC/Cairo date-boundary transition whenever the affected behavior changes.
- Catalog substring search is indexed with PostgreSQL `pg_trgm` GIN indexes. Keep name/source/identifier match branches separately unioned by product ID so PostgreSQL can use each index instead of evaluating a broad `OR`/correlated scan. Preserve lifecycle, review-state, and identifier ambiguity rules; benchmark the generated plan against catalog-sized data before changing search behavior.
- Profile representative imported-data queries with `EXPLAIN (ANALYZE, BUFFERS)` before changing indexes or SQL. Report sample size, p50/p95/max, server-cache state, and whether measurements are SQL-only or end-to-end; do not claim cold-cache evidence without isolating caches.
- Back up an identified PostgreSQL database with restricted ACLs and custom format, verify matching-major `pg_restore --list`, and rehearse restore only to a newly created isolated database. Never reset or restore over an active database.
- Use the release scripts in `scripts/release/` with secret-injected configuration. Keep application startup PostCutover, validate health, and use `pharmacore_test_*` or `pharmacore_restore_*` for synthetic writes and restore drills.

## Shortage and expiry rules

- Minimum stock is an optional product/store setting expressed in an approved sellable unit. Do not alert on products with no setting. Treat missing opening evidence and unresolved identities as unknown, while an explicitly established zero is out of stock. Derive sellable stock through Inventory's authoritative store, batch, expiry, provenance, and unit eligibility; skip expired/inactive positions before checking current sellability.
- Automatic shortage suggestions are not purchase commitments. Promotion to a manual request requires an explicit action; pending requests use idempotency plus a unique product/store/unit constraint. Purchase draft links validate the same product/store and convert only through the current approved packaging factors. Links and draft creation never post stock, payables, or cash.
- Legacy `Shortcoming` records are staged as immutable source evidence only. Never promote their opaque amount/class/store/vendor fields to modern requirements without verified semantics. Legacy refresh cannot write to modern minimums, shortages, purchase links, balances, or financial history.
- Expiry filters use `IPharmacyCalendar` business dates in PostgreSQL and keep expired, near-expiry, and unresolved evidence separate. Slow-moving metrics count only posted operational Sales lines; distinguish products with no verified operational sales history from products with prior activity but none in the selected period. Do not use legacy sales evidence as modern demand.

## Inventory costing and reporting

- Inventory owns receipt cost layers, exact quantity depletion, value residuals, and immutable cost movement evidence. Use FIFO inside one complete stock identity, ordered by effective source movement and stable IDs. Keep EGP monetary amounts at four decimal places and unit cost at scale 12; final layer depletion absorbs the residual.
- A purchase line price is denominated in the purchase line unit. Value its paid source quantity before converting to the stock identity unit, then spread the amount over the actually received paid-plus-bonus quantity. Capture bonus at receipt; if legacy bonus or cost evidence is absent, preserve Unknown. Verified zero is a separate state.
- Sales persist the Inventory cost snapshot. Returns must restore cost by the original sale allocation order; purchase returns relieve only their linked receipt layer. Transfers carry source layer value, count corrections do not invent cost, and cost events are append-only at both application and database boundaries.
- Never expose cost fields through ordinary inventory or purchase responses without the relevant cost/financial permission. Never promote raw legacy buy price into opening cost. Report COGS/profit only through domain-owned read contracts with explicit coverage and a cost-sensitive permission; incomplete coverage is not complete profit.
- Use isolated PostgreSQL tests for cost fixtures and verify quantity/value conservation, exact packaging conversion, receipt bonus, linked returns, transfer, reversal, idempotency, concurrency, and immutable event rejection. Do not write synthetic cost data to `pharmacore_dev`.
- Unknown opening layers can be promoted only through Inventory's permissioned cost-review contract with exact acquisition amount, evidence reference, reason, idempotency key, audit event and concurrency token. Verified zero is explicit and distinct from unknown. Cost approval cannot post stock, purchasing or cash effects; do not silently rewrite consumed sale snapshots.
- Imported activated opening baselines without stock-movement ledger rows may own an unknown cost layer directly through the stable baseline identity. Do not fabricate an operational stock movement to attach cost evidence. Backfill only when baseline identity, unit, exact positive quantity, and current available balance all reconcile and no modern movement exists; otherwise preserve the source as an exception.
- Append an immutable cost-layer state snapshot in the same transaction as every cost-layer mutation and paired immutable cost movement. Use a per-layer increasing sequence to order tied timestamps. Historical valuation selects the latest committed state at the end of the configured pharmacy business date and is unavailable before the tracking baseline. Late-recorded corrections are visible only from their recorded time. Historical sellability is unavailable unless its own historical eligibility evidence is captured; return null instead of applying current POS rules to a past date.
- Loss reporting must use Inventory's posted stock-movement and immutable cost-movement evidence, exact movement-unit quantities, explicit loss reasons, and full-filter totals. Exclude count corrections and reversed movements; expose known value and unknown coverage separately. Every costing report/export requires all source-domain permissions plus cost and export permission where applicable.
- Negative operational inventory adjustments require an Inventory-owned expiry/damage/destruction/shortage/authorized-loss classification. Count variances remain `CountCorrection`, not a loss. Reversals retain the original classification and append compensating evidence. Expiry/quarantine is not an automatic write-off.
- Inventory owns eligibility and sellability facts consumed by Reports. Do not duplicate expiry, store, batch or provenance rules in Reports. Current valuation and tracked historical cost-layer valuation exist; only the latter may be labeled historical, and only from the tracking baseline. Do not expose historical sellability unless supported by historical evidence or expose COGS/profit as complete until dedicated bounded reports reconcile line discounts and original-cost returns.
- Purchase document discounts and additional acquisition charges are explicit persisted fields. Allocate both across purchase lines proportional to pre-adjustment line totals, round each allocation to four places, and assign the final line the exact residual. Reuse the same adjusted acquisition unit cost for receipt layers and supplier returns. Validate discount <= subtotal and never infer taxes or unrecorded charges.
- Historical correction for a consumed unknown-cost sale is a separate audited immutable InventoryCostMovement linked to the original issue. It changes reportable COGS coverage without editing the posted sale snapshot or stock quantity. Require cost-review permission, exact amount, evidence, reason, idempotency and a stock-identity lock.
- Opening-cost CSV import is preview-first and bounded to 2 MiB / 1,000 rows. Validate cost-layer identity, root opening layer status, PostgreSQL xmin token, money precision, evidence, uniqueness, and idempotency per row. Approve only reviewed rows through the existing bulk domain contract, in batches of at most 100; preserve rejected rows as actionable exceptions.
- Isolate every integration/browser fixture in a fresh, verified `pharmacore_test_*` PostgreSQL database. Provision owner permissions only inside that target. Real E2E must verify the API's connected database identity before writing; never let fixture preparation truncate or reuse `pharmacore_dev`.
- Real-stack tests that exercise LegacyImport must set `LegacyImport:Mode=PreCutover` only on the Playwright API process after the database preflight proves a disposable `pharmacore_test_*` target. Keep application defaults PostCutover; never relax the mode to make a dev or production refresh pass.
- Each real-stack test owns its prerequisite records and identifies its own results by stable IDs/store scope. A fixture created by a previous test or module is not a valid prerequisite. Use normal domain APIs/UI, assert posted source identity and authoritative results, and keep synthetic movements inside the isolated test database.

## R2 financial contracts

- CashFinancial is the sole owner of account movements and balances. Expense/other-income documents own classification and post exactly one linked movement; owner contributions, owner withdrawals, transfers, operating expenses and operating income remain distinct. Compensating movements must reconcile against originals in report metrics.
- Every financial posting uses an atomic transaction, idempotency key, actor, business date and immutable source reference. Fee/discount policies are snapshotted at posting; changing current configuration cannot rewrite history. Customer-borne payment fees require explicit policy and acceptance.
- Account statements calculate period opening/closing from movement history and use the same date filters as rows. Never derive opening balances from ambiguous legacy rows. A cashier count or reviewed variance is not a financial posting.
- Account statement exports must use an authorized, audited repeatable-read snapshot, preserve exact money text and movement actors/source references, apply the same date/search/type scope as displayed rows, and enforce the shared 10,000-row export bound. Do not materialize by repeatedly calling a paginated endpoint.
- Account statement printing uses the same authorized, audited repeatable-read snapshot and 10,000-row bound as CSV/XLSX. Return complete scoped rows with exact balances; do not print only the current UI page or inject unescaped account data into HTML.
- Protect fee configuration, owner capital, expense posting/reversal, shift review/closure and restricted price overrides with explicit backend permissions. Test allow and deny behavior in isolated PostgreSQL.
- Cashier shift reports belong to CashFinancial's reporting reader and Reports orchestration. Filter, paginate and total in PostgreSQL; expected/counted totals and reviewed variances are not drawer movements. Financial position summaries include balances of inactive accounts with residual value and disclose how many inactive accounts still carry balances.
- Expense/income category reporting reads posted/reversed CashFinancial documents and their one linked reversal movement. Keep original, reversal and net amounts separate, exclude drafts, and keep expense and other-income kinds distinct.
- The actor-grouped sales discount/price-override report is a Sales-owned read contract over posted sale lines. Count affected invoices distinctly, sum `GrossAmount - LineTotal` once at line grain (including saved invoice discount allocations), count override lines, and compute signed original-minus-accepted price delta using exact rational quantity. Use only actor evidence saved on the posted sale; missing actor remains unknown. Require employee-report permission on rows, totals and exports.
- Populated report-browser fixtures must be built only in a verified `pharmacore_test_reports_*` database. Each test must establish its own prerequisites and be repeatable regardless of test order; reset fixture rows only after checking the database-name prefix, then seed identity through the documented bootstrap against that same fixture connection. Never use `pharmacore_dev` for fixture writes.
- Real-stack regression runs must use a newly created and identity-verified `pharmacore_test_*` PostgreSQL database. Confirm migrations, owner, and permissions against that database before starting the API. Set `LegacyImport:Mode=PreCutover` only for this disposable run, and upload only a byte/hash-verified isolated source copy.
- Keep browser tests repeatable by making each spec seed its own domain prerequisites and assert its own source IDs. Use serial ordering only within a single multi-step workflow. Use real HTTP/browser acceptance to cover read/write API contracts; avoid full-solution reruns for frontend-only fixes.
- Employee salary configuration is sensitive and nullable when unknown. Keep current agreed salary on Employees; snapshot one monthly obligation per employee/month; store actual partial/full payments as linked CashFinancial `SALARIES` expense documents and immutable account movements. Commit payment, expense and movement atomically under the obligation lock. A permissioned financial reversal reopens salary due without deleting payment evidence. Legacy refreshes must preserve modern salary configuration, obligations and payment history.
- Separate `employees.salary.view`, `employees.salary.manage` and `employees.salary.pay`; actual payout also requires CashFinancial expense-post permission. Use exact four-place monetary text/numeric values, idempotency keys and reasoned salary audits. PostgreSQL acceptance covers snapshots, partial payments, duplicate requests, overpayment, reversal reconciliation, permission denial and source-refresh preservation.

## R4 operating result

- Build operating result from owning-domain read contracts only: Sales persisted discounts/return allocation and tender-fee snapshots, Inventory FIFO cost/loss events, CashFinancial posted classified movements, and Employees prepared monthly salary obligations. Keep exact monetary arithmetic in PostgreSQL and expose coverage gaps; any unknown required cost/salary/commercial return/loss cost suppresses final gross profit and operating result.
- Use one activity basis. Sales use posted timestamps through `IPharmacyCalendar`; returns and cost/loss movements use their own event/effective timestamps; classified finance entries and reversals use each immutable movement's persisted `BusinessDate`. Do not attribute a cross-period reversal to the original document's month.
- Subtract prepared salary obligation once for its month regardless of cash payment date. Salary payouts are supporting reconciliation only; exclude linked `SALARIES` documents from operating expense categories. Count only saved pharmacy-borne tender fees once. Exclude capital, transfers, collections, settlements, opening balances, legacy evidence, purchase invoices and unposted expiry alerts.
- Aggregate and page categories/details in PostgreSQL with deterministic ordering; full-scope totals must remain intact for an empty/out-of-range page. Keep drill-down, export, print data and report totals under the same composed permissions.

## Windows release and recovery

- Windows release output is a self-contained `win-x64` API plus the production SPA under `wwwroot`, served from one loopback origin. Generate idempotent EF migration SQL from the reviewed commit and apply it with a version-matched PostgreSQL client; the installed workstation must not need the SDK or Node.js.
- Runtime, migration and backup PostgreSQL roles are separate. Never persist plaintext credentials in appsettings, command lines, manifests or logs. Keep local runtime secrets protected for the Windows identity that starts the app, with `LegacyImport:Mode=PostCutover` by default.
- Updates verify the manifest and target database identity, check disk, stop writers, verify a protected backup, apply only forward migrations, deploy matching artifacts and check health. Preserve previous binaries; never automatically restore over an active database or assume old binaries work after schema changes.
- Daily retention may remove only archive-validated PharmaCore-owned files matching the expected database naming pattern; always keep the newest valid archive. Restore drills create a new isolated database. A local disk backup is not disk-failure protection.
- Release publishing excludes ignored workstation `appsettings.Development.json`. Automation may pass credentials as in-process `SecureString` values; disposable backup/update rehearsal is allowed only through an explicit test switch, a locally verified `pharmacore_test_*` database, and a separate temporary scheduled-task name. The default operational path continues to reject development, test and restore databases.

- Parse deployment PostgreSQL connection strings through the .NET `DbConnectionStringBuilder.ConnectionString` property setter invoked by reflection. PowerShell member/indexer resolution may otherwise retain the whole connection as one key; exercise the parser under Windows PowerShell and PowerShell 7 when deployment scripts change.
