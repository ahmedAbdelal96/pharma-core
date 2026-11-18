# 09 — Employees Risks, Decisions, and Readiness

**Status:** READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED

## Blocking decisions

1. Select which of the five legacy employees receive accounts (D-ID-07).
2. Approve the meaning/mapping of raw `active='0'` and `deleted='0'` values.
3. Confirm job titles and lifecycle vocabulary, including employee state versus account state.
4. Approve exposure and retention rules for salary, card, commission, discount-limit, and other sensitive fields.
5. Approve first operational store scope and cross-store visibility for employee administration.
6. Approve unresolved historical actor handling and migration exception tolerance.

## Risks

The main risks are wrong lifecycle conversion, accidental credential reuse, employee/account ownership drift, sensitive-field disclosure, invented job-to-role authority, and historical attribution loss. The current aggregate evidence lowers uncertainty about counts and joins but does not resolve business semantics.

## Gate

Employees is `READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`. Do not start APIs, migrations, authentication workflows, System Settings UI, or another business module until the decisions above and the Identity package are approved. After approval, implementation must re-run isolated evidence checks and publish reconciliation results.
