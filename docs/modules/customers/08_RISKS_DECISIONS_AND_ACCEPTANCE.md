# Customers — Risks, Decisions, and Acceptance

## Independent review

### Product and pharmacy operations

The design supports ordinary walk-in sales, registered-customer attribution, focused customer history, and optional future eligibility without turning the pharmacy platform into a general CRM. It does not claim that raw `0`, customer money fields, or empty contract tables prove old UI behavior.

### Legacy migration

The source names were corrected to `Customer_Class`, `Customer_Area`, and `customer_contracts`. Exact counts were profiled in the isolated read-only restore. The exact `Gedo_Financial=25,866` correction is recorded against stale metadata `25,877`; no source records were exported.

### Backend/PostgreSQL

The candidate model preserves source identity mappings, immutable historical attribution, optimistic concurrency, paginated privacy-safe search, explicit duplicate review, and narrow public contracts. It does not add schema, API, or infrastructure in this assignment.

### Frontend/UX

The future interface is Arabic RTL, desktop-first, keyboard-accessible, server-paginated, privacy-minimized, and explicit about walk-in, unresolved, forbidden, conflict, and unreconciled financial states. It uses existing shared components and does not build pages now.

### Financial integration

Customers does not own debt, payment, refunds, ledger entries, or editable balances. Mixed sign/zero/fractional source money and undecoded `Gedo_Financial` type fields block formula or credit inference.

### Security and privacy

No names, phone numbers, addresses, notes, account values, credentials, or raw customer records are committed. Customer search, duplicate review, import review, and financial summary require backend authorization and safe audit.

## Open decisions

| ID | Decision | Why it blocks implementation | Authority |
|---|---|---|---|
| D-036 | Canonical customer identity and source mapping | Determines target identity, source preservation, and historical attribution | Product + Architecture |
| D-037 | Duplicate detection, review, merge, and redirect policy | Prevents unsafe identity collapse and history loss | Product + Customers + Security |
| D-038 | Walk-in, historical sentinel, and unresolved reference contract | Prevents fake customers and wrong customer history | Product + Sales + Customers |
| D-039 | `active`/`deleted` lifecycle meaning | Prevents hiding or deleting historical customers incorrectly | Product + Operations |
| D-040 | Customer class, area, sales-man, and sale-class meaning | Prevents invented segmentation, territory, or discount rules | Pharmacy operations + Product |
| D-041 | Customer money, rate, discount, and pay-type semantics | Prevents false credit limits, debt, or price policies | CashFinancial + Product |
| D-042 | `Gedo_customers` and `Gedo_Financial` interpretation | Prevents wrong ledger direction and duplicate balance ownership | CashFinancial |
| D-043 | Contract/insurance scope and privacy policy | Empty contract/insurance evidence does not authorize a capability | Product + Security + Finance |
| D-044 | Customer search/display/export privacy boundary | Prevents unauthorized disclosure and unbounded lookup | Security + Product |
| D-045 | Historical snapshot, merge, and cutover reconciliation thresholds | Prevents source attribution loss and unexplained residuals | Migration + domain owners |

These are open recommendations only; no owner approval is manufactured.

## Acceptance checklist

- [x] Repository, architecture contract, backend/frontend skills, and relevant references reviewed.
- [x] Isolated LocalDB source verified `ONLINE` and `READ_ONLY=True` before profiling.
- [x] Exact source table names and counts profiled; stale metadata discrepancy documented.
- [x] Identity, code, contact, lifecycle, class, area, contract, insurance-like, audit, monetary, and financial-reference aggregates profiled.
- [x] Sales/return walk-in and registered attribution reconciled without raw customer data export.
- [x] Existing Customers naming/count contradiction corrected and prior claim not hidden.
- [x] CashFinancial unsupported exact-table claims corrected in the brief; customer financial evidence remains separate.
- [x] UX, backend, cross-module, migration, privacy, and reconciliation boundaries documented.
- [ ] D-036 through D-045 approved by named owners.
- [ ] Customer entities, APIs, migrations, frontend pages, and import executable implemented and verified.

## Readiness verdict

`READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`.

The discovery package is evidence-backed and navigable. Customer implementation and migration readiness remain blocked by identity/duplicate policy, sentinel contract, lifecycle meaning, credit/financial semantics, privacy authorization, and reconciliation approvals.
