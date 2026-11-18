# PharmaCore backend testing and reporting

## Required evidence by risk

Small code changes need focused tests and the relevant build/type checks. Features need unit tests plus API/integration coverage. Authorization, financial, concurrency, and migration changes need targeted regression tests and real PostgreSQL verification where data is involved.

## Repository commands

    dotnet restore backend/PharmaCore.slnx
    dotnet format backend/PharmaCore.slnx --verify-no-changes --no-restore
    dotnet build backend/PharmaCore.slnx --no-restore
    dotnet test backend/PharmaCore.slnx --no-build
    & .\scripts\check-architecture.ps1
    & .\scripts\test-architecture.ps1

For integration tests:

    $env:PHARMACORE_TEST_CONNECTION_STRING = "Host=127.0.0.1;Port=...;Database=pharmacore_integration;Username=..."
    dotnet test backend/PharmaCore.slnx

The test suite uses a dedicated real PostgreSQL database. If the environment variable is absent, an integration test may skip; report NOT RUN rather than converting it to PASS. Do not use EF Core InMemory as a substitute.

## Test coverage expectations

Cover behavior, not implementation details:

- success and failure status codes;
- ProblemDetails shape and correlation ID;
- Development versus non-Development authorization;
- missing or inconsistent metadata and safe logging;
- migrations against an empty or isolated database;
- pagination bounds and stable database ordering;
- concurrency/idempotency when the approved workflow needs them;
- API-to-frontend contract and relevant Playwright flows.
- Identity/session regressions: controllable-clock proof that only user activity renews sessions, immediate revocation/suspension/password-reset invalidation, canonical permission precedence and scope-blocked behavior, trusted-origin mutation protection, append-only audit enforcement, and concurrent last-owner protection.

## Honest report

For each command say PASSED, FAILED, or NOT RUN, including the real database/host environment and any skipped tests. A build or unit test alone is not evidence of authorization, PostgreSQL behavior, or migration safety.

