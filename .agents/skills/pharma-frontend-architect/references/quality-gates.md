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
- For performance-sensitive pharmacy workflows, collect authenticated Chromium measurements for product search, checkout-to-receipt, route navigation and report rendering. Separate first-use timings from warmed samples, and report sample count plus p50/p95/p99/max rather than a single best observation.
- For navigation/memory checks, repeat representative lazy-loaded route visits, verify the rendered page heading and bounded responsive layout at desktop/mobile widths, then record `performance.memory.usedJSHeapSize` when Chromium exposes it. Mark the API unavailable when the browser does not expose this metric; do not infer memory stability from screenshots.
- Keep owner and restricted-role browser checks on a disposable PostgreSQL fixture. Verify restricted destinations are hidden and direct API requests return 403; never create synthetic employees, sales or financial records in `pharmacore_dev`.

For a full-stack change, also run the backend format/build/unit/integration/architecture checks. If PostgreSQL or the API is unavailable, mark the relevant check NOT RUN and explain why. Never convert a skipped test into PASS.

