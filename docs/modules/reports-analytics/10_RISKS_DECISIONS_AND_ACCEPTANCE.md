# Risks, Decisions, and Acceptance

## Blocking decisions for owner review

1. Approve the first report slice and its operational users.
2. Approve the date-basis vocabulary and cutover policy.
3. Approve Sales/Purchases posting and return status contracts.
4. Approve Inventory current/as-of/expiry/unit semantics.
5. Approve CashFinancial codebook, direction, and balance authority.
6. Approve customer/employee privacy and export permissions.
7. Approve freshness targets, reconciliation tolerances, and incident behavior.

## Principal risks

| Risk | Evidence | Required control |
|---|---|---|
| Misleading KPI | Missing sales dates; payment/total anomalies | Central metric dictionary and blocked states |
| Double-counted stock | Snapshot plus incomplete change history | One Inventory baseline and movement authority |
| Wrong financial direction | 12 raw type combinations; cross-family `gf_id` reuse | CashFinancial classification before reporting |
| Duplicate return effect | 12 duplicate composite groups; ID-only ambiguity | Preserve evidence and require idempotency decision |
| Privacy breach | Customer/employee fields and exports | Server-side scope, minimized fields, audit |
| Performance regression | Cross-domain filters and totals | Bounded queries, measured plans, integration tests |
| Historical discontinuity | Sales has no verified business date | Separate date bases and cutover report |

## Acceptance criteria before implementation

- owner approves the metric dictionary entries to implement;
- each metric has a source owner, grain, date basis, status, units, precision, inclusion/exclusion, and reconciliation rule;
- domain contracts exist for the facts used by the first slice;
- migration evidence has source/target IDs and no unexplained loss;
- UX includes all loading, empty, error, forbidden, stale, blocked, and RTL/accessibility states;
- export and permission tests are defined before shipping the report endpoint;
- PostgreSQL integration and reconciliation fixtures pass;
- the final review confirms no report formula is a hidden posting or balance source.

**Verdict:** READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED.
