# Sales/POS backend handoff

This handoff describes the implemented backend slice consumed by the real React POS. Frontend routes and components now live under `frontend/src/modules/sales/`; this document remains the source for the API boundary, not for UI business calculations.

`GET /api/sales/pos/context` is the POS store gate: it returns `READY` only when one active primary pharmacy store exists (`store_locations.is_primary = true`) and returns `BLOCKED` with an operator-safe message otherwise. Other active locations are not silently selected for selling.

## Commands

- `GET /api/sales/resolve-identifier?value=...&kind=...` resolves an exact product identifier through ProductsCatalog.
- `GET /api/sales/pos/products?search=...&storeLocationId=...&page=...&pageSize=...` is the bounded cashier read: product identity, approved packaging snapshot, active selling prices, and store-scoped stock detail. It does not load the catalog or require inventory-management permission.
- `POST /api/sales/checkout` is the authoritative checkout command. Send quantities and money as decimal strings. Omit `allocations` for the unique permitted default cash drawer; otherwise send CashDrawer, InstaPay, Wallet, Credit, or a split whose exact sum equals `totalText`.
- `POST /api/sales/pos/recovery/attempt` durably records the canonical checkout fingerprint before posting. `GET /api/sales/pos/recovery?idempotencyKey=...&storeLocationId=...` returns `POSTED`, `REJECTED`, `PROCESSING`, `ESCALATION_REQUIRED`, `ABANDONED`, or `NOT_OBSERVED`. A refresh or network error never authorizes a second checkout. Only `sales.recovery.resolve` may call `POST /api/sales/pos/recovery/resolve`; the backend requires a two-minute review window, serializes the release with the same PostgreSQL advisory key, and first rechecks for a posted sale.
- `GET /api/sales`, `GET /api/sales/{id}` provide bounded history/detail and immutable receipt snapshot data.
- `POST /api/sales/returns` links each line to `originalSaleId` and `originalSaleLineId`; send an explicit reason, quantity text, disposition, refund method, and optional exact refund amount text.
- `GET /api/sales/{id}/return-eligibility` returns exact sold/returned/remaining quantities and the server-derived refund ceiling for each line.
- `POST /api/sales/{id}/print-attempts` records print outcome only. It never repeats posting effects.
- `GET /api/cash-financial/checkout-context/{storeLocationId}` returns eligible store-scoped accounts and the money policy.
- `GET /api/cash-financial/movements?accountId=...&page=...&pageSize=...` provides paged financial history.
- `GET /api/cash-financial/customers/{customerId}/receivables?page=...&pageSize=...` provides paged receivables with collection allocation references.
- `POST /api/cash-financial/collections` accepts explicit allocations when a customer has more than one outstanding invoice. The allocation sum must equal the payment exactly; the backend never silently distributes an ambiguous payment.

The paged POS product read is batch-shaped internally: prices, approved packaging snapshots, and store-scoped stock are loaded for the page as bounded set reads. It must not regress to one price/packaging/stock query per product.

Checkout validation is batch-shaped for multi-line sales as well. ProductsCatalog validates the requested approved price/unit/packaging set in one read, Inventory pre-locks distinct stock identities in deterministic order, loads balances and idempotency rows in bounded reads, and performs one final save. This is a performance boundary only; the line-level identity, exact-rational, packaging, balance, and idempotency rules remain authoritative.

Transient PostgreSQL 40P01/40001 checkout aborts are replayed at most twice after clearing failed EF tracking state. The durable recovery attempt and checkout idempotency key remain the serialization boundary; a replay that reaches an exhausted stock balance returns the normal business conflict and cannot create a second sale or financial effect.

## Frontend safety

Do not calculate quantity conversion, line totals, money splits, or refund totals with JavaScript `number`. Keep input state as strings, render response `PriceText`, `TotalText`, `QuantityText`, and rational numerator/denominator fields as received, and show an explicit blocked state when the backend returns an exact result that is not representable under the approved operational scale.

Use the returned idempotency/recovery key for retries. A same-key retry with the same canonical payload returns the original result; changing material content returns `409`. A successful digital tender is only operator-attested. `financialMovementIds` and receipt snapshots are evidence of the committed backend effect, not a provider confirmation.

Recovery is finite but conservative: a pending attempt remains locked while it may still complete. `NOT_OBSERVED` is not proof of rejection and cannot be cleared from the browser; `ESCALATION_REQUIRED` is an authorized review state, not a cashier retry state. `sales.recovery.resolve` creates an immutable audit event and marks the attempt abandoned only when no sale exists. A changed payload, reused abandoned key, missing evidence, or competing resolution remains rejected/locked and cannot create a duplicate financial or inventory effect.

Returns with `Available` disposition increase available stock only after Inventory validation. `Quarantine` and `Rejected` preserve the return movement and attribution but do not increase available stock. The backend remains the source of truth for stock, payment, credit, permissions, and concurrency conflicts.

Inventory sale posting is a typed in-process contract. It carries the sale-line product, sale store, selected unit, approved packaging definition/version, exact quantity, and stock identity. Inventory locks and validates the identity and balance inside the posting transaction; a mismatched product/store, unestablished balance, unknown batch, missing verified expiry, or expired identity cannot create a sale, stock, financial, or receivable effect.

Refunds are capped by the captured sale-line price and exact returned quantity, then by cumulative prior refunds. A mixed-tender sale requires an explicit approved refund route and account. A pure credit refund reduces only the original outstanding receivable and is blocked after collection unless a separate correction policy is approved. Credit sales report `financialStatus=POSTED` when the receivable effect exists even if no cash movement exists.

## Real-stack acceptance evidence

The real-stack preparation command is `scripts/prepare-real-e2e.ps1`. It is fail-closed to `pharmacore_test`/`pharmacore_test_*`, replays EF migrations, and verifies or bootstraps the disposable OWNER from process environment only. The browser command is run with `playwright.real.config.ts` against a separately configured API/frontend port; no mocked browser result is counted as real acceptance.

The following evidence was executed on 2026-11-25 against disposable PostgreSQL databases:

| Boundary | Command/scope | Result |
|---|---|---|
| Inventory | `e2e-real/inventory-real.spec.ts` | 12/12 Chromium journeys passed |
| Purchases | `e2e-real/purchases-real.spec.ts` | 9/9 Chromium journeys passed |
| Sales/POS | `e2e-real/sales-pos-real.spec.ts` | 11/11 Chromium journeys passed |
| PostgreSQL persistence after Sales | `sale_documents=6`, `sale_lines=6`, `sale_checkout_attempts=6` (`Posted`), `stock_movements=7`, `account_movements=7`, `sale_returns=1`, `sale_return_lines=1`, `sale_print_attempts=1` | Direct database evidence present |
| Remaining-gap Chromium | `e2e-real/sales-pos-gaps-real.spec.ts` | Existing 4/4 baseline plus 2/2 focused final-gap tests passed: real scanner/repeated/leading-zero/ambiguous/stale-result/focus flow and two CASHIER browser UI checkout |
| Full real Chromium acceptance | `npm run test:e2e:real` after `scripts/prepare-real-e2e.ps1` on disposable PostgreSQL | 42/42 passed across Employees, Inventory, Products, Packaging, Sales/POS, Purchases, and Settings |
| Supervisor recovery race | `Concurrent_supervisor_recovery_resolutions_are_serialized_and_audited` | 1/1 passed: one `200`, one `409`, one `SALE_CHECKOUT_RECOVERY_RELEASED` audit, zero sale documents |
| Synthetic catalog search | `Pos_catalog_search_has_bounded_query_count_with_a_synthetic_thousand_product_catalog` | 2,000 active products; page 50; 20 samples; p50 16 ms; p95 30 ms; 15 EF commands/request |
| Representative catalog search | `Pos_catalog_search_preserves_realistic_packaging_price_stock_and_identifier_states` | 2,000 products with 100 approved-package/price/stock records plus expired, established-zero, unpriced, and duplicate-identifier states; page 2/pagination correctness; 10 samples; bounded at 15 EF commands/request |
| 100-line repeated-product checkout | `Checkout_accepts_the_supported_hundred_line_boundary_without_partial_stock_effects` | Retained stress case; prior baseline p50 1,549 ms / p95 2,326 ms / ~1,422 EF commands; after batching p50 605 ms / p95 2,085 ms / 529 commands/request; exact stock `0/1` |
| 100-line distinct-product checkout | `Checkout_100_distinct_products_batches_validation_and_preserves_each_stock_and_financial_effect` | 500 products in five 100-line samples; independently approved 3-level packaging and prices; p50 240 ms; p95 1,422 ms; 32 commands/request; 500 stock movements, 5 financial movements, 500 exact `0/1` balances |
| Concurrent 100-line checkout | `Concurrent_100_line_checkouts_capture_lock_waits_and_preserve_transaction_invariants` | Independent and shared-stock pairs; independent lock-wait p50/p95 `0/0`, shared p50/p95 `0/1`, 97/29 samples; 4 successes, 0 conflicts, 0 observed 40001/deadlocks/pool timeouts; replay idempotency and final stock invariant passed |

The 30-scenario matrix is reconciled as follows: the original 11 named Chromium Sales journeys remain passing; the scanner and UI-concurrency gaps now have real Chromium evidence; and the supervisor recovery race, representative 2,000-product search, distinct 100-line checkout, and concurrent 100-line lock-wait measurements have dedicated PostgreSQL evidence. Price/discount override policy remains outside this focused task. Native print-dialog cancellation and physical printer output remain manual workstation gates; Playwright only proves the browser action/recording boundary and the failure path, never physical output.

Manual print acceptance procedure: on a real workstation, open a posted sale, click `طباعة الإيصال`, verify one browser print-dialog request, cancel the dialog, then verify the sale detail remains posted and that no new sale, stock movement, payment, or receivable exists. Separately run a successful print to the configured printer and retain the operator receipt/photo as hardware evidence. The current automated suite does not claim either native-dialog cancellation or physical output.

The recovery implementation uses PostgreSQL `pg_advisory_xact_lock(hashtextextended(idempotencyKey, 0))` as the deterministic serialization boundary. The transaction is `ReadCommitted` after taking that lock so a competing supervisor observes the settled attempt and receives a business `409`, rather than an unhandled serialization failure. No sale, financial movement, stock movement, or duplicate audit record is created by the losing resolution.
