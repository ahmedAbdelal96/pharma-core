# PharmaCore Migration and Cutover Readiness Matrix

**Status:** `ARCHITECTURE BASELINE — READY FOR OWNER REVIEW`
**Scope:** 113-table legacy replacement path; no staging, rehearsal, or production cutover has executed

## Readiness stages

| Stage | Required evidence | Current status | Missing gate / owner |
|---|---|---|---|
| 1. Source inventory | Exact 113-table inventory, one disposition, sensitivity, candidate owner, blockers | **READY** — 113/113; 57 preserve, 32 transform, 24 defer | Owner accepts dispositions and ambiguous ownership |
| 2. Source provenance | Approved backup identity, isolated LocalDB, `ONLINE`, `READ_ONLY`, schema/profile digest | **PARTIAL** — aggregate profilers verified exact isolated restore | Formal source-lineage ID and retention policy |
| 3. Domain mapping | Every relevant field/key/relationship classified and mapped/preserved/rejected/deferred | **PARTIAL** — module studies exist; many semantic decisions OPEN | Product, Inventory, Finance, Identity, Operations owners |
| 4. Stable source identity | Source lineage/record identity separate from snapshot, observations, mapping, target, attempts, effects | **DESIGNED** — contract corrected in this review | Implemented constraints and collision tests |
| 5. Staging | Restricted staging, run manifest, typed/domain staging, masking, reject reasons | **NOT IMPLEMENTED** | LegacyImport implementation slice and security review |
| 6. Deterministic mapping | Immutable mapping versions, key collision rules, retry/idempotency, changed-row observations | **DESIGNED / NOT EXECUTED** | Sanitized fixtures and replay tests |
| 7. Domain promotion | Receiving module validates and owns target facts/effects; no importer direct writes | **DESIGNED** | Implement each receiving module and public contract |
| 8. Reconciliation | Count/key/reference/semantic/effect/financial checks with accepted thresholds | **PARTIAL** — aggregate evidence only | Domain target data and approved tolerances |
| 9. Rehearsal | Isolated PostgreSQL target, full run, rejects, approvals, restart, recovery, evidence | **NOT EXECUTED** | Owner approvals, implementation, sanitized rehearsal |
| 10. Production approval | Final snapshot/watermark, manifest digest, cutover artifact, separation of duties | **DESIGNED / NOT APPROVED** | D-100/D-113 and operational freeze policy |
| 11. Activation and hypercare | Health checks, read/write switch, monitoring, late-change handling, named recovery owner | **NOT EXECUTED** | Cutover runbook, monitoring, support ownership |
| 12. Cutover completion | Reconciliation sign-off, accepted exceptions, evidence retention, legacy read-only boundary | **NOT READY** | All prior gates |

## Domain readiness

| Domain | Verified evidence | Safe to implement bounded feature? | Migration blocker |
|---|---|---|---|
| Identity/Employees | 5 employees, 8 jobs, 2,065 login history, actor joins, no password reuse | **Yes, secure foundation only** | Owner account/session/password/EMP_CONTROL decisions |
| System Settings | `co_inf` one row and settings evidence; browser printing direction | **Yes, bounded configuration** | Field semantics, protected bootstrap, store scope |
| Products/Catalog | 33,551 products, units/companies/barcode evidence | **Not yet** | Duplicate/barcode/unit/conversion decisions |
| Inventory | 9,692 snapshot, 55,465 changes, exact aggregate distributions | **Not yet** | Baseline, batch/expiry, counter, negative stock, unit policy |
| Purchases | 811 headers/13,555 lines, returns and supplier evidence | **Not yet** | Unit/bonus/totals, posting, returns, supplier/company policy |
| Sales/POS | 24,656 headers/39,747 lines, 1,183 returns, walk-in evidence | **Not yet** | Tender, stock effect, date, return/refund, receipt policy |
| Customers | 25 customers, 40 registered sale links, walk-in sentinel evidence | **Bounded identity only** | Duplicate/credit/balance/privacy decisions |
| CashFinancial | 25,866 financial evidence rows, ambiguous codebook | **Payment boundary only** | Codebook, balances, opening-balance and posting policy |
| Reports | Metric dictionary and read boundary | **Operational source counters only** | Date basis, financial metrics, target contracts |
| LegacyImport | Complete discovery package, no code | **No production import** | All rehearsal/cutover gates and owner approval |

## No-go conditions

- A source lineage cannot be proven or a source key collides without an approved resolution.
- A mapping version changes after approval without a new attempt/evidence package.
- A staging/retry path can create a second target entity, stock movement, payment, refund, or balance effect.
- A domain cannot explain every accepted, transformed, rejected, deferred, and preserved source row.
- Financial direction, opening balance, date basis, or return effect is inferred from names, totals, or `gf_id` alone.
- Credentials, raw sensitive records, or real pharmacy data appear in logs, fixtures, Git, or operator exports.
- Rehearsal is mistaken for production approval, or activation occurs without the run-bound approval artifact.
- Recovery requires deleting history, reusing a run ID, or resetting a populated identity/target database.

## Required evidence before final cutover

1. Owner-approved mapping decisions for product/unit/stock, employee/account, customer/sentinel, purchase/sale/return, payment, financial history, store scope, and late records.
2. Implemented and tested source lineage/record identity and unique constraints.
3. Full sanitized staging and domain promotion rehearsal with reproducible evidence.
4. Reconciliation report covering every 113-table disposition and each critical domain.
5. Approved cutover artifact bound to final snapshot, watermark, manifest digest, target environment, expiry, and two distinct identities.
6. Tested pre-activation rollback and post-write forward recovery with named operators.
7. Legacy source freeze/read-only procedure, hypercare monitoring, support ownership, and evidence retention.
