# Inventory Backend API and Frontend Handoff

Status: Modern approved operational path delivered; frontend complete operational experience delivered; legacy cutover and unresolved policy paths remain gated.

This is the authoritative handoff for the current backend contract and the delivered frontend implementation in `frontend/src/modules/inventory/`.

## Delivered frontend modules and routes

1. **الرصيد والمخزون (`/inventory/stock`):** Real-time stock overview with server-side search, store filter, lifecycle filter, and pagination. Renders approved packaging decomposition (`2/3 علبة` = 2 شريط, `1/3 علبة` = 1 شريط, `1 علبة`) and honest unestablished states without converting `null` to `0`.
2. **تفاصيل رصيد الصنف (`/inventory/stock/:id`):** Full-page inspection displaying medicine identity, approved packaging snapshot v1 hierarchy, multi-store stock positions, batch/expiry status, and audit context.
3. **المخازن (`/inventory/stores`):** Store lifecycle administration, draft store creation dialog, store activation with concurrency control, and explicit primary POS-store assignment. The primary role is shown separately from lifecycle; other active locations remain internal stock locations. Blocks legacy store activation/primary assignment with explicit `INV-D09` ProblemDetails display.
4. **رصيد البداية (`/inventory/opening-balances`):** Draft baseline preparation, review, approval, and activation into operational stock for `ManualModern` baselines. Preserves raw invariant decimal strings and displays decision codes for legacy baselines.
5. **حركة المخزون (`/inventory/movements`):** Filterable timeline of immutable posted movements with signed exact quantities, source document attribution, and atomic reversal dialog supporting paired store transfers.
6. **تعديل الرصيد (`/inventory/adjustments`):** Multi-section form for authorized quantity adjustments (scrap, breakage, reconciliation) with before/after balance previews and 409 conflict handling.
7. **التحويل بين المخازن (`/inventory/transfers`):** Atomic paired transfer between distinct active modern stores, showing linked movements and paired transfer identity.
8. **جرد الصيدلية (`/inventory/counts` & `/inventory/counts/:id`):** Count session workflow with line recording, server-paginated variance calculation, and atomic variance approval/posting with conflict recovery.
9. **الصلاحية والتشغيلات (`/inventory/expiry`):** Honest display of verified expiration dates, batch status, and stock availability without client-side fake FEFO rules.
10. **مطابقة المخزون والترحيل (`/inventory/reconciliation`):** Executive KPI dashboard distinguishing active modern stock positions from legacy evidence cutover blockers (`INV-D03`, `INV-D04`, `INV-D06`, `INV-D09`, `INV-D12`).

## Source of truth and numeric contract

- Inventory owns `store_locations`, `stock_identities`, `stock_balances`, `stock_movements`, `opening_stock_baselines`, `stock_count_sessions`, and `stock_count_lines`.
- `legacy_stock_snapshots` preserves raw source identity and raw quantity without replaying it as a movement.
- ProductsCatalog remains the owner of product identity, unit definitions, and approved packaging. Inventory uses the public readers and never duplicates conversion logic.
- Quantity input fields are invariant decimal strings (`rawQuantityText`, `quantityText`, `countedQuantityText`). Authoritative output keeps exact numerator/denominator; finite values also expose a decimal string, while repeating values expose exact text such as `2/3` and `quantityDecimal: null`. PostgreSQL uses explicit `numeric(38,18)` only for the optional operational representation. No endpoint silently rounds.
- A modern `stock_identity` is accepted only when its unit exists in the product's approved packaging snapshot. A legacy evidence identity preserves the complete source tuple and exposes `sourceIdentityKey`; rows with the same product/store/unit/counter shape remain distinct when their source IDs differ. `counter_id` remains opaque evidence, never a batch substitute.
- Opening-baseline idempotency is keyed by `idempotencyKey`; an identical committed request is repeatable, while a changed canonical payload is a `409`. A concurrent insert is also a safe conflict, never a second baseline or a `500`.
- The read model never sums positions across units, batches, expiries, or stores. Multiple positions require explicit scope and are returned as unresolved rather than as a fabricated total.
- `counter_id` is stored as opaque `legacyCounterId`; it is not treated as a batch number.
- PostgreSQL provider `xmin` is a model-only concurrency token. AsNoTracking read paths project it explicitly with `EF.Property<uint>(item, "xmin")`; the Inventory migration creates no physical `xmin` columns.

## Routes and permissions

| Method | Route | Permission | Current behavior |
|---|---|---|---|
| GET | `/api/inventory/stores` | `inventory.stores.view` | Paginated store evidence/lifecycle |
| POST | `/api/inventory/stores` | `inventory.stores.manage` | Creates a `Draft` store only |
| POST | `/api/inventory/stores/{id}/activate` | `inventory.stores.manage` | Activates a modern draft store; Legacy source stores remain `422` with `INV-D09` |
| POST | `/api/inventory/stores/{id}/set-primary` | `inventory.stores.manage` | Atomically changes the one primary POS store; requires `xmin` concurrency and a reason |
| GET | `/api/inventory/stock-identities` | `inventory.stock.view` | Paginated positions and explicit status |
| POST | `/api/inventory/stock-identities` | `inventory.reconcile` | Creates an identity/evidence row; no quantity |
| GET | `/api/inventory/opening-balances` | `inventory.reconcile` | Lists baseline drafts and evidence |
| POST | `/api/inventory/opening-balances` | `inventory.opening.prepare` | Creates an idempotent `Draft` baseline |
| POST | `/api/inventory/opening-balances/{id}/approve` | `inventory.opening.approve` | Approves a `ManualModern` baseline with `xmin` concurrency; legacy sources remain gated |
| POST | `/api/inventory/opening-balances/{id}/activate` | `inventory.opening.approve` | Creates the first exact balance from an approved modern baseline |
| GET | `/api/inventory/movements` | `inventory.history.view` | Lists immutable posted/intended movement records |
| POST | `/api/inventory/movements` | `inventory.stock.adjust` | Posts Receipt/Sale/Adjustment and typed eligible returns through the shared converter and locked balance boundary; direct TransferIn/TransferOut is rejected |
| POST | `/api/inventory/movements/{id}/reverse` | `inventory.stock.adjust` | Reverses a normal posted movement; transfer legs delegate to the paired transfer reversal boundary |
| POST | `/api/inventory/transfers` | `inventory.transfer.create` | Posts paired TransferOut/TransferIn movements atomically; retries compare the complete canonical request |
| POST | `/api/inventory/count-sessions` | `inventory.count.perform` | Creates a count draft |
| POST | `/api/inventory/count-sessions/{id}/lines` | `inventory.count.perform` | Records exact count evidence; does not post |
| GET | `/api/inventory/count-sessions` | `inventory.count.view` | Paged count sessions, optionally filtered by store/status |
| GET | `/api/inventory/count-sessions/{id}` | `inventory.count.view` | Retrieves the session with bounded lines using `?page=1&pageSize=25` |
| POST | `/api/inventory/count-sessions/{id}/approve` | `inventory.reconcile` | Validates the captured expected snapshot and posts count variance atomically |
| GET | `/api/inventory/reconciliation` | `inventory.reconcile` | Reports pending evidence and decision gates |

All mutation routes require the existing trusted Origin/Referer boundary and server-side session authorization. Direct permission DENY overrides role grants.

## Response states and UX requirements

- A position with no approved balance is not zero. Use `quantity: null`, `evidenceSource: NO_APPROVED_OPENING_BALANCE`, and `NOT_ESTABLISHED` or `UnresolvedStore` as returned by the contract. An established repeating balance uses exact text (`2/3`) with `quantityDecimal: null`, exact numerator/denominator, and a packaging decomposition when an approved snapshot is available.
- A draft or blocked workflow must be shown as evidence pending approval, never as operational stock.
- A `422` response is a business decision gate. Read `decisionCodes` from ProblemDetails and show the blocked action plus the codes; do not retry it as a transient error.
- `409` means stale concurrency/idempotency conflict. Reload the selected record and preserve the user’s unsaved input for review.
- `403` means the current session is not authorized. Do not hide the reason by rendering an empty result.
- Lists use the existing `PagedResult<T>` shape and bounded page/pageSize values. Mixed Arabic labels, codes, dates, and quantities must retain the existing RTL/Bidi presentation rules when frontend work is added.
- `GET /api/inventory/stock?storeLocationId=...` reads only positions in the selected store and returns `storeScopeStatus: FILTERED_STORE`; no position in that store is not a zero balance.

## Evidence examples

```json
POST /api/inventory/opening-balances
{
  "stockIdentityId": "...",
  "unitDefinitionId": "...",
  "sourceType": "ManualModern",
  "rawQuantityText": "0.333",
  "mappingVersion": "inventory-mapping-v1",
  "idempotencyKey": "cutover-2026-11-22-product-store-unit",
  "reason": "لقطة أساس محفوظة للمراجعة"
}
```

The response preserves both `rawQuantityText: "0.333"` and `normalizedQuantity: "0.333"`; it is still a `Draft` and cannot change stock. A repeated/concurrent same-key request returns `409` without creating a second baseline. A changed quantity, source, mapping version, or reason with the same key also returns `409`.

`GET /api/inventory/count-sessions` returns session metadata with `lineCount` and an empty `lines` array. `GET /api/inventory/count-sessions/{id}?page=2&pageSize=25` returns only that page plus `lineCount`, `linesPage`, `linesPageSize`, and `linesTotalPages`. Each returned line keeps source text plus exact rational numerator/denominator fields; count approval posts only when the expected locked balance has not changed.

## Decision gates

Opening activation is available for `ManualModern` identities in active modern stores with approved packaging. Legacy snapshot/reconstructed-history activation remains gated by `INV-D03`, `INV-D09`, and `INV-D12`.

Operational posting enforces the closed modern rules (approved product packaging, exact rational quantities, active modern store, no negative result, source document/idempotency, locked balance, audit). POS sales additionally require the database-enforced primary pharmacy store; no active store is selected by ordering or count. Direct transfer legs are rejected; paired transfers and paired reversals conserve both stores. Returns require a posted original movement, matching source line, approved source module, and available disposition; the original movement row is locked before cumulative returned quantity is evaluated, so competing returns serialize on the authoritative attribution boundary. Quarantine/rejected returns remain fail-closed until their owning workflow exists. Reversing an original sale/receipt with an active attributed return is rejected until the return is reversed, preserving return attribution. Legacy identities, unsafe returns, expired sale/receipt, and unresolved cutover semantics return `422` with decision codes and leave balances unchanged.

## Verification boundary

Real PostgreSQL integration covers migration application, exact decimal/rational preservation, modern opening activation, box/strip/tablet posting direction, no-negative stock, idempotency, count evidence/posting, direct deny, concurrent approvals/inserts, serialized competing returns, return idempotency/payload conflicts, reversal attribution guards, empty movement/balance invariants, and absence of physical `xmin`. A legacy SQL Server restore/import rehearsal remains a separate gate; no legacy import or original backup was modified.
