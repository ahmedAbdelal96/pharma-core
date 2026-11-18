# Purchasing Requirements and Workflows

## Product intent

The purchasing domain supports the pharmacy team in maintaining الموردين, preparing and receiving فاتورة مشتريات, preserving historical line evidence, approving stock and financial effects, and handling مرتجع مشتريات without duplicate postings. The workflows below distinguish observed legacy structures from future proposed behavior.

## Actors and permission boundary

| Actor | Proposed responsibility | Evidence status |
|---|---|---|
| Purchasing clerk | Search supplier, prepare document, enter الأصناف, quantities, prices, بونص, expiry evidence | PROPOSED workflow; legacy actor fields exist. |
| Receiving operator | Confirm physical استلام البضاعة and resolve unit/expiry exceptions | PROPOSED; not proven by a dedicated legacy receiving table. |
| Purchasing supervisor | Approve correction, posting, duplicate invoice exception, and return | PROPOSED authorization boundary. |
| Pharmacist/stock controller | Review product/unit/expiry and stock effect | PROPOSED; Inventory owns effect. |
| Finance user | Review payable/cash interpretation and reconcile supplier balances | PROPOSED; CashFinancial owns effect. |
| Migration reviewer | Resolve source identity, rejected line, orphan return, and arithmetic discrepancies | PROPOSED migration role. |

Legacy `Purchase_header.insert_uid` joins to Employee for all 811 headers, and return/header actor IDs match the available Employee rows. This proves source actor references, not the meaning of permissions or approval.

## Proposed lifecycle

`Draft` → `ReadyForReview` → `ApprovedForPosting` → `PostingInProgress` → `Posted`.

Alternative terminal or recovery states: `Rejected`, `PostingFailed`, `CancelledBeforePosting`, `ReversedByReturn`, and `ImportedHistoricalUnposted`. These are PROPOSED labels. Raw legacy `class`, `back`, `sell_back`, and related fields remain attached without decoding.

### Prepare purchase document

1. Select a target supplier without merging unresolved Vendor/Company identities.
2. Add a product resolved through ProductsCatalog public identity and approved commercial relationship.
3. Capture original source-like quantity, unit evidence, price, discount/tax-like values, bonus, expiry, and optional batch evidence.
4. Validate required store and source actor; preserve original values and do not default missing money to zero.
5. Save a draft with no Inventory or CashFinancial effect.

### Review and approve

1. Recalculate authoritative totals on the backend from an approved formula, not in the browser.
2. Show duplicate invoice warnings using supplier/store/period/document evidence; a bill number alone is not globally unique because one duplicate excess was profiled.
3. Block approval when product, store, unit, quantity, expiry/batch, or commercial meaning is unresolved.
4. Require permission and audit reason for changes after review.

### Post received stock

1. Confirm the accepted lines and receiving event.
2. Send an idempotent in-process movement intent to Inventory with source purchase/document/line identifiers.
3. Inventory validates stock identity, approved unit conversion, quantity precision, store, and expiry/batch rules.
4. CashFinancial receives a separate approved financial intent only when accounting semantics are known.
5. The document becomes `Posted` only when required effects are committed or the workflow records an explicit recoverable pending state. A retry reuses the same idempotency key and cannot add stock twice.

### Correct before posting

Draft corrections are allowed by the owner. Posted documents are immutable. Correction is a new revision or explicit reversal with actor, reason, and source reference; direct mutation of historical line snapshots is prohibited.

### Purchase return

1. Select an approved posted purchase line when a verified source relationship exists.
2. Validate returnable quantity against previously returned/accepted quantity under the approved unit model.
3. Capture return price, discount/tax-like fields, expiry/batch evidence, and reason.
4. Inventory posts a compensating movement only once; CashFinancial posts a compensating financial effect only once.
5. Unlinked legacy returns remain historical exceptions and do not receive fabricated original-line links.

## Failure and recovery invariants

- A draft is never inventory or financial truth.
- A purchase is not fully posted if a required stock effect fails.
- A failed posting is retryable by stable source/document/line idempotency keys.
- Unknown units or ambiguous product identity block stock posting rather than applying a default conversion.
- A rejected import row stays rejected/quarantined, not operational inventory.
- A print failure, browser refresh, or retried request cannot create a second purchase or second stock movement.
- A return cannot exceed an approved returnable amount and cannot reverse the same movement twice.

## Legacy evidence versus proposed workflows

| Workflow | Legacy evidence | Status |
|---|---|---|
| Supplier master | Vendor table and Product_Vendor links | VERIFIED structure; operational lifecycle INFERRED |
| Purchase header/detail | 811 headers and 13,555 child rows with complete candidate joins | VERIFIED structure; posting meaning UNKNOWN |
| Temporary purchase draft | 3 Temp_Purchase_header and 79 Temp_Purchase_details rows | VERIFIED data exists; lifecycle UNKNOWN |
| Purchase order | Order tables exist but both contain zero rows; all 811 purchase `order_id` candidates unmatched | VERIFIED absence of active evidence; future workflow PROPOSED |
| Goods receiving | No dedicated receiving table or proven flag semantics | PROPOSED only |
| Purchase return | 3 headers and 61 details with complete internal linkage | VERIFIED return-shaped history; original purchase linkage UNKNOWN |
| Supplier payment | Gedo_Financial/Gedo_Vendors candidates only | Financial meaning UNKNOWN |

## Acceptance gates before implementation

Product and pharmacy owners must approve the lifecycle states, who may approve/post/return, the receiving boundary, negative/partial stock behavior, duplicate invoice policy, and whether historical rows can be marked imported-posted or historical-unposted. No UI or API implementation should begin before these decisions are recorded.
