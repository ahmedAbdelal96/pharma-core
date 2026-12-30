# Inventory module

Inventory owns the future stock source of truth. The delivered backend foundation persists store locations, stock identities, immutable movements, opening-baseline drafts, count sessions, legacy snapshots, and explicit reconciliation state. Modern synthetic identities support approved opening activation, receipts, sales, exact adjustments, counts, transfers, returns, and reversals. Legacy evidence remains fail-closed behind the unresolved decisions listed in `docs/modules/inventory/10_OWNER_DECISION_PACKAGE_2026-11-22.md`.

The module depends on ProductsCatalog only through `IProductsCatalogReader`. It does not reference ProductsCatalog entities, private services, or legacy database connections. Modern posting requires an approved packaging snapshot, active modern stores, and an approved opening balance; legacy identities and unresolved batch/unit mappings are not silently promoted. Return eligibility and cumulative returned quantity are evaluated inside the PostgreSQL posting transaction after locking the original movement row; an original sale/receipt with an active attributed return cannot be reversed until that return is reversed.

The current installation is one pharmacy, not a branch network. `StoreLocation.IsPrimary` identifies the single pharmacy-wide POS store. PostgreSQL enforces at most one primary store with a unique partial index and prevents a non-active store from being primary with a check constraint. The first modern store activated in an installation becomes primary when none exists; changing it requires the authorized `POST /api/inventory/stores/{id}/set-primary` workflow. Other active locations remain valid internal stock locations and are not POS branches. Branch semantics remain deferred until the legacy scope decision is approved.

The existing read route is `/inventory/stock` and uses `inventory.stock.view`. It reads the Inventory store/balance model and supports a store filter without aggregating different units, batches, or expiries. Backend-only core routes are documented in `docs/modules/inventory/09_BACKEND_API_AND_FRONTEND_HANDOFF.md`. A missing opening balance is represented by a nullable quantity and explicit evidence/reason fields; an established repeating balance is represented as exact rational text such as `2/3`, never as `null` or `0`. Responses also expose numerator/denominator, optional finite decimal, and packaging display where an approved snapshot is available. Modern stock identities require the unit to be present in the product's approved packaging snapshot; legacy identities retain source evidence and remain unresolved. Legacy source identity is the complete `(source_system, source_table, source_id)` tuple; `counter_id` is preserved evidence and is never a batch substitute. Quantities crossing the API boundary are invariant decimal strings; no silent rounding is allowed. Count sessions have permission-protected list/detail retrieval routes, bounded server-side line paging, and their approval posts exact variance once.

Inventory read endpoints retrieve PostgreSQL `xmin` explicitly with `Select(EF.Property<uint>(item, "xmin"))` (or an equivalent projection that includes the entity and token). The provider token is model-only; no physical `xmin` column may be created. Opening-baseline retries use the database idempotency key as a hard duplicate boundary and return `409` for an existing or competing key without leaving tracked pending entities, duplicate audit records, or stock effects.

## Shortages and replenishment (R5)

`ProductStoreMinimumStock` is an optional product/store threshold in one approved sellable packaging unit. Products with no row do not generate automatic alerts. Sellable stock is read through Inventory's eligibility rules; absent opening evidence, unresolved identities, or invalid packaging remain `Unknown`, never zero. Expired and inactive-store positions do not count toward available quantity. Automatic suggestions stay informational until the operator accepts them as a manual shortage. Manual requests are idempotent and permit only one pending record for a product/store/unit. Resolve is a reasoned, audited action. Purchase links retain draft line identity and exact converted quantity in the shortage unit; they never post stock or financial effects. Receiving reduces the live remaining requirement through current sellable stock, without automatically resolving partially filled requests.

## Owner count, FEFO and purchase-receipt safety

- Count sessions carry `kind` (`Random` | `Full`). Creating a full count captures its scope in `stock_count_scope_products` (active products plus products with a modern position in the store). `GET /api/inventory/count-sessions/{sessionId}/products/{productId}` returns expected stock grouped by expiry/batch across packaging units, exact reference-unit totals, natural-unit choices and a `fingerprint`. `POST .../products/{productId}/post` accepts mixed natural-unit components per expiry/batch line (zero allowed, expiry editable), posts that one product immediately while the session stays open and sales keep running, and is idempotent by key. If stock changed since the read it returns `409` with `currentProduct` (the refreshed snapshot) instead of failing the session. `POST /api/inventory/count-sessions/{sessionId}/complete` completes a random count with at least one posted product, or a full count only when every scope product was counted. Each posted product writes a `stock_count_items` row, per-line before/after evidence, adjustment movements linked by `stock_count_item_id` with exact balance before/after, and one audit event. An expiry/batch correction pairs surplus with deficit and transfers cost layers (converted across units) as far as layers exist; remaining shrinkage releases cost and remaining found stock gets an explicit unknown-cost layer.
- Sales FEFO contract: `IInventoryCoreService.PostFefoSaleAsync` / `PostFefoSalesAsync` allocate exact quantities earliest-expiry first across proven, non-expired positions (Verified / ExpiryOnly / Absent-for-non-tracked only), splitting across batches and units, under per-(store, product) advisory locks plus ordered identity/balance row locks. Insufficient sellable stock is a conflict with no partial posting. Each returned slice carries movement id, expiry/batch and exact sale-unit/reference quantities for `SaleLineStockAllocation` persistence. Movement keys are `{idempotencyKey}:{stockIdentityId}`; replaying the same request returns the original slices.
- Purchase receipt/return posting never trusts a supplied stock identity by id: Inventory re-derives expected product/store/unit/expiry/batch from the persisted purchase, receipt/return and original lines, cross-checks caller expectations, and validates the identity inside the posting transaction. Receiving identity classification is `Verified` with a batch, `ExpiryOnly` with expiry and no batch, and `Absent` only for non-expiry-tracked products with neither; an expiry-tracked product without expiry is rejected, never classified `Absent`. There is no trusted-operator branch: sale/receipt/return postings always require a proven identity, expired stock cannot be sold or received into available stock, while purchase returns of expired stock and quarantine/rejected customer returns remain possible.
- `GET /api/inventory/movements` accepts `catalogProductId` (and `actorUserId`) and returns product/unit/actor names, expiry, batch and exact balance before/after per movement.

### Count/movements JSON aliases (frontend contract)

The count screen consumes these names directly (no client normalization), so
the API emits them alongside the canonical fields:

- GET count product: `expiryTracked` (=`isExpiryTracked`),
  `expectedFingerprint` (=`fingerprint`), `primaryIdentifier`, `storeNameAr`,
  `alreadyCounted`, `countedAtUtc`, `countedByName`,
  `expectedTotalQuantityText`/`expectedTotalQuantityDisplay`,
  `lines[].stockIdentityId` (first identity of the expiry/batch dimension,
  full set in `lines[].stockIdentityIds`), `lines[].expectedQuantityText`
  (always a string; `"0"` with `hasUnestablishedBalance=true` when the
  expected balance is not established) and `lines[].expectedQuantityDisplay`.
- POST count product accepts `lines[].stockIdentityId` (singular, nullable)
  as an alias merged with `lines[].sourceStockIdentityIds[]`; the identity
  must belong to the product/store and identifies its whole expiry/batch
  dimension (remaining identities of that dimension are implied).
- POST count product response: `productNameAr`, `countedByName`,
  `beforeTotalQuantityDisplay`, `afterTotalQuantityDisplay`,
  `lines[].stockIdentityId/expiryDate/beforeQuantityDisplay/afterQuantityDisplay/varianceQuantityDisplay`,
  and `progress{totalProductCount,countedProductCount,remainingProductCount}`.
- Count session: `storeNameAr`, `progress{...}` on list/detail/create;
  detail also returns `uncountedProducts[]` and `countedProducts[]`
  (name-ordered, capped at 500 each; progress counts are authoritative).
  Random sessions have no fixed scope, so progress total = counted so far.
- Movements: `productPrimaryIdentifier`, `beforeQuantityText`,
  `beforeQuantityDisplay`, `afterQuantityText`, `afterQuantityDisplay`
  (aliases of the balance before/after exact text).
