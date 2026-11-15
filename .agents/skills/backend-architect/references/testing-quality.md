# Testing and Quality Gates

"It compiles" is the lowest bar. The goal is that the owner never has to find a bug that a test could have found, and that nobody is told "done" about something that was not exercised.

## Contents
1. What to test, at which level
2. Real database, not a lookalike
3. The API test matrix
4. Tenant isolation and authorization tests
5. Concurrency, idempotency and migrations
6. Test craft
7. CI gates
8. Definition of Done
9. Honest reporting

---

## 1. What to test, at which level
| Level | Tests | Speed | Count |
|---|---|---|---|
| Unit (service rules) | business rules, state transitions, error codes, audit calls, pagination math, mappers/formatters. Repository is an in-memory fake or the real one on a test DB | ms | many |
| Integration (repository + real PostgreSQL) | queries, constraints, indexes' behavior, transactions, optimistic updates, soft delete, tenant filters, migrations | 100s of ms | many for queries |
| API / e2e (whole app over HTTP) | auth, permissions, validation, envelope, pagination, errors, audit, headers | 10s of ms | one matrix per module |
| Contract | OpenAPI snapshot diff; frontend type generation compiles | seconds | one per build |
| Load smoke | k6 thresholds on key endpoints | minutes | per release |

Test the **rules and the contract**, not the framework. A rule ("archived records are read-only", "approved documents cannot be deleted", "only the creator's branch sees it") gets a test that names it.

## 2. Real database, not a lookalike
- Use **PostgreSQL in a container** (Testcontainers for Node/.NET, or a compose service in CI). SQLite/in-memory providers behave differently (types, constraints, locking, JSON, collation), so they pass tests that production fails.
- Apply the **real migrations** to build the test database: this tests the migrations on every run.
- Isolate tests: a transaction rolled back per test, or truncate tables between tests, or a schema per worker for parallel runs. Never depend on test order.
- Seed with **builders/factories** (`aPurchaseOrder().withStatus('active').build()`), not giant fixtures; each test creates what it needs.
- Inject the **clock, id generator and randomness** so time-dependent logic (expiry, period close, "created today") is deterministic.
- The scaffolded modules start with an in-memory repository so tests run on day one; when you replace it with the real repository, switch the tests to the real database at the same time.

## 3. The API test matrix (every module)
For each endpoint, at least:
- 401 anonymous; 403 without the permission; 200/201/204 happy path with the exact envelope.
- 400 validation with field-level `errors[]`; unknown properties rejected; bad page/size/sort rejected.
- 404 for a missing id and for an id in another tenant.
- 409 duplicate business key (module code); 409 stale `version`; 422 business-rule violation with the module code.
- Pagination meta correct on page 1, middle, last, empty; stable ordering across pages; page-size cap.
- Audit entry recorded with actor, action, entity id (and changes for updates).
- Response contains only documented fields (no leakage of internal columns).
- Error responses carry `traceId` equal to `X-Request-Id`; 500 bodies are generic.

## 4. Tenant isolation and authorization tests
These are the tests that prevent breaches; they are mandatory for multi-tenant systems:
- Create the same ids/codes in tenant A and B; as a tenant-A user, list/get/update/delete tenant-B records by id -> 404/403 and never data.
- Lists, searches, exports and report endpoints return only the caller's tenant.
- A user with permission X but scoped to branch/owner Y cannot touch Z (object-level).
- Permission matrix generated from the endpoint list: for every endpoint, every role that should NOT have access is denied.
- Token tests: expired, wrong audience/issuer, wrong algorithm (`alg=none`), tampered signature, revoked refresh token reuse.
- RLS test at the SQL level: with `app.tenant_id` set to A, `SELECT` on tenant-B rows returns zero.

## 5. Concurrency, idempotency and migrations
- **Lost update**: two parallel PATCHes with the same `version` -> exactly one 200, one 409.
- **Duplicate race**: two parallel POSTs with the same business key -> one 201, one 409 (proves the unique index, not just the pre-check).
- **Idempotency**: the same `Idempotency-Key` twice returns the same response and creates one row; same key with a different body -> 422.
- **Deadlock/serialization retry** paths where implemented.
- **Gapless numbering**: N parallel creations produce N consecutive numbers.
- **Migrations**: empty database -> all migrations -> app boots and tests pass; previous release's schema -> new migrations -> pass. For risky changes, test the **rollback/forward-fix** path and the old application version against the new schema (expand/contract compatibility).
- **Jobs**: handler run twice has the same effect; failure moves to retry/dead-letter.

## 6. Test craft
- Name tests by behavior: `rejects a stale version with VERSION_CONFLICT`, not `test1`.
- One reason to fail per test; arrange-act-assert; no logic (loops/ifs) in tests.
- Assert on **codes and status**, not on English messages.
- No `sleep`; wait on conditions. Quarantine flaky tests immediately and fix them: a flaky suite teaches everyone to ignore red.
- Fakes over mocks for owned code (an in-memory repository, a memory audit writer); mock only at true boundaries (third-party HTTP) and prefer contract-recorded stubs.
- Keep tests as independent of ORM internals as the repository contract allows, so switching the ORM does not rewrite the suite.
- Cover the error paths you wrote: for every `throw`, a test that reaches it.
- Frameworks: the same test bodies run under Jest or Vitest (the templates avoid `jest.fn`); xUnit for .NET with `WebApplicationFactory` for the API tests.

## 7. CI gates (every pull request)
1. Install from lockfile (`npm ci` / `dotnet restore --locked-mode`).
2. Typecheck + lint + format check; build.
3. `python scripts/audit_backend.py . --changed --strict` (or full) - no unjustified findings.
4. Unit + integration tests (PostgreSQL service container) with migrations applied from scratch.
5. API/e2e tests including the security matrix.
6. OpenAPI generated and diffed against the previous release; frontend types regenerate and compile.
7. Dependency audit (`npm audit --omit=dev`, `dotnet list package --vulnerable`), secret scan (gitleaks/trufflehog).
8. Container image build + scan; migration dry run against a copy for risky changes.
9. Coverage as a smell detector, not a target: look at what is uncovered in rules and error paths.
Merge only when green; deploy runs migrations (expand) before the new app version, contract later.

## 8. Definition of Done
A backend task is done only when all are true:
1. The contract (endpoints, DTOs, error codes, permissions) matches the spec and is documented in OpenAPI (summaries, response types, standard errors).
2. Layering respected: controller thin, rules in service, queries in repository; shared things in `common`; no copy-pasted infrastructure.
3. Every endpoint declares its permission and scopes data by tenant/owner; validation whitelists; no raw SQL concatenation.
4. Errors are typed with stable codes; no swallowed exceptions; nothing internal leaks.
5. Business-significant actions are audited (strict + same transaction for critical ones); logs structured, free of secrets.
6. Schema: migration reviewed (safe patterns), constraints and indexes present, naming conventions followed, `EXPLAIN` checked on the main queries with realistic data.
7. Pagination, sorting and filters follow the unified contract with caps and whitelists.
8. Tests: rules, API matrix, security/tenant isolation, concurrency where relevant; all green on a real PostgreSQL.
9. Typecheck/build, `audit_backend.py` clean or justified, no unrelated changes in the diff, no leftover debug code or `SCAFFOLD:IN_MEMORY` banners.
10. Module README, ADRs for non-obvious decisions, and the project profile updated.
11. Final report is honest about what was and was not verified.

## 9. Honest reporting
For every check use exactly three states: **PASSED** (ran, green), **FAILED** (ran, red: say what and why), **NOT RUN** (could not or did not run: say why). Say which environment each check ran in (real PostgreSQL or in-memory fake, which dataset, which user/tenant). Never write "should work" for something you could have run, and never present a build or a unit test as proof of authorization, tenancy, concurrency or migration safety: those need their own tests.
