# Inventory Backend, Database, and Cross-Module Contracts

| Field | Value |
|---|---|
| Status | MODERN OPERATIONAL CONTRACT IMPLEMENTED — LEGACY CUTOVER GATED |
| Architecture | Single ASP.NET Core modular monolith, one DbContext, PostgreSQL source of truth, typed in-process contracts |
| Implementation status | Read model plus modern opening activation, exact movements/balances, count posting, paired transfers, return/reversal guards, audit, idempotency, and explicit legacy 422 decision gates implemented |

## Implemented foundation and gated target design

The delivered Inventory slice uses the public ProductsCatalog reader contract for paginated product identity and approved packaging snapshots. The modern approved path changes balances only inside Inventory transactions; legacy evidence remains preserved and non-postable.

| Concept | Ownership and candidate data | Constraints/notes |
|---|---|---|
| StoreLocation | Inventory-owned store ID, source mapping, code/names, lifecycle | Preserve source `Stores.store_id`; branch meaning remains open |
| StockIdentity | Product ID, store ID, approved unit, optional expiry/batch grouping | Unique identity only after batch/unit policy; source counter is opaque |
| StockMovement | Signed exact rational quantity plus optional numeric display, source reference, reason/type, actor, original unit, packaging snapshot, posted/reversed state | Immutable; idempotent; no unowned generic transaction engine |
| StockBalance | Derived/transactionally maintained quantity projection and as-of metadata | Never manually written by Purchases/Sales or Reports |
| LegacyStockSnapshot | Source table/key, quantity raw/normalized, store/product/counter, expiry, prices, source timestamp, run ID | Migration evidence; never replayed as a movement automatically |
| StockAdjustment | Approved correction intent/result, reason, before/after, approval, movement reference | Writes through Inventory movement boundary |
| StockCount | Count session/line, expected snapshot, counted quantity, variance, approval | Concurrency and partial count policy open |
| StockTransfer | Source/destination stores, lines, paired movements, optional in-transit state | Modern active-store pairs post atomically; legacy branch scope remains gated |
| ShortageRecord | Source ID, product/store/vendor raw keys, amount, notes, status, resolution | Unmatched keys retained; no invented Product/Supplier FK |

Use a new PostgreSQL application identity plus `(source_system, source_table, source_id)` mapping. Store the authoritative exact rational as canonical numerator/denominator text; use nullable `numeric(38,18)` only when the exact result is representable at the approved operational scale. The source `decimal(18,3)` remains evidence, not a universal rule for float fields.

## Integrity and performance

- Modern posting enforces positive/zero/negative rules at the Inventory boundary: no negative resulting balance, signed Adjustment only, and positive Receipt/Sale/Return/Transfer quantities. Invalid legacy values are staged/rejected, not silently rounded.
- Use foreign keys for approved target identities, unique source mappings, and idempotency keys; do not copy absent legacy FKs blindly.
- Use concurrency tokens or transactional row locking for balance posting according to measured PostgreSQL behavior.
- Keep movement posting short and transactional; do not call remote systems inside it.
- Index stable filters: store/product, normalized product reference, expiry/batch status when approved, movement source reference, and as-of ordering. Measure with realistic data before adding advanced search/cache.
- Use no-tracking projections and SQL pagination for stock/history views; do not load all 9,692+ records into the client.
- Keep audit/reconciliation evidence queryable without exposing full raw pharmacy data to ordinary users.

## Cross-module public contracts

### ProductsCatalog → Inventory

Inventory may call public in-process readers to resolve product identity and retrieve the immutable approved-packaging snapshot. ProductsCatalog does not write stock, balance, batch, or expiry. An unresolved product/unit returns an explicit validation result, not a default. Packaging conversion is exact and remains a reference calculation; it is not a stock posting operation.

The current implementation uses `IProductPackagingReader.GetApprovedSnapshotAsync` and exposes `approvedPackaging` on stock detail. It never copies ProductsCatalog packaging entities or creates a second converter. Draft creation or packaging approval cannot mutate inventory quantities; operational consumers read the approved snapshot only. Stock list reads come from Inventory positions/balances and never aggregate mixed scope implicitly.

The Inventory foundation uses `IProductsCatalogReader` for product identity and active `UnitDefinition` rows for stock identity creation. It stores source tuples and opaque legacy `counter_id` evidence, but never promotes `counter_id` to a batch. It does not duplicate packaging conversion. Any future posting must receive the approved packaging snapshot and preserve its version/conversion outcome in the movement record.

### Purchases → Inventory

Purchases submits an immutable posting intent containing purchase document/line source ID, product identity, store, approved unit, accepted quantity, expiry/batch evidence, and idempotency key. Inventory returns validated/posted/rejected/conflict state and its movement reference. Purchase returns submit signed reverse intents with original document/line reference. Supplier price and financial totals remain Purchases/CashFinancial concerns.

### Sales/POS → Inventory

Sales asks for availability using product/store/unit/optional expiry-batch scope, then submits one idempotent deduction intent at posting. Inventory returns authoritative availability and posted movement reference. Reservation is not added unless a measured concurrency requirement exists. Returns submit a validated reverse/re-entry intent; eligibility is not inferred from product identity.

### CashFinancial → Inventory

Inventory can expose approved quantity/cost/valuation inputs only when valuation is defined. CashFinancial owns financial posting and does not maintain a second stock balance. A money field in legacy stock rows is not proof of accounting authority.

### Reports → Inventory

Reports reads current/as-of balance, movement history, expiry, shortage, and reconciliation facts with explicit freshness/date basis. It cannot update or independently recalculate stock. Historical reports must distinguish legacy snapshot, reconstructed movement, and target-posted facts.

## Consistency boundary

The owning module posts its document and Inventory effect under a realistic transaction boundary only when both use the same PostgreSQL database and failure semantics are approved. Otherwise use explicit pending/recovery state and idempotent retry. Do not claim distributed atomicity, and never let a successful response imply stock posted when only the sale/purchase document was saved.

## API and security posture

If endpoints are approved later, they use `/api/<module>`, direct DTOs, existing ProblemDetails/correlation behavior, backend authorization, bounded pagination, and no EF entity exposure. Permissions for viewing, adjusting, counting, transferring, and migration evidence are separate product decisions. Frontend visibility never grants stock authority.
