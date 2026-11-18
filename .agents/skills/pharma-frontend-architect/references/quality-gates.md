# PharmaCore frontend quality gates

Use a risk-based set of checks. Always run the checks relevant to the files changed; run the complete ladder for a feature or full-stack flow.

    npm --prefix frontend run typecheck
    npm --prefix frontend run lint
    npm --prefix frontend test -- --run
    npm --prefix frontend run build
    npm --prefix frontend run test:e2e

## Interpretation

- Typecheck proves the TypeScript graph is valid; it does not prove API behavior.
- Lint catches project style and import issues; it does not prove architecture boundaries alone.
- Vitest covers component and API-client behavior. Add a regression test for changed behavior.
- The production build proves Vite can resolve and bundle the current app.
- Playwright verifies a user-visible route against a running local API/frontend. It does not replace real PostgreSQL integration tests.
- Identity admin acceptance should cover password reset confirmation/one-time display, permission editor canonical states including `SCOPE_BLOCKED`, safe audit/session screens, and no credential leakage into URLs or browser storage. Mocked browser routes are acceptable for deterministic UI acceptance only when the matching backend contract is separately covered by real PostgreSQL integration tests.

For a full-stack change, also run the backend format/build/unit/integration/architecture checks. If PostgreSQL or the API is unavailable, mark the relevant check NOT RUN and explain why. Never convert a skipped test into PASS.

