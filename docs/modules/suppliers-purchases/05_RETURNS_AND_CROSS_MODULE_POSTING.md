# Purchase Returns and Cross-Module Posting

## Legacy return evidence

`Back_purchase_header` contains 3 rows and `Back_purchase_details` contains 61 rows. The composite return-line key is `(back_purchase_id, details_id)`. All 61 detail rows match a return header, all return products match `Products`, all three vendors match `Vendor`, all three stores match `Stores`, and all three actor references match `Employee` in the aggregate profile.

The return header has `back_purchase_id`, store/vendor, `total`, raw `class`, `bill_number`, `gf_id`, product count, notes, actor, and insert date. The detail has product/counter, amount, expiry, sell/buy/tax prices, actor/date, but no proven original `purchase_id` or original purchase-line foreign key. `details_id` is not a safe cross-table link: it is not globally unique in the purchase or return details tables.

`Purchase_header.back_number` had 811 non-blank values and zero numeric matches to `Back_purchase_header.back_purchase_id`. The field cannot be treated as a verified return relationship. The profile also found `Purchase_header.back` = `1` for one header and `Purchase_details.back` = `1` for 23 lines, but the flag semantics are UNKNOWN.

## Classification and preservation

| Evidence | Classification | Decision |
|---|---|---|
| Return header/detail internal linkage | VERIFIED | Migrate deterministically with source composite keys. |
| Return product/store/vendor/actor references | VERIFIED candidate coverage | Preserve source references and map through Products, Stores, Vendor, Employees. |
| Return to original purchase document | UNKNOWN | Link only with a verified business/source relation; otherwise retain an explicit unlinked legacy return. |
| Return to original purchase line | UNKNOWN | Never join by `details_id` alone. |
| Return stock effect | UNKNOWN | Do not infer from row existence or flags. |
| Return financial effect | UNKNOWN | CashFinancial validates `gf_id` and accounting meaning. |
| Return quantity unit | UNKNOWN | Preserve raw amount; no conversion without unit evidence. |

## Proposed target return workflow

Purchases owns the return request and document lifecycle. A return can be:

1. `Draft`: no stock or financial effect.
2. `Approved`: authorized return quantity and reason, linked to a posted purchase line or explicitly marked legacy-unlinked.
3. `StockPostingPending`: Inventory intent created with idempotency key.
4. `FinancialPostingPending`: CashFinancial intent awaits approved accounting effect.
5. `Posted`: all required effects committed.
6. `Rejected`, `Cancelled`, or `PostingFailed`: explicit reason and recovery path.

For a verified linked return, the service validates the returnable quantity against accepted quantity minus prior returns under one unit model. For an unlinked historical row, migration preserves the return but does not invent an available quantity or reverse stock automatically.

## Inventory contract boundary

Purchases sends an immutable movement intent containing source return document ID, line ID, product identity, store, raw quantity/unit evidence, approved normalized quantity if available, expiry/batch evidence, reason, actor, and idempotency key. Inventory validates and owns the compensating movement. A retry of the same source return cannot create another movement.

If Inventory rejects the intent because unit, product, store, expiry, batch, or quantity is unresolved, the return stays in an actionable pending/rejected state. It is not marked posted.

## CashFinancial contract boundary

Purchases sends a proposed commercial return effect containing source return ID, supplier identity, reconciled amount, source price/discount/tax-like snapshots, and reference to the original approved financial effect when known. CashFinancial decides whether it is a supplier credit, payable reduction, refund, or historical-only record. Purchases does not write a ledger or infer payment from `total` or `gf_id`.

The exact CashFinancial profile found all 3 `Back_purchase_header.gf_id` references matched a financial row, but none matched the candidate `gf_value=total` formula; those 3 financial IDs also appear in the Sales reference family. This confirms candidate coverage only and strengthens the rule that purchase-return effects require source-aware classification, not direct `gf_id` posting.

## Double-effect prevention

- Use a unique posting reference per return document and per effect type.
- Persist the result or failure reason of each Inventory/CashFinancial effect.
- Never post from both a migrated historical snapshot and a replayed legacy event unless an owner-approved reconciliation explicitly proves they are different effects.
- Never convert an unlinked historical return into a current operational return without review.
