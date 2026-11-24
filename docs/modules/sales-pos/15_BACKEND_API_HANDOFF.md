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

## Frontend safety

Do not calculate quantity conversion, line totals, money splits, or refund totals with JavaScript `number`. Keep input state as strings, render response `PriceText`, `TotalText`, `QuantityText`, and rational numerator/denominator fields as received, and show an explicit blocked state when the backend returns an exact result that is not representable under the approved operational scale.

Use the returned idempotency/recovery key for retries. A same-key retry with the same canonical payload returns the original result; changing material content returns `409`. A successful digital tender is only operator-attested. `financialMovementIds` and receipt snapshots are evidence of the committed backend effect, not a provider confirmation.

Recovery is finite but conservative: a pending attempt remains locked while it may still complete. `NOT_OBSERVED` is not proof of rejection and cannot be cleared from the browser; `ESCALATION_REQUIRED` is an authorized review state, not a cashier retry state. `sales.recovery.resolve` creates an immutable audit event and marks the attempt abandoned only when no sale exists. A changed payload, reused abandoned key, missing evidence, or competing resolution remains rejected/locked and cannot create a duplicate financial or inventory effect.

Returns with `Available` disposition increase available stock only after Inventory validation. `Quarantine` and `Rejected` preserve the return movement and attribution but do not increase available stock. The backend remains the source of truth for stock, payment, credit, permissions, and concurrency conflicts.

Inventory sale posting is a typed in-process contract. It carries the sale-line product, sale store, selected unit, approved packaging definition/version, exact quantity, and stock identity. Inventory locks and validates the identity and balance inside the posting transaction; a mismatched product/store, unestablished balance, unknown batch, missing verified expiry, or expired identity cannot create a sale, stock, financial, or receivable effect.

Refunds are capped by the captured sale-line price and exact returned quantity, then by cumulative prior refunds. A mixed-tender sale requires an explicit approved refund route and account. A pure credit refund reduces only the original outstanding receivable and is blocked after collection unless a separate correction policy is approved. Credit sales report `financialStatus=POSTED` when the receivable effect exists even if no cash movement exists.

## Real-stack acceptance evidence

The real-stack preparation command is `scripts/prepare-real-e2e.ps1`. It is fail-closed to `pharmacore_test`/`pharmacore_test_*`, replays EF migrations, and verifies or bootstraps the disposable OWNER from process environment only. The browser command is run with `playwright.real.config.ts` against a separately configured API/frontend port; no mocked browser result is counted as real acceptance.

The following evidence was executed on 2026-11-24 against disposable PostgreSQL databases:

| Boundary | Command/scope | Result |
|---|---|---|
| Inventory | `e2e-real/inventory-real.spec.ts` | 12/12 Chromium journeys passed |
| Purchases | `e2e-real/purchases-real.spec.ts` | 9/9 Chromium journeys passed |
| Sales/POS | `e2e-real/sales-pos-real.spec.ts` | 11/11 Chromium journeys passed |
| PostgreSQL persistence after Sales | `sale_documents=6`, `sale_lines=6`, `sale_checkout_attempts=6` (`Posted`), `stock_movements=7`, `account_movements=7`, `sale_returns=1`, `sale_return_lines=1`, `sale_print_attempts=1` | Direct database evidence present |

The Sales suite covers real CASHIER authentication and effective permissions, authorized POS navigation, F2 focus recovery, unknown barcode retention, ordinary cash checkout, exact cash validation/change, mixed Cash + InstaPay, Wallet, eligible customer credit, repeated F9 idempotency behavior, receipt reprint, financial-account administration, and return workflow. The three suites above are real browser/API/PostgreSQL evidence, but they do not imply that every operational scenario in the broader POS acceptance matrix is complete. Deliberately lost-response recovery, browser-level last-stock race, multi-receivable collection, large-catalog/100-line performance measurements, print-dialog cancellation, and the remaining 30-scenario workstation matrix remain separate validation gates until explicitly executed and recorded.
