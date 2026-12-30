# Suppliers & Purchases

This module owns modern supplier records, supplier/product associations, purchase documents and line snapshots, goods receipts, and purchase returns.

ProductsCatalog remains the owner of product identity, units, and approved packaging. Inventory remains the only owner of stock identities, balances, movements, expiry/batch gates, exact conversion, and stock idempotency. This module calls Inventory through `IInventoryCoreService`; it does not write Inventory tables or implement another converter.

The purchase lifecycle is `Draft → Review → Approved → Receiving → Posted`. Draft/review/approval have no stock or financial effect. Receipt and return posting require explicit modern store/unit/stock identity evidence and use PostgreSQL advisory serialization per purchase document before cumulative eligibility checks. Return lines require a posted original receipt line and original Inventory movement.

Quantities cross the API as decimal text and are validated with `ExactRational`. Money is calculated by the backend with PostgreSQL numeric precision; no client total is trusted and no value is silently rounded. When the last receipt completes a purchase, CashFinancial posts one supplier payable for the purchase total in the same transaction as the receipt financial status. The final receipt can optionally include a cash-drawer payment up to the invoice total; its amount and selected drawer are part of receipt idempotency, and the payable and payment allocation post in the same PostgreSQL transaction. Any remainder stays due. A payment is rejected before stock posting if receipt quantities are incomplete, the drawer does not belong to the purchase store, or the actor lacks payment permission. Posted purchase returns apply supplier credit using source quantity and unit cost; unsupported financial precision is retained as `FinancialReviewRequired` with no rounded effect.

Posting is a typed boundary: receipts call `IInventoryCoreService.PostPurchaseReceiptAsync` and returns call `PostPurchaseReturnAsync`. These methods set `SourceModule=Purchases` internally and require `inventory.purchase.receive` or `inventory.purchase.return`; the generic movement API remains protected by `inventory.stock.adjust` and cannot be used to impersonate Purchases. The first trusted receipt may create an Inventory-owned `EstablishedZero` balance with evidence `PURCHASE_FIRST_RECEIPT_ESTABLISHMENT` when no opening balance exists. It never creates an opening-baseline row and never permits a Legacy identity.

Supplier and purchase reads are server-paged where collections can grow. Detail/edit/cancel/recovery contracts expose model-only PostgreSQL `xmin` tokens where mutation concurrency matters. Draft edits resolve the current approved packaging snapshot again and preserve selected unit, exact quantity text, bonus quantity, expiry, batch, and source evidence separately. Receipt completion includes the current receipt in cumulative lifecycle validation, so one full receipt reaches `Posted` and partial receipts remain `Receiving`.

Posting failures are persisted and recoverable with the same request key; an authorization denial is not converted into a false success and is returned as 403 after the failed state is saved. Draft edits, supplier edits, and packaging changes do not create financial effects. Supplier payments and refunds are allocated by CashFinancial against posted payables and return credits.

Legacy `Vendor`, purchase rows, and returns are source-ID mapped historical evidence. `LegacyPurchaseImporter` is owned here and writes only the `legacy_purchase_evidence` archive; all raw fields are retained and the Purchases archive API is read-only. It does not infer stock, payable, tax, unit, return-link, or payment meaning. `Temp_Purchase_*` rows stay in staging and are reported separately. Supplier codes use a deterministic `LEG-{source ID}` fallback where necessary; source lifecycle, product readiness, and manual corrections gate normal workflow eligibility.

## Owner purchase rules (2026-12-30)

The normal daily path is one save, not draft/review/approve/receive:
`POST /api/purchases/save` posts stock and the supplier account in one
transaction (credit by default; cash/partial settle immediately and still
appear in the supplier history), `POST /api/purchases/hold` parks an
incomplete invoice with zero stock/account effect, held invoices reopen via
the edit screen (`PUT /api/purchases/{id}/held`, `DELETE .../held`, create-or-
edit permission), and a posted invoice is edited only with `purchases.edit`
via `PUT /api/purchases/{id}/posted` with full audit. The legacy
draft/review/receipt path remains as an administrative option only.

`GET /api/purchases/supplier-product-lookup?supplierId=&search=` is the
supplier-first combobox/barcode source: it returns the supplier balance and
optional maximum payable, and per item the current public (box) price plus the
last discount percent for that exact supplier-item pair. Line net cost is
always `publicPrice × (1 − discountPercent)` computed server-side; saving
updates the supplier-item last price/discount. Bonus quantity enters stock
(paid + bonus) while payable covers the paid quantity only, with cost diluted
over paid+bonus so supplier returns of bonus credit the diluted cost, never
the full paid price. Expiry is mandatory per line only when the product is
expiry-tracked; batch is optional. A set supplier maximum blocks save with
limit/before/resulting numbers and instructs hold → raise limit → save; a
null maximum means open/unlimited. Receiving never trusts a client-supplied
stock identity: Inventory re-derives product/store/unit/expiry/batch from the
persisted purchase/receipt lines.

## Legacy draft/review/approve/receive path (kept intentionally)

The Draft → Review → Approve → Receive endpoints (`POST /api/purchases`,
`/{id}/submit|approve|receive|recover|cancel`, receipt recovery) are kept
on purpose as an **administrative/recovery option**, not the normal
employee path: existing drafts created before the one-save flow still need
to be reviewed, approved, received, or cancelled, and a receipt that
failed mid-posting (`PostingFailed`) must remain resumable with the same
idempotency key instead of being abandoned. The normal daily path stays
`save` / `hold` / `updatePosted` above; the frontend only opens the legacy
editor for an already-existing legacy draft (`mode === 'legacy'`).

Guardrails that keep it from bypassing the normal path:

- Every step is permission-gated (`purchases.create`, `purchases.edit`,
  `purchases.review`, `purchases.approve`, `purchases.receive`,
  `purchases.recover`, `purchases.cancel`); approval and receipt are
  separate permissions, so a creator cannot silently self-approve/receive
  unless granted those permissions too.
- Line counts are bounded (`Lines` max 1000 on create, receipt, return,
  and one-save) so a single request cannot post an unbounded document.
- Money precision is exact text at the boundary: `unitCost` is sent as a
  decimal string (max 6 decimal places, matching `numeric(20,6)` storage;
  more precision is rejected, never silently rounded), and responses carry
  `unitCostText`/`lineTotalText` (full precision) alongside the numeric
  compatibility fields. Clients must prefer the text fields and never send
  a JS float.
- Atomicity differs by design: one-save, posted-invoice edit, and purchase
  return are all-or-nothing in a single transaction (a failure persists
  nothing and the same idempotency key retries cleanly). The legacy
  receipt keeps its recoverable `PostingFailed` lifecycle because a
  receipt can span supplier delivery paperwork that must stay resumable;
  posted lines are skipped on resume and the payable/payment effects are
  idempotent. Do not convert the receipt lifecycle to all-or-nothing
  without a migration plan for already-persisted `PostingFailed` receipts.

## Consolidated shortage purchase orders 2026-12-30

`PurchaseOrder` groups manual/automatic shortages by supplier/store. Suggestions use preferred supplier, then highest last discount/latest terms; already-open coverage is shown and duplicate coverage requires force + reason. Receiving always creates the normal purchase document in Save (posted) or Hold (reserved) mode, preserving expiry/bonus/discount/supplier-memory rules. Allocations track reserved/received/remaining and receiving is idempotent; deleting a held invoice releases its reservation, saving it flips Reserved to Posted, and posted edits re-sync or conflict. Purchase returns do not reopen order remaining.
