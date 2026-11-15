# PharmaCore Database Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Establish an evidence-based PostgreSQL foundation for the approved Platform, System Settings, Users & Permissions, and Employees boundaries without implementing pharmacy workflows or importing legacy records.

**Architecture:** Preserve the single ASP.NET Core 10 runtime project, one `PharmaCoreDbContext`, module-owned entities, and centralized EF configurations/migrations. Analyze the isolated SQL Server restore read-only, implement only stable foundational concepts, and document proposed concepts and unresolved decisions separately from the applied schema.

**Tech Stack:** ASP.NET Core 10, EF Core 10, Npgsql/PostgreSQL 17+, SQL Server LocalDB for isolated backup analysis, xUnit, PowerShell, Markdown.

**Spec:** `C:/Users/IT/.codex/attachments/12e579e9-1bfe-4304-8166-eec97b640245/Pasted text.txt`

## Global Constraints

- Work only on local `dev`; preserve unrelated local changes; do not commit, push, branch, create PRs, or add GitHub Actions.
- Never modify the original `.bak`, a live pharmacy database, or an existing database; use a uniquely named isolated LocalDB restore and isolated PostgreSQL databases.
- Keep PostgreSQL as the application source of truth, one runtime project, one DbContext, module-owned entities, centralized Fluent mappings, and forward-only migrations.
- Do not implement frontend screens, business APIs, login/token/password-reset workflows, inventory, sales, purchases, or reporting APIs.
- Do not copy legacy passwords or real records into the repository, documentation, fixtures, or the new development database.
- Use authentic Egyptian pharmacy terminology in any user-facing copy added by this task; this database phase should add no frontend copy.
- Report VERIFIED, INFERRED, and UNKNOWN separately; never claim legacy migration without a reconciled import.

## Review Focus

- Legacy backup may contain multiple backup sets; select and document the latest set without altering the source file.
- Legacy relationships are mostly unenforced; distinguish naming-based evidence from verified joins and record the absence of source foreign keys.
- Legacy identity and password fields may contain sensitive data; profile only counts, null/duplicate rates, types, and safe aggregates.
- Existing PharmaCore migration history must remain upgradeable; add one forward migration and never rewrite the applied Platform migration.
- Undecided settings, authorization semantics, and employee/account linkage must remain proposed rather than becoming permanent schema guesses.

### Task 1: Isolated legacy restore and safe analysis tooling

**Files:**
- Create: `scripts/legacy-db/Analyze-LegacyDatabase.ps1`
- Create: `docs/database/legacy-schema-inventory.md`
- Create: `docs/database/legacy-relationships.md`
- Create: `docs/database/legacy-data-quality.md`

**Interfaces:**
- Consumes: an explicitly supplied LocalDB instance/database and a read-only SQL Server connection.
- Produces: schema/object inventory, safe aggregate profiles, relationship evidence, and analysis metadata with no source values.

- [ ] **Step 1:** Verify backup header and file list with `RESTORE HEADERONLY` and `RESTORE FILELISTONLY`; document backup set selection and restore paths.
- [ ] **Step 2:** Restore only the latest backup set into a uniquely named LocalDB database outside the repository; record instance/database names and leave the original backup untouched.
- [ ] **Step 3:** Implement the read-only analysis script to inventory schemas, tables, columns, keys, indexes, constraints, views, routines, triggers, identity/default/computed metadata, row counts, null counts, duplicate candidate keys, and safe date/numeric ranges.
- [ ] **Step 4:** Run the script against the isolated restore and write the three legacy analysis documents, marking each conclusion VERIFIED, INFERRED, or UNKNOWN.
- [ ] **Step 5:** Verify the script performs only metadata/select/aggregate queries and does not emit sensitive source values.

### Task 2: Foundation boundary and PostgreSQL logical design

**Files:**
- Create: `docs/database/business-ownership-analysis.md`
- Create: `docs/database/postgresql-architecture-and-erd.md`
- Create: `docs/database/future-schema-and-decisions.md`
- Create: `docs/database/sqlserver-to-postgresql-mapping.md`

**Interfaces:**
- Consumes: Task 1 evidence and the approved architecture/blueprint.
- Produces: implemented-vs-proposed boundary, logical ERD, mapping matrix, migration/reconciliation rules, and unresolved decisions.

- [ ] **Step 1:** Define the stable implemented foundation: installation metadata, pharmacy profile/settings ownership only where justified, user identity, roles, permissions, role-permission, user-role, and employee identity with optional employee-to-user relationship.
- [ ] **Step 2:** Keep password storage, token workflows, payroll, attendance, salaries, contracts, branch accounting, SaaS tenancy, RLS, EAV, and all commercial pharmacy tables proposed or explicitly out of scope.
- [ ] **Step 3:** Specify PostgreSQL names, UUID/identity choices, text/date/timestamp/boolean/decimal semantics, unique constraints, FK delete behavior, concurrency strategy, and query-driven indexes.
- [ ] **Step 4:** Map relevant legacy sources to approved targets with type transformations, identifier preservation, duplicate/reject rules, and reconciliation checks; mark unsupported legacy fields UNKNOWN or deferred.
- [ ] **Step 5:** Update only roadmap statements in `docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md` and related skill/docs from reporting-first to Database Foundation → System Settings → Users/Roles/Permissions → Employees → later modules.

### Task 3: EF Core implementation and migrations

**Files:**
- Create or modify only module-owned files under `backend/src/PharmaCore.Api/Modules/Platform/`, `Modules/SystemSettings/`, `Modules/Identity/`, and `Modules/Employees/` when the design proves them stable.
- Modify: `backend/src/PharmaCore.Api/Infrastructure/Database/PharmaCoreDbContext.cs`
- Create: centralized configurations under `backend/src/PharmaCore.Api/Infrastructure/Database/Configurations/`
- Create: one forward migration under `backend/src/PharmaCore.Api/Infrastructure/Database/Migrations/`
- Create or modify: focused unit/integration tests under `backend/tests/`

**Interfaces:**
- Consumes: Task 2 logical model and existing `PlatformInstallation` migration.
- Produces: real PostgreSQL tables, constraints, indexes, model snapshot, and regression coverage.

- [ ] **Step 1:** Add failing model/integration tests for required tables, optional employee-user relationship, uniqueness, FK behavior, and migration preservation.
- [ ] **Step 2:** Implement entities and Fluent configurations with explicit table/column names, required fields, lengths, precision, UTC/date semantics, indexes, and safe delete behavior.
- [ ] **Step 3:** Register the single DbContext sets and module DI entry points without creating generic repositories or authentication workflows.
- [ ] **Step 4:** Generate one forward migration, review generated C# and SQL, and confirm the existing `platform_installations` table is not recreated or dropped.
- [ ] **Step 5:** Run focused tests against real PostgreSQL and verify constraint failures are expected and safe.

### Task 4: Rehearsal, performance checks, and documentation record

**Files:**
- Create: `docs/database/migration-and-test-execution-record.md`
- Modify: `docs/development/VERIFICATION.md`
- Modify: `README.md` only for reproducible database bootstrap, migration, analysis, and test commands.

**Interfaces:**
- Consumes: Task 3 migration/model and isolated database environments.
- Produces: evidence-backed verification record and final status with environment names, counts, tests, risks, and blockers.

- [ ] **Step 1:** Run restore, format, build, unit tests, architecture checks, backend audit, and focused integration tests; record exact results.
- [ ] **Step 2:** Apply migrations to a fresh PostgreSQL database and verify schema, constraints, indexes, and idempotent seed behavior.
- [ ] **Step 3:** Apply the same migration to a database containing the current Platform foundation and verify upgrade without table recreation or data loss.
- [ ] **Step 4:** Exercise important lookup queries with bounded access and inspect `EXPLAIN` plans where applicable; document measured results without adding speculative indexes.
- [ ] **Step 5:** Record skipped checks honestly, stop/remove temporary test infrastructure where safe, and report `DATABASE FOUNDATION COMPLETE`, `PARTIALLY COMPLETE`, or `BLOCKED` based on evidence.

## Execution Notes

The latest user request explicitly forbids commit, push, feature branches, PRs, GitHub Actions, frontend screens, business APIs, and unrelated modules. The plan therefore contains no commit step and treats any unavailable SQL Server/PostgreSQL capability as a documented blocker rather than an unsafe workaround.
