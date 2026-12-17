# R1-C costing implementation status

**Current phase status:** The FIFO cost-layer foundation, posting snapshots, a permissioned cost-coverage dashboard slice, and authenticated browser verification are implemented. R1-C is **not complete**: unknown opening-cost approval, full valuation/COGS/profit/loss reporting, and the complete multi-layer/concurrency scenario matrix remain open.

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

Both additive migrations were applied to local `pharmacore_dev` after verifying the configured database identity. No data reset or seed was run. A report verification test executed against `pharmacore_dev` in a PostgreSQL read-only transaction and confirmed the migration state.

## Remaining R1-C work and limitations

- Purchase discounts, taxes, and freight/other acquisition charges do not exist in the current purchase contract; purchase documents currently persist zero document discount/charges. Costing therefore uses the existing line `UnitCost` only. Add such amounts only with explicit purchase contracts and a verified allocation rule.
- The workflow does not yet provide a permissioned review/approval API for assigning a verified cost to an unknown opening layer. Legacy raw buy-price data stays evidence and is never promoted automatically.
- The new read-only summary is a first operational slice, not a complete costing report. It has no group drill-down, export, date-as-of inventory history, loss/write-off valuation, or audited opening-cost approval screen. It must not be represented as historical inventory valuation.
- Gross contribution/margin remain unavailable: sale return commercial value and discount/price-override attribution are not yet reconciled into one sale cohort metric. No gross/net profit is inferred.
- Inventory count and adjustment reasons do not currently classify write-off versus other correction. Loss value must remain unavailable until the owning movement contract has a verified disposition.
- Latest focused verification: API Release build (0 warnings/errors); Inventory acceptance (22 passed); supplier/purchase receipt, return and sale-cost test (1 passed); unknown-cost POS snapshot test (1 passed); unit tests (9 passed); read-only `pharmacore_dev` report test (1 passed); authenticated HTTP grouped/report authorization test against read-only `pharmacore_dev` (1 passed); report fixture seed and business-date grouping tests (1 each passed); authenticated Chromium reports workflow including costing summary (1 passed); frontend typecheck, lint, 107 tests across 19 files, and production build passed.
- Cost-specific tests cover exact arithmetic, residual conservation, verified receipt amount and sale cost, unknown sale cost remaining null, opening movement behavior, Inventory posting regressions, and immutable valuation events. The full acceptance matrix is still outstanding: multiple cost layers/prices and package conversions, partial/full cost reversals after price changes, transfers, adjustments/count corrections and loss classification, verified zero and unknown acquisition costs, multi-stock sales, concurrent receipt/sale/return posting, rollback/idempotency reconciliation, and report stability across these cases.

No overall R1 completion or production accounting readiness is claimed.
