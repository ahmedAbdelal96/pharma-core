# R1-C costing implementation status

**Current phase status (2026-12-18):** FIFO cost-layer posting, a limited permissioned coverage summary, unknown opening-cost review/approval, loss classification, and a dedicated inventory-loss report slice are implemented. R1-C remains **incomplete**. Dedicated valuation/COGS/profit reports, acquisition-cost adjustment contracts, historical consumed-cost correction, bulk opening-cost file import, and the required full acceptance matrix remain open.

## Costing policy

- Use FIFO receipt layers within a `StockIdentity`, ordered by the effective receipt instant and stable source movement identifiers. Never merge unrelated products, stores, expiry/batch identities, or units.
- Store monetary values as EGP `numeric(20,4)`. Derive a scale-12 unit cost from the verified paid acquisition amount and actual received paid-plus-bonus quantity. Round monetary allocations to four decimal places, midpoint away from zero; the final depletion of a layer takes its exact remaining value.
- Packaging quantities remain exact rational values. A purchase unit price is applied to the paid quantity in its source purchase unit before converting the resulting amount to the stock identity unit. Actual receipt bonus is captured explicitly; it dilutes the per-stock-unit cost.
- A verified zero is distinct from unknown. Legacy opening costs remain unknown. Current sale-price fields, raw legacy buy-price candidates, and current supplier evidence are not acquisition cost.

## Implemented foundation

- Inventory owns mutable remaining cost-layer projections and append-only valuation events. A database trigger rejects update/delete of valuation events.
- Receipt, sale, purchase-return, sales-return, transfer, adjustment, reversal, and modern opening-stock paths now write cost effects inside their existing Inventory posting transaction. Sale lines retain the COGS snapshot; a later receipt price cannot rewrite them.
- Sales-return cost restoration follows the original sale's allocation order. A persisted allocation ordinal prevents a partial return from selecting a different layer by random ID order.
- New receipts require actual received bonus quantity (`0` when none). Old receipt rows without that evidence remain unknown.
- Stock movement and receipt response contracts redact cost amounts/status unless the caller has cost or purchase-financial permission.
- Inventory report grouped quantities now carry an explicit Arabic unit label when all group positions use the same unit; mixed-unit totals remain suppressed. Sellable-position counts now apply the same expiry and batch consistency conditions as row eligibility.
- Sales charts use exact integer-based EGP axis ticks and server-provided peak values; no JavaScript floating-point arithmetic is used for money labels.
- A cost-sensitive `GET /api/reports/costing-summary` now orchestrates Sales line coverage and Inventory-owned known valuation, released cost, return reversals, and unresolved event counts. The Reports dashboard displays only the known amounts and coverage state; it does not calculate or label gross profit.
- The reports browser acceptance flow now opens the dashboard as an authenticated owner, verifies the cost summary API and explicit incomplete-profit message, and captures `evidence/2026-12-17/costing-summary-dashboard-1440.png`. The read-only development database HTTP verification now covers the endpoint and confirms that a restricted principal receives `403`.
- Browser report fixtures now anchor their 70-day operational history to `IPharmacyCalendar` business-day boundaries, so fixture records remain within their stated report range across UTC/Cairo date boundaries.

## Forward migrations

- `20261217220150_InventoryCostLayerFoundation`
- `20261217221637_InventoryCostAllocationOrder`
- `20261218080553_InventoryOpeningCostReview`
- `20261218090739_InventoryLossClassification`

All three additive migrations were applied to local `pharmacore_dev` after verifying the configured database identity. No data reset or seed was run. A report verification test executed against `pharmacore_dev` in a PostgreSQL read-only transaction and confirmed the migration state.

## Opening cost review follow-up (2026-12-18)

- Inventory now exposes a paginated opening-layer review queue with search, store and expiry filters, exact original/remaining quantities, product/store/unit/expiry/source identity, and concurrency token. The queue includes only original posted opening layers with unknown cost; legacy purchase/supplier/selling-price candidates are not trusted automatically.
- Individual and bounded bulk approval accept an explicit acquisition amount (including an explicit verified zero), reason, supporting document reference and idempotency key. Each bulk item commits independently and returns actionable review status for conflicts. Approval locks the source stock identity and transferred layer family, checks the opening source movement and `xmin`, keeps stock quantity unchanged, and appends actor-attributed cost evidence and audit evidence. It does not create a receipt, payable, or cash movement.
- Review history is searchable and paginated. `inventory.cost.review` is permissioned. The additive migration adds approval evidence fields and an actor relationship; PostgreSQL `xmin` remains model-only and is not created as a physical column.
- Authenticated Chromium acceptance on `pharmacore_test_r1c_20261218` verifies the exact 12 3/8 queue quantity, approval of EGP 89.5000 with a source document, history visibility, and desktop/mobile layout. Screenshots: `evidence/2026-12-18/opening-cost-review-queue-1440.png`, `opening-cost-review-queue-390.png`, `opening-cost-review-1440.png`, and `opening-cost-review-390.png`.
- A focused PostgreSQL integration test verifies the opening layer remains `Unknown` before approval and persists the exact 99/8 quantity. The approval regression verifies idempotent approval retry, bulk retry, audit/history evidence, unchanged quantity and model-only `xmin`.
- Reports now consume Inventory-owned sellability and exact rational quantities for stock rows/dashboard counts. Physical stock and sellable stock are presented separately, and known non-sellable reasons are translated for the operator.
- Inventory adjustments now persist an explicit `InventoryLossReason`. Negative operational adjustments require expiry, damage, destruction, shortage or another authorized loss classification; inventory count variances are stored separately as `CountCorrection`. Reversals retain the original classification. The adjustment screen exposes these reasons and movement history renders them in Arabic. This records intent; expiry or quarantine still does not post an automatic loss.
- Inventory owns a read-only loss-report contract and `/api/reports/inventory-losses`. It returns posted negative adjustment movements with exact rational quantity, source reference, store/product/unit and classified reason. Full-result known loss value and coverage counts are aggregated separately from paged rows using cost movement evidence; unknown/partial costs remain unresolved. The endpoint requires cost, reports and inventory permissions; CSV export is audited and capped at 10,000 rows. Count corrections and reversed movements are excluded.
- The loss report is exposed in the permission-filtered Reports Center and has an authenticated CSV export. Chromium acceptance on the isolated PostgreSQL test DB verified the report API, reconciled full-result coverage counts, desktop/mobile cards, responsive overflow and CSV download. Evidence: `evidence/2026-12-18/inventory-losses-1440.png` and `inventory-losses-390.png`.
- The opening-cost review now exposes store and expiry range filters using the existing backend query, and uses explicit total-acquisition-cost language. The authenticated browser flow includes an actual classified write-off against its isolated opening stock fixture; PostgreSQL verifies the persisted reason and exact -1 movement.

## Remaining R1-C work and limitations

- Purchase discounts, taxes, and freight/other acquisition charges do not exist in the current purchase contract; purchase documents currently persist zero document discount/charges. Costing therefore uses the existing line `UnitCost` only. Add such amounts only with explicit purchase contracts and a verified allocation rule.
- Bulk cost-file import with preview and record-level exception handling is not implemented. The API bulk operation requires the operator to explicitly provide each amount and evidence reference.
- The read-only summary and loss report are limited slices, not a complete costing report. Dedicated current/as-of valuation, COGS and gross profitability reports, plus group drill-downs and print output, are not implemented. The summary must not be represented as historical inventory valuation.
- Approval resolves valuation for remaining opening-layer families, but it does not rewrite already-posted sale-line cost snapshots or append an explicit historical correction event for previously consumed unknown cost. That scenario requires a separately authorized correction contract before it can be considered handled.
- Purchase discounts and additional acquisition costs do not exist in the current purchase contract; purchase documents currently persist zero document discount/charges. Costing therefore uses the existing line `UnitCost` only. Add such amounts only with explicit purchase contracts and a verified allocation rule.
- Gross contribution/margin remain unavailable: sale return commercial value and discount/price-override attribution are not yet reconciled into one sale cohort metric. No gross/net profit is inferred.
- Focused verification: API build passed with 0 warnings/errors. On verified `pharmacore_test_r1c_20261218`, the modern opening/cost approval test, unknown opening-cost queue test, and `Negative_inventory_adjustments_require_and_preserve_a_loss_classification` each passed. `Reports_projection_runs_read_only_against_the_authoritative_local_database` passed against `pharmacore_dev` in a read-only transaction and exercises the loss query/CSV. Frontend typecheck, lint, 107 tests / 19 files, and production build passed. `inventory-loss-report-real.spec.ts` passed on the isolated test DB. The earlier cost-review browser scenario passed against a fresh fixture; rerunning against reused DB state is not repeatable because its expected Unknown fixture had already been approved, so that browser scenario still needs fixture-isolation cleanup.
- Existing cost tests cover exact arithmetic, residual conservation, verified receipt amount and sale cost, unknown sale cost remaining null, opening movement behavior, Inventory posting regressions, and immutable valuation events. The requested acceptance matrix remains outstanding, including paid/bonus receipts, multiple layers and stock identities, partial/full return costs after price changes, transfer conservation, adjustments/write-offs, zero and partial coverage, competing receipt/sale/return races, rollback/idempotency reconciliation, and immutable report stability.

No overall R1 completion or production accounting readiness is claimed.
