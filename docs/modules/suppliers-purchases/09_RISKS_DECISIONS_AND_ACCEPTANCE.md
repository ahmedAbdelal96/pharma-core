# Suppliers and Purchases — Risks, Decisions, and Acceptance

## Independent senior review

### Pharmacy product architecture

The design keeps supplier, manufacturer/company, product identity, stock, and finance as separate concepts. It does not promote a polished purchase screen over unresolved unit and posting semantics.

### Purchasing operations

The proposed flow reflects a real pharmacy sequence — اختيار المورد, إدخال الفاتورة, استلام البضاعة, مراجعة الأصناف, اعتماد, and مرتجع مشتريات — while clearly marking receiving and approval as proposed because the legacy schema does not prove them.

### Legacy SQL Server analysis

The restored evidence confirms complete parent/child purchase and return joins, but also exposes composite/non-global detail IDs, one duplicate bill number, absent order links, partial financial references, fractional quantities, and header arithmetic discrepancies. These are migration gates, not implementation details to hide.

### PostgreSQL/backend

The future design fits one modular monolith and one DbContext. It uses immutable snapshots, idempotent effect references, explicit recovery, source IDs, and backend-owned calculations without speculative infrastructure.

### React/product UX

The UX is desktop-first RTL and keyboard-oriented, uses natural Egyptian pharmacy language, separates raw source evidence from approved normalized values, and covers loading/empty/error/permission/conflict/unsaved states without creating pages now.

### Inventory integration

Only Inventory posts stock. Purchase rows and returns do not imply stock effects. Unknown unit, expiry/batch, or quantity semantics block posting.

### Financial integration

`Gedo_Financial`, `Gedo_Vendors`, `gf_id`, and monetary fields remain accounting-unknown. CashFinancial owns payable/payment/credit interpretation and reconciliation.

### Security and QA

No legacy password reuse, no unverified permissions, no default actor mapping, no raw private data in repository, and no successful migration claim without aggregate reconciliation evidence.

## Open decisions

| ID | Decision | Why it blocks implementation | Required authority |
|---|---|---|---|
| D-019 | `Vendor` versus `Companys` roles | Prevents incorrect supplier/manufacturer merge | Product + pharmacy owner |
| D-020 | Meaning of `Purchase_details.amount` and `bouns` | Prevents wrong stock quantities | Pharmacy operations + Inventory |
| D-021 | Packaging/conversion and quantity precision | Prevents box/strip/tablet drift | Products + Inventory |
| D-022 | Header/line pricing, discount, charge, tax-like, and total formulas | Prevents money reconciliation errors | Product + Finance owner |
| D-023 | Purchase posting lifecycle and partial receiving | Prevents duplicate or partial effects | Product + Operations + Architecture |
| D-024 | Return linkage, returnable quantity, and unlinked historical returns | Prevents fabricated reversals | Purchasing + Inventory + Finance |
| D-025 | Interpretation of `Gedo_Vendors`/`Gedo_Financial` references | Prevents guessed payables/payments | CashFinancial owner |

These IDs are proposed/open and do not manufacture owner approval.

## Acceptance checklist

- [x] Approved backup metadata inspected; set `FILE=2` verified before restore.
- [x] Isolated LocalDB database restored once and set `READ_ONLY`.
- [x] Aggregate profiling script is reusable and contains no source-record export.
- [x] Required supplier, company, purchase, return, order, product, stock, store, employee, and financial tables are classified.
- [x] Observed joins, key quality, quantities, prices, discounts, expiry, flags, actors, totals, and financial reference coverage are documented.
- [x] No unverified unit conversion, batch interpretation, payment inference, or stock posting is proposed as fact.
- [x] Historical purchase/return evidence is imported, source-keyed, idempotent, and read-only in Purchases.
- [x] Temporary purchase rows remain staging evidence; no legacy stock or financial side effects are posted.
- [x] Backend integration coverage verifies archive reads, idempotent import, and the modern purchase/receipt workflow in disposable PostgreSQL.
- [ ] Remaining stock-unit conversion, original return-link, total formula, Vendor/Companys role, and Gedo financial semantics approved for any future operational posting.

## Readiness verdict

`HISTORICAL PURCHASE ARCHIVE READY` for the selected local backup. The archive preserves unresolved business semantics and does not authorize stock, payable, or payment posting. Remaining owner decisions apply only to future normalized operational/cutover effects, not to storing and browsing the raw historical documents.
