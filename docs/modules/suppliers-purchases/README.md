# Suppliers and Purchases Module

Shortage preparation opens the existing purchase draft form, keeps supplier price blank for operator entry, and links the saved draft line back to Inventory by stable shortage/document/line IDs. Drafts do not affect stock or supplier balances until the normal receipt workflow is posted.

| Field | Value |
|---|---|
| Purpose | Evidence-led discovery for الموردين وشركات التوزيع وفواتير المشتريات ومرتجع المشتريات |
| Status | MODERN PURCHASING IMPLEMENTED — HISTORICAL PURCHASE EVIDENCE IMPORTED WITHOUT STOCK OR FINANCIAL POSTING |
| Owning domain | Suppliers/Purchases |
| Evidence date | 2026-11-18 |
| Source authority | [legacy schema](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [legacy data quality](../../database/legacy-data-quality.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md) |
| Analysis database | `PharmaCoreLegacyAnalysis_20261117` — isolated LocalDB, `READ_ONLY` |
| Open decisions | D-019 through D-025 in the [decision register](../../decisions/DECISION_REGISTER.md) |

## Scope and readiness

The modern purchasing backend and frontend are implemented under `Modules/SuppliersPurchases/`. Legacy purchase headers, detail lines, returns, and their complete raw snapshots are imported to Purchases-owned historical evidence tables. These read-only records are visible from the Purchases archive and never enter modern receipt, stock, payable, or payment workflows. The legacy evidence package remains authoritative for unresolved fields and mapping review.

The approved dated backup was inspected through `RESTORE HEADERONLY` and `RESTORE FILELISTONLY`. Backup set `FILE=2` was restored once to the isolated analysis database above, and the database was set read-only. No source records, invoice text, supplier contacts, credentials, or production connection strings were committed.

The historical evidence import is complete for the selected backup: 811 purchase headers, 13,555 purchase lines, 3 return headers, and 61 return lines. It preserves all raw values and mapped supplier/store/product identities. Purchase units are absent from the source schema; `counter_id` remains opaque, so all 13,616 lines are flagged `PurchaseUnitUnverified`. Return links to original purchases are not inferred. Three temporary headers and 79 lines remain staged separately. New modern purchases continue to require explicit unit and packaging selection; CashFinancial is not implemented.

## Study package

- [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md) — exact tables, columns, keys, joins, aggregate profiling, and evidence classifications.
- [`02_SUPPLIER_COMPANY_IDENTITY.md`](02_SUPPLIER_COMPANY_IDENTITY.md) — `Vendor`, `Companys`, `Gedo_Vendors`, `Product_Vendor`, and `Products` ownership.
- [`03_PURCHASING_REQUIREMENTS_AND_WORKFLOWS.md`](03_PURCHASING_REQUIREMENTS_AND_WORKFLOWS.md) — supplier and purchase workflows, states, permissions, and recovery.
- [`04_PURCHASE_LINE_COMMERCIAL_AND_UNIT_SEMANTICS.md`](04_PURCHASE_LINE_COMMERCIAL_AND_UNIT_SEMANTICS.md) — quantities, units, packaging, prices, discounts, bonus, expiry, and totals.
- [`05_RETURNS_AND_CROSS_MODULE_POSTING.md`](05_RETURNS_AND_CROSS_MODULE_POSTING.md) — purchase returns and Inventory/CashFinancial boundaries.
- [`06_UX_ARCHITECTURE.md`](06_UX_ARCHITECTURE.md) — desktop-first Arabic RTL purchasing experience without implementation pages.
- [`07_BACKEND_POSTGRESQL_AND_CONTRACTS.md`](07_BACKEND_POSTGRESQL_AND_CONTRACTS.md) — candidate target concepts, constraints, contracts, authorization, and idempotency.
- [`08_MIGRATION_AND_RECONCILIATION.md`](08_MIGRATION_AND_RECONCILIATION.md) — deterministic mappings, rejects, reruns, cutover, and reconciliation gates.
- [`09_RISKS_DECISIONS_AND_ACCEPTANCE.md`](09_RISKS_DECISIONS_AND_ACCEPTANCE.md) — independent review, unresolved decisions, acceptance checklist, and readiness.

## Ownership boundary

Purchases owns supplier master records, supplier-product commercial relationships, purchase documents, purchase-line historical snapshots, return documents, and the explicit intent to post. Products owns canonical الصنف identity and approved packaging definitions. Inventory owns stock identity, movements, current balances, expiry/batch availability, and stock reconciliation. CashFinancial owns approved payable/cash effects. Reports consumes reconciled facts and never recalculates stock or money independently.

### Implemented modern contract

- `Draft → Review → Approved → Receiving → Posted` is the purchase lifecycle; posting a draft, review, or approval does not touch Inventory.
- Receipt posting calls the existing Inventory service only. The purchase module never writes stock balances or implements a second converter. Receipt and return lines retain the selected unit, exact quantity text, stock identity, and source-line attribution.
- PostgreSQL advisory locking serializes receipt/return eligibility and cumulative quantity checks per purchase document. Inventory idempotency keys remain the database-authoritative movement boundary; a failed effect leaves an explicit `PostingFailed` record for recovery rather than a false `Posted` state.
- Return lines require a posted original receipt line and matching stock identity/unit/original Inventory movement. Cumulative returns cannot exceed the original posted receipt quantity.
- `Supplier` and legacy `Vendor`/`Companys` are not merged. Legacy source fields are preserved as evidence fields only; no legacy row creates stock or financial effects.
- API money is calculated server-side with decimal precision. Exact decimal quantity text is validated with `ExactRational`; values that cannot be represented under the approved operational decimal scale are rejected instead of rounded. Financial status stays `FinancialPostingPending`.

## Frontend handoff contract

The Purchases screen has separate tabs for new operational documents and the imported historical archive. Archive filters include supplier, source document kind, date range, and document/source identifier. Details show the preserved source JSON and mapping review. Historical documents are always labeled unposted and are not actionable as operational purchases.

The backend exposes bounded contracts for the first frontend slice:

- `GET /api/suppliers`, `GET /api/suppliers/{id}`, and `GET /api/suppliers/{id}/products` are server-paged reads. Supplier and association updates require the returned `concurrencyToken`; stale tokens are conflicts.
- `GET /api/purchases` is a bounded header list without eager-loaded lines. `GET /api/purchases/{id}` returns detail, line received/outstanding/returnable quantities, the approved packaging snapshot, receipt/return counts, and a purchase `concurrencyToken`.
- `PUT /api/purchases/{id}` edits Draft only and resolves the current approved ProductsCatalog packaging again; client packaging IDs, versions, and JSON snapshots are never authoritative. `POST /api/purchases/{id}/cancel` is allowed only before receiving/posting and uses the concurrency token.
- Receipt and return collections are paged, with detail routes and receipt recovery at `POST /api/purchases/{id}/receipts/{receiptId}/recover`.

Trusted receipt/return posting uses the typed Inventory boundary and narrow `inventory.purchase.receive` / `inventory.purchase.return` permissions. The generic Inventory movement endpoint still requires `inventory.stock.adjust`; an arbitrary caller cannot spoof `sourceModule=Purchases`. A first trusted receipt may establish an Inventory-owned exact zero balance for a modern stock identity without fabricating an opening baseline. It cannot establish a Legacy identity or bypass approved packaging/unit validation.

Quantity request/response values are decimal strings. `ExactRational` is authoritative and React must not calculate them through JavaScript `number` arithmetic. Money is server-calculated. `PostingFailed` is recoverable with the same canonical idempotency payload; permission denial returns 403 after the failed state is persisted. Receipts and returns remain `FinancialPostingPending` because CashFinancial is not implemented.

## Evidence and safety rules

- Preserve `(source_system, source_table, source_id)` for every migrated source object.
- Do not merge `Vendor` and `Companys` by name, phone, or code without an approved verified relationship.
- Do not convert `Purchase_details.amount` or `bouns` into علبة/شريط/قرص without verified unit evidence.
- Do not decode `class`, `back`, `sell_back`, `gf_*_type`, or similar flags by their names.
- Do not post stock or money from an import row that has unresolved product, unit, store, actor, return, or financial semantics.
