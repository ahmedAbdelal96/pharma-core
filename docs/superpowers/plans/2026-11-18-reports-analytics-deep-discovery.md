# Reports and Analytics Deep Discovery Plan

**Status:** completed for discovery; implementation intentionally blocked
**Date:** 2026-11-18

## Objective

Create an evidence-backed Reports/Analytics contract for PharmaCore’s legacy replacement without implementing business code or inventing KPI formulas.

## Completed work

- Corrected the CashFinancial phase-zero `gf_code` contradiction and restored the omitted financial type combination in the source interpretation.
- Hardened architecture backup-path validation and added a sibling-prefix negative fixture.
- Added and successfully executed `scripts/profile-legacy-reports.sql` against the exact isolated read-only LocalDB restore. The run completed with 24 aggregate result sets and no source records selected.
- Produced the Reports/Analytics evidence, scope, central metric dictionary, cross-module contracts, historical reconciliation, UX, backend/performance, security/export, and acceptance documents.
- Updated architecture ownership/workflow/invariant documents and the decision register with Reports-specific gates.

## Explicit non-goals

No Reports entities, migrations, API controllers, frontend pages, materialized views, reporting database, import executable, or GitHub automation are created by this plan.

## Verification plan

1. Execute the aggregate profiler with the exact database/server/read-only guards.
2. Execute architecture safety tests, including the sibling-prefix backup fixture.
3. Inspect the final diff for private data, secrets, backups, and unauthorized implementation.
4. Commit and push the complete verified change set to `origin/dev` via SSH.

## Owner decisions required

Approve the first report slice, date basis, posting/return contracts, inventory semantics, financial classification, privacy/export scope, freshness targets, and reconciliation tolerances before implementation begins.
