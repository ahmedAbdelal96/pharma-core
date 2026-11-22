# Inventory Risks, Decisions, and Acceptance

| Field | Value |
|---|---|
| Status | SAFE FOUNDATION IMPLEMENTED — OPERATIONAL POSTING GATED |
| Review lenses | Pharmacy operations, product, inventory, SQL Server migration, PostgreSQL/backend, frontend/UX, security, QA/reconciliation |
| Evidence limitation | Historical aggregate Inventory profiler completed on 2026-11-18; current guarded SQL validation is not executable on this machine; semantic operation, batch, movement-completeness, and owner-policy decisions remain bounded/open |

## Independent senior review findings

### Pharmacy product/operations

The proposed workflows support الرصيد, النواقص, الجرد, التحويل, المرتجعات, and الصلاحية without claiming that the legacy system behaved the same way. The design intentionally avoids automatic FEFO, expiry blocking, negative stock, or unit conversion until owner decisions exist.

Owner behavioral evidence confirms the expected reference-unit presentation concept. That evidence supports a display/reference decomposition only; it does not approve raw-quantity rewriting, rounding, operational conversion, or stock posting.

### Inventory architecture

Inventory is the single future writer of stock quantities. A balance projection plus immutable movements is coherent for new operations, while legacy `Product_Amount` is treated as snapshot evidence until proven otherwise. No universal transaction engine or second product stock table is introduced.

### Migration/database

The highest data risk is double-counting a snapshot and incomplete old/new history. The safe migration default is an auditable opening snapshot/baseline plus preserved historical evidence. Quantity/sign/expiry distributions are now profiled; duplicate stock keys, operation codes, parent links, and business semantics still require review.

### Backend/security

Future posting contracts are typed in-process and backend-authoritative. Idempotency, concurrency, authorization, audit, and safe ProblemDetails are required. Frontend visibility cannot authorize adjustments or transfers.

### Frontend/UX

The UX distinguishes current stock, historical quantity, and legacy snapshot; shows unit/expiry context; handles insufficient stock, conflicts, unresolved units, permission, error, and filtered-empty states; and uses natural Egyptian pharmacy terms with RTL mixed-direction isolation.

### QA/reconciliation

The acceptance model requires exact source-row accounting, per-stock-identity reconciliation, no unexplained defaults, deterministic reruns, and explicit unresolved namespaces. Application tests are not a substitute for legacy quantity reconciliation.

## Open owner decisions

| ID | Decision | Current safe position | Owner |
|---|---|---|---|
| INV-D01 | Is `Product_Amount` a current balance/snapshot? | Technical treatment closed as snapshot candidate only; authoritative/current/batch meaning still needs owner confirmation | Pharmacy operations + Inventory |
| INV-D02 | Is there a complete movement ledger? | Technical treatment closed: not proven; do not replay change/update tables | Inventory + Migration |
| INV-D03 | Future quantity source of truth | Inventory movements plus derived balance; one approved legacy baseline at cutover | Architecture + Inventory |
| INV-D04 | Quantity precision and negative stock | Technical preservation rule closed: raw text/decimal evidence only; operational scale and negative policy require approval | Pharmacy owner + Inventory |
| INV-D05 | `counter_id` meaning | Technical treatment closed as opaque evidence; business meaning remains unverified | Inventory + Pharmacy operations |
| INV-D06 | Base/purchase/sale units and conversions | Shared target converter is technically defined; legacy source mapping and posting permission require approval | Products + Inventory + Purchases + Sales |
| INV-D07 | Batch and expiry model | Expiry evidence exists; batch ID not evidenced; alternatives remain open | Pharmacy owner + Inventory |
| INV-D08 | Expiry thresholds/FEFO/blocking | Not approved by discovery; owner/legal decision required | Pharmacy owner |
| INV-D09 | Store/branch/transfer scope | Two Stores rows; active/branch meaning and transfer behavior open | Product + Architecture |
| INV-D10 | Shortcoming namespaces | Technical treatment closed: preserve raw keys and explicit unmatched state; owner decides final reconciliation of 3,983 product candidates and vendor candidates | Inventory + Migration |
| INV-D11 | Return-to-stock eligibility | Must reference original line/batch/unit where reliable; exception path otherwise | Sales/Purchases + Inventory |
| INV-D12 | Cutover and late legacy transactions | Freeze/timestamp and late-delta policy required | Product + Migration + Operations |

Central register entries D-016 through D-018 mirror the product-wide decisions that affect other domains.

## Acceptance checklist

- [x] Exact inventory table names and row counts are tied to authoritative evidence.
- [x] Product/store candidate joins and Shortcoming anomalies are preserved without invented matches.
- [x] Snapshot versus movement uncertainty is explicit; no purchase-minus-sale reconstruction is assumed.
- [x] `counter_id` is not promoted to batch identity.
- [x] Unit vocabulary, product packaging, stock base unit, purchase/sale units, and transaction quantity are separated.
- [x] Proposed Inventory source of truth prevents duplicated balances across modules.
- [x] Workflows cover stock, receiving, sales issue, returns, expiry, adjustments, counts, opening, transfer, shortages, and history.
- [x] UX architecture covers RTL, scanner/keyboard, permissions, conflict, insufficient stock, and historical/snapshot distinction.
- [x] Migration defines source keys, snapshot baseline, preserves history, rejects, idempotency, and quantitative gates.
- [x] Required aggregate quantity/sign/expiry profiling is executed; remaining semantic follow-up is explicitly listed and reviewed as open.
- [ ] Owners approve quantity/unit/negative-stock policy.
- [ ] Owners approve batch/expiry/return/FEFO policy.
- [ ] Owners approve cutover and late-transaction policy.

## Readiness statement

`SAFE FOUNDATION IMPLEMENTED — OPERATIONAL POSTING GATED` means the PostgreSQL schema, explicit draft/count evidence workflows, API contracts, permissions, idempotency, concurrency handling, and regression coverage exist. It does not mean production Inventory posting is authorized: INV-D03, INV-D04, INV-D06, INV-D07, INV-D08, INV-D09, INV-D11, and INV-D12 remain owner/migration gates.

## 2026-11-22 technical integrity corrections

- `StockIdentity` now separates the modern operational uniqueness key from `SourceIdentityKey`; distinct legacy `Product_Amount` source rows cannot overwrite one another merely because their current dimensions match. `counter_id` remains opaque evidence.
- Inventory AsNoTracking reads retrieve `xmin` through explicit projections, and count-session detail retrieval is server-paged. These are implementation safeguards, not approvals of posting policy.
- Same-payload opening-baseline retries are canonical-payload checked; concurrent unique-key races produce one committed draft and a safe `409` for the competing request. A changed payload remains `409`. No balance-changing behavior is enabled.
- Legacy SQL Server semantic validation remains `NOT RUN` until the dated backup can be restored into an isolated read-only SQL Server/LocalDB instance with the guarded validation script.
