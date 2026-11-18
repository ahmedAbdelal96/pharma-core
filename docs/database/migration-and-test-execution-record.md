# Database Foundation Migration and Test Execution Record

Execution date: 2026-11-15 (Africa/Cairo)

## Legacy restore

- Original backup: `docs/old_database/stock_backup_2026_11_14_160000.bak`
- Backup metadata was read with `RESTORE HEADERONLY`; the file contains two full backup sets for database `stock`.
- The latest set, `FILE = 2`, started at `2026-11-14 18:58:51` and finished at `18:58:54`.
- `RESTORE FILELISTONLY` identified logical files `stock_Data` and `stock_Log`.
- Restore target: isolated SQL Server LocalDB instance `PharmaCoreLegacyAnalysis_20261115`, database `PharmaCoreLegacyAnalysis_20261115`.
- MDF/LDF restore files were kept outside the repository under `C:\Users\IT\AppData\Local\PharmaCore\LegacyAnalysis_20261115`.
- The original `.bak` was not modified, uploaded, tracked, or connected to by application code.
- The analyzer requires `-ConfirmIsolatedRestore` and rejects non-LocalDB or non-`PharmaCoreLegacyAnalysis_*` targets; this guard was re-executed against a second isolated LocalDB restore after the initial analysis.
- The restored source contained 113 user tables, 87 primary-key constraints, 0 foreign keys, 0 user views, 0 user stored procedures/functions, and 0 table triggers. It also contained 794 default constraints and 193 non-primary non-hypothetical indexes in the inventory scan (280 indexes including the 87 primary-key indexes).

## PostgreSQL environments

- PostgreSQL 17 temporary cluster: `127.0.0.1:55432`, cluster directory outside the repository.
- Clean database: `pharmacore_foundation_clean_20261115`.
- Existing-schema upgrade database: `pharmacore_foundation_upgrade_20261115`.
- Both databases were owned by the temporary local role `pharmacore_test` and were isolated from the installed PostgreSQL 17/18 Windows services.
- No live or existing application database was used for the rehearsal.

## Implemented migration

- Existing migration preserved: `20261114200026_InitialPlatformFoundation`.
- New migration: `20261115143257_FoundationIdentitySettingsEmployees`.
- Compatibility migration: `20261115150742_LegacyIdentityCompatibility`.
- New tables: `pharmacy_profiles`, `user_accounts`, `roles`, `permissions`, `role_permissions`, `user_roles`, and `employees`.
- Existing `platform_installations` was not recreated by the new migration; it remained the parent of the optional pharmacy profile.
- New schema has six foreign keys, unique identity/assignment indexes, composite assignment keys, non-empty checks, and lifecycle defaults.
- The compatibility migration renames the prior employee `display_name` column to `name_ar` without data loss, adds nullable `name_en` and unique nullable `legacy_employee_id`, and makes `employee_code` nullable to match legacy source permissiveness. It does not drop an employee table or source value.
- No real legacy rows, passwords, tokens, employees, users, roles, permissions, pharmacy profile, or business records were seeded.

## Commands and results

| Check | Command / environment | Result |
|---|---|---|
| Backup metadata | `RESTORE HEADERONLY` and `RESTORE FILELISTONLY` on isolated LocalDB connection | PASSED; latest backup set selected without changing source |
| Legacy analysis | `scripts/legacy-db/Analyze-LegacyDatabase.ps1 -ServerInstance '(localdb)\\PharmaCoreLegacyAnalysis_20261115' -Database 'PharmaCoreLegacyAnalysis_20261115' -ConfirmIsolatedRestore` | PASSED; inventory, relationship, and aggregate quality docs generated |
| Build | `dotnet build backend/PharmaCore.slnx --no-restore` | PASSED; 0 warnings, 0 errors |
| Format | `dotnet format backend/PharmaCore.slnx --verify-no-changes --no-restore` | PASSED |
| Clean migration rehearsal | `dotnet dotnet-ef database update` against `pharmacore_foundation_clean_20261115` | PASSED; both migrations applied |
| Existing-schema upgrade rehearsal | Apply `20261114200026_InitialPlatformFoundation`, then `dotnet dotnet-ef database update` against `pharmacore_foundation_upgrade_20261115` | PASSED; new migration applied without recreating Platform table |
| Foundation integration tests after compatibility correction | `PHARMACORE_TEST_CONNECTION_STRING=... dotnet test ... --filter FullyQualifiedName~DatabaseFoundationTests` against an isolated UTF-8 PostgreSQL 17 cluster | PASSED; 4/4, including Arabic/English employee-name preservation and duplicate legacy-id rejection |
| Backend unit + integration suite after compatibility correction | `PHARMACORE_TEST_CONNECTION_STRING=... dotnet test backend/PharmaCore.slnx --no-build` against an isolated UTF-8 PostgreSQL 17 cluster | PASSED; 2 unit + 8 integration tests |
| Architecture checks | `scripts/check-architecture.ps1` | PASSED |
| Architecture rejection fixtures | `scripts/test-architecture.ps1` | PASSED |
| Backend skill audit | `python .agents/skills/backend-architect/scripts/audit_backend.py . --changed` | PASSED; 0 errors, 0 warnings |
| Foundation query plans | `EXPLAIN (COSTS OFF)` for normalized username, employee code, and installation profile lookups | PASSED; PostgreSQL chose the expected unique index scans |
| Frontend checks | Frontend files/screens were not changed by this database phase | NOT RUN; not applicable |

## Test isolation correction

The first full-suite run exposed a pre-existing test race: Platform status tests mutate the shared seeded installation while foundation tests assert its presence. `backend/tests/PharmaCore.IntegrationTests/AssemblyInfo.cs` disables xUnit parallelization for this integration assembly because the tests intentionally share one PostgreSQL database. The rerun passed 8/8 integration tests.

## Remaining limits

- Query-plan measurements for future products, stock, purchases, sales, and reports are deferred because those tables and access paths are not implemented.
- The temporary LocalDB and PostgreSQL clusters are analysis/test infrastructure only; they are not application runtime databases.
- No legacy import was executed, so no row-level migration coverage or reconciliation claim is made. The identity/employee compatibility mapping and forward migration were reviewed and exercised at schema level only.

## Identity foundation verification addendum — 2026-11-18

- The identity compatibility migration is `20261118190418_IdentitySecureAccessAudit`; it forward-converts the old `user_accounts.is_active` authority into `status`, backfills role/permission metadata before enforcing non-null constraints, preserves the existing legacy employee migration, and keeps `legacy_identity_staging.legacy_employee_id` caller-supplied (`ValueGeneratedNever`) so source identifiers cannot be silently replaced by PostgreSQL identity values.
- Foundation tables now include credential/session separation, direct permission overrides, immutable security audit evidence, explicit account status/lockout fields, and employee-account linking. No legacy password values are used.
- A dedicated UTF-8 PostgreSQL 17 cluster was used for the verification run. `IdentitySecureAccessTests` passed 1/1 and the complete integration assembly passed 9/9. Unit tests passed 2/2. The tests used synthetic records only and did not connect to the legacy SQL Server database.
- The previous database record's `backend/PharmaCore.slnx` command is historical and no longer matches the repository checkout; current verification commands target the concrete `.csproj` files documented in the backend skill.
