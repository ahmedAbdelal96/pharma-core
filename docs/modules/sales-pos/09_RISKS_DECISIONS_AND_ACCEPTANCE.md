# Sales and POS — Risks, Decisions, and Acceptance

## Independent senior review

### Pharmacy product architecture

Sales keeps product identity, unit definition, stock, customer identity, payment, and print configuration in their owning modules. It preserves historical line snapshots and does not convert ambiguous identifiers into operational truth.

### Retail pharmacy operations

The proposed flow supports repeated scanning, fast lookup, line correction, walk-in sale, customer-required exceptions, payment review, print/reprint, and returns. It keeps integrity decisions visible without forcing the cashier to understand database internals.

### SQL Server migration

The new profile corrected the apparent 21-row detail gap: exact table counts are 39,747, all lines match headers/products, and the difference from 39,768 is stale metadata. It also corrected header completeness evidence: all exact headers lack bill number/date in this restored source but have insertion timestamps.

### PostgreSQL/backend

The candidate model uses immutable snapshots, source composite keys, in-process contracts, one owner per effect, explicit recovery, idempotency, and optimistic concurrency. It does not introduce distributed infrastructure.

### Frontend/UX

The cashier design is desktop-first RTL, keyboard/scanner-friendly, uses shared components and natural pharmacy language, and covers ambiguous product, stock conflict, payment uncertainty, print failure, permission, and concurrency states.

### Inventory integrity

Sales never deducts stock directly. Inventory validates the latest availability and unit/batch/expiry decision inside the authoritative transaction boundary. Historical sale replay is not combined with the approved Inventory opening baseline.

### Financial integration

Money-like fields and `gf_id` are preserved as evidence. CashFinancial owns tender, refund, drawer, and ledger meaning. The extreme `money_change` maximum and negative cash/total anomalies block formula adoption.

### Security and QA

Identity/Employees own actor and authorization. No legacy password or opaque permission flag is reused. No cashier/customer private data is committed. Exact-count, duplicate-effect, return-pair, and reconciliation tests are required before implementation.

## Open decisions

| ID | Decision | Why it blocks implementation | Authority |
|---|---|---|---|
| D-026 | Exact business meaning of `class`, `sale_class`, `back` | Determines lifecycle/document types | Product + pharmacy operations |
| D-027 | Walk-in/sentinel customer representation | Prevents fabricated customers and wrong credit | Customers + Product |
| D-028 | Barcode/code authority and ambiguity policy | Prevents wrong product selection | Products + Pharmacy |
| D-029 | Sale unit/conversion and fractional quantity policy | Prevents wrong stock deduction | Products + Inventory + Pharmacy |
| D-030 | Pricing/discount/total/change formula and rounding | Prevents financial divergence; `money_change` anomaly must be explained | Product + Finance |
| D-031 | Payment/tender/network/credit/split-payment scope | Prevents guessing payment from fields | CashFinancial + Product |
| D-032 | Stock concurrency/negative-stock/expiry/batch policy | Prevents double deduction and unsafe dispensing | Inventory + Pharmacy |
| D-033 | Return/refund/re-entry and duplicate-pair policy | Prevents duplicate reversal/refund | Sales + Inventory + CashFinancial |
| D-034 | Shift/drawer/close scope | No non-zero `Cash_disk_close` evidence and no verified Shift table | CashFinancial + Operations |
| D-035 | Receipt/reprint/print-failure and template snapshot policy | Prevents duplicate sales and misleading print success | Product + SystemSettings |

These are open recommendations only; no owner approval is manufactured.

## Acceptance checklist

- [x] Existing isolated analysis database verified and set `READ_ONLY=True` before profiling.
- [x] Backup set `FILE=2` and logical files verified from backup metadata.
- [x] Reusable aggregate Sales/POS SQL script created and executed successfully.
- [x] Bounded guarded Sales/POS profile revalidated on 2026-11-24 with 10 aggregate result sets and no source-row output.
- [x] Exact source counts versus stale metadata counts documented.
- [x] The 21-row apparent detail gap reconciled to metadata discrepancy, with 0 orphan details in the exact scan.
- [x] Customer sentinel distribution, unit/quantity, price/payment-like, return, and financial-reference findings documented.
- [x] No raw private customer/invoice/financial records committed.
- [ ] Owner decisions D-026 through D-035 approved.
- [ ] Sales/POS implementation and real PostgreSQL/API/frontend verification executed.

## Readiness verdict

`READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED`.

The study is coherent and evidence-backed, but Sales/POS must not be implemented until high-impact business rules for units, prices, payments, customer credit, stock concurrency, returns, shifts, and printing are explicitly approved.
