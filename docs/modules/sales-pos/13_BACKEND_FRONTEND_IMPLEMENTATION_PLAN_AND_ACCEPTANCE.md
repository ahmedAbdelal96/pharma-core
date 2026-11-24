# Sales/POS Backend, Frontend, and Acceptance Plan

Status: `IMPLEMENTED SLICE — THIS DOCUMENT REMAINS THE ACCEPTANCE CONTRACT FOR THE CURRENT BOUNDARY`

The plan below converts the validated evidence and proposed contracts into an ordered delivery sequence. It intentionally keeps LegacyImport and production cutover separate from the modern synthetic POS workflow.

## 1. Preconditions and gates

Implementation cannot start until the product owner records decisions for D-026 through D-035:

1. document class/status and raw `back` behavior;
2. walk-in/sentinel representation;
3. barcode authority and ambiguity handling;
4. sellable-unit, factor, fraction, precision, and rounding policy;
5. price/discount/total/change formula;
6. tender/payment/credit/split scope;
7. stock, negative quantity, batch, and expiry policy;
8. return/refund/re-entry and duplicate-pair policy;
9. shift/drawer/close scope;
10. receipt snapshot, reprint, and print-failure behavior.

The absence of an owner decision is a visible `BLOCKED` gate. It must not be replaced by a default hidden in code or by a frontend assumption.

## 2. Recommended implementation sequence

### Phase 0 — Decision and contract freeze

**Owners:** Product, pharmacy operations, Finance, Inventory, Customers, Security, Architecture.

- Approve the first operational scope, preferably walk-in cash-only with no credit/card/split until the dependencies exist.
- Approve exact money/quantity scale and rounding.
- Approve whether a sale line must name a verified batch/expiry identity.
- Approve typed Inventory and CashFinancial result states.
- Record decisions in the decision register before schema work.

**Exit evidence:** signed decision pack, updated D-026–D-035 statuses, no unresolved blocker affecting the phase-1 flow.

### Phase 1 — ProductsCatalog read contract hardening

**Owner:** ProductsCatalog.

- Expose exact identifier resolution with `NO_MATCH`, `SINGLE_MATCH`, and `AMBIGUOUS_MATCHES`.
- Preserve raw and normalized identifiers, leading zeroes, provenance, scope, conflict status, and validity.
- Return approved sellable units and the packaging definition/version snapshot.
- Return a typed price reference, not a bare number.
- Add PostgreSQL tests for duplicate identifiers, ambiguous resolution, draft/approved packaging version selection, exact rational conversion, and stale version conflicts.

**Exit evidence:** public reader contract and tests; Sales does not query ProductsCatalog entities directly.

### Phase 2 — Sales document and cart backend

**Owner:** Sales/POS.

Candidate entities are `SaleDocument`, `SaleLine`, `SalePostingAttempt`, `SaleEffectReference`, `SalePrintMetadata`, `SaleReturn`, and `SaleReturnLine`; exact names remain subject to the approved schema review.

- Draft carts have no stock/payment effect.
- Posted snapshots are immutable.
- All list endpoints are paginated and projected.
- Decimal input/output is string-based at the HTTP boundary.
- Source tuples and raw evidence are retained for historical/reconciliation paths.
- Use optimistic concurrency for draft editing and a stable idempotency key for post/effect attempts.

**Exit evidence:** unit tests for state transitions, PostgreSQL migration/integrity tests, API contract tests, and no direct writes outside the Sales owner.

### Phase 3 — Typed Sales-to-Inventory integration

**Owner:** Inventory with Sales consumer.

- Add a narrow in-process `PostSaleLine` contract; do not expose `PostStockMovementRequest` as a cashier API.
- Validate identity, store, unit, approved packaging version, exact quantity, batch/expiry, and current balance inside the authoritative transaction.
- Lock all required balance/identity rows in deterministic order.
- Return accepted/idempotent/conflict/blocked/pending states.
- Test two simultaneous last-item sales and two duplicate retries against real PostgreSQL.

**Exit evidence:** real PostgreSQL transaction tests prove one effect only and no negative/unknown stock effect.

### Phase 4 — CashFinancial minimum payment contract

**Owner:** CashFinancial and Finance.

- Implement only the approved tender scope.
- Separate payment intent, confirmation, financial effect, rejection, and uncertainty.
- Provide idempotent effect lookup/reconciliation.
- Define change calculation and drawer ownership before exposing a success state.

**Exit evidence:** real PostgreSQL payment-effect tests, uncertain-result recovery tests, and finance-approved reconciliation rules.

### Phase 5 — Sales frontend workspace — IMPLEMENTED

**Owner:** Sales/POS frontend, coordinated with Backend and UX.

Module structure:

```text
frontend/src/modules/sales/
├── components/
├── hooks/
├── pages/
├── services/
├── types/
├── routes.tsx
├── navigation.ts
└── index.ts
```

- Use the shared `apiClient`, TanStack Query, `BarcodeScanInput`, `SearchField`, `Combobox`, `DataTable`, `Pagination`, `FormField`, `MoneyDisplay`, `PackQuantityDisplay`, `ExpiryBadge`, `BatchDisplay`, `BidiText`, `Dialog`, and `ConfirmDialog`.
- Keep quantity/money as strings. Do not duplicate totals, stock, conversion, permission, expiry, or payment logic in React.
- Treat initial reads/cache refetches as `background`; user-submitted searches/filter changes and mutations are `user` activities under the session-renewal contract.
- Handle loading, empty, filtered-empty, error/retry, forbidden, validation, conflict, uncertain, and print-failure states honestly.

The delivered routes are `/sales`, `/sales/invoices`, `/sales/invoices/:saleId`, `/sales/returns`, and `/customers`. `GET /api/sales/pos/context` returns a ready context only when one active primary pharmacy store exists (`store_locations.is_primary = true`); otherwise the cashier sees a blocked configuration state. The scanner retains its value until asynchronous resolution succeeds, and a transport failure keeps the same checkout idempotency key for recovery. Local subtotals are exact decimal-string estimates only; the API response is authoritative.

**Exit evidence:** typecheck, lint, Vitest component/API tests, and a real browser flow against a local API/PostgreSQL stack.

### Phase 6 — Receipt/reprint and operational hardening

**Owners:** Sales and SystemSettings.

- Snapshot the receipt template on post.
- Preview/reprint from the stored snapshot.
- Record print attempts without affecting sale status.
- Test cancelled print, browser refresh, double-click, network loss after commit, and reprint.
- Keep physical printer/scanner acceptance separate from browser-level print-dialog request behavior.

### Phase 7 — LegacyImport and cutover (separate assignment)

**Owners:** LegacyImport, Sales, Inventory, CashFinancial, Customers, Migration.

- Stage source rows with immutable source lineage and snapshot identifiers.
- Classify missing dates/numbers, customer sentinel, unit exceptions, payment fields, document flags, and duplicate return pairs.
- Never replay an historical sale or return into live effects without approved source lineage and reconciliation.
- Reconcile counts, keys, quantities, money, returns, and cutover watermark in a disposable rehearsal.

No phase above authorizes connection of the runtime application to SQL Server or modification of the original backup.

## 3. Candidate HTTP surface

Routes are design candidates and must follow the repository `/api/<module>` convention after approval:

| Route candidate | Use | Permission candidate |
|---|---|---|
| `GET /api/sales/resolve-identifier?value=...` | Exact/ambiguous scanner resolution | `sales.create` |
| `GET /api/sales/products/search?...` | Paged manual search | `sales.create` |
| `POST /api/sales/drafts` | Create/hold cart if approved | `sales.create` |
| `PUT /api/sales/drafts/{id}` | Edit draft with concurrency token | `sales.create` |
| `POST /api/sales/drafts/{id}/post` | Initiate authoritative posting | `sales.create` |
| `GET /api/sales/posting-attempts/{id}` | Recover after timeout/network loss | `sales.view` |
| `GET /api/sales/invoices` | Paged posted/history list | `sales.view` |
| `GET /api/sales/invoices/{id}` | Immutable detail/receipt snapshot | `sales.view` |
| `POST /api/sales/invoices/{id}/reprint` | Record/retrieve reprint attempt | `sales.reprint` |
| `POST /api/sales/returns` | Create return draft/intent | `sales.return.create` |
| `POST /api/sales/returns/{id}/approve` | Approve stock/refund exception | `sales.return.approve` |

The actual DTOs must use explicit types, direct response shapes, `PagedResult<T>` for lists, `ProblemDetails` for errors, and `X-Correlation-ID`/`traceId` as already defined. No `{data,meta}` envelope or client-managed token is introduced.

## 4. Acceptance matrix

### Product and scanner

- Unique approved barcode → correct product and unit candidates.
- Missing identifier → no-match message and scanner focus restored.
- Duplicate identifier → candidate dialog; no arbitrary first match.
- Leading zero code remains intact.
- Repeated scan merges only when the full line identity matches.
- Manual search over thousands of products is server-paginated and does not load the catalog into React.

### Unit and pricing

- Box/strip/tablet examples use the approved factor definition and exact result.
- Non-divisible factor returns exact rational/blocked policy state; it never silently rounds.
- Draft packaging is not used when an approved version is required.
- Price change after a draft review does not rewrite a posted snapshot; stale price policy is explicit.
- Unauthorized discount/price override is rejected by the backend and rendered as forbidden.

### Inventory and concurrency

- Missing opening/balance identity is shown as `الرصيد غير مُثبت`; it is never treated as zero.
- Unknown/expired/unverified batch blocks or follows the approved exception path.
- Two simultaneous last-item posts with distinct idempotency keys produce exactly one accepted movement.
- A repeated identical post returns the same effect; changed payload with the same key returns conflict.
- No manual adjustment permission can be used by a cashier to create a sale movement.

### Payment and recovery

- Cash-first happy path confirms only after CashFinancial effect acknowledgement.
- Payment rejection, timeout, uncertain response, and retry preserve one idempotent effect.
- InstaPay, Wallet, split, and eligible-customer credit flows are implemented as explicit settlement contracts; provider confirmation remains operator-attested, and credit eligibility/limit checks remain backend-authoritative.
- A browser refresh after a 200/timeout queries status and does not create a second sale.

### Returns

- Return references the original posted sale and line through the target identity plus source composite evidence where applicable.
- Cumulative return quantity cannot exceed original exact quantity under two concurrent requests.
- The 12 legacy duplicate-pair groups are held for reconciliation and do not create duplicate reversals.
- Damaged/expired/unknown returned goods do not silently become available stock.
- Refund and Inventory re-entry each have their own idempotent effect reference.

### Receipt and permissions

- Receipt preview is based on the posted template snapshot.
- Print dialog cancellation/failure leaves the sale posted and enables reprint.
- Direct DENY overrides role grant for posting, discount, return, and reprint permissions.
- Audit evidence contains actor/action/reason/source/effect references but no secrets or raw private payloads.

## 5. Performance and test-stack requirements

Proposed UX thresholds in the UX contract are targets, not measurements. Acceptance must report separately:

- browser event-to-feedback time;
- API p50/p95 latency under the agreed synthetic dataset;
- PostgreSQL transaction duration and lock wait under concurrent post tests;
- behavior with thousands of catalog rows, multiple unit definitions, 100-line carts, and multiple stock identities.

Required stack:

- isolated synthetic PostgreSQL for backend/integration tests;
- real local API and real Chromium for the approved browser journey;
- no EF InMemory substitute for stock/payment/posting tests;
- mocked Playwright, if used, reported as mocked and never called real E2E;
- no legacy raw records or credentials in fixtures/artifacts.

## 6. Definition of ready for implementation

Sales/POS may leave design phase only when:

- D-026 through D-035 have explicit owner outcomes;
- public Products, Inventory, Customers, CashFinancial, Identity, and SystemSettings contracts are versioned and tested;
- the initial payment scope and change/rounding rules are approved;
- return and batch/expiry policies are approved;
- PostgreSQL schema and idempotency/concurrency invariants are reviewed;
- the real browser flow has a test data plan and a recovery plan;
- the LegacyImport boundary remains separate and no production cutover claim is made.
