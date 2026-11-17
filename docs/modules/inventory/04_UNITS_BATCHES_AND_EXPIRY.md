# Inventory Units, Packaging, Batches, and Expiry

| Field | Value |
|---|---|
| Status | PROPOSED — IMPLEMENTATION BLOCKED BY SOURCE PROFILING AND OWNER DECISIONS |
| Evidence | [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md), [Products study](../products-catalog/01_LEGACY_DISCOVERY.md), [pharmacy safety reference](../../../.agents/skills/pharma-frontend-architect/references/pharmacy-domain-safety.md) |
| Implementation status | No conversion, batch rule, expiry rule, or UI is implemented |

## Separate concepts

| Concept | Meaning | Legacy evidence | Safe current position |
|---|---|---|---|
| Unit vocabulary | Names/codes such as a pharmacy unit | `Product_units` 47 rows | Products owns vocabulary; names do not prove conversions |
| Product packaging definition | Product-specific relationship between units | `Products.product_unit1..3`, `product_unit1_2`, `product_unit1_3`, `product_sale_unit`, `product_unit1_sale` | Preserve raw values; conversion is unresolved |
| Stock base unit | Unit in which Inventory stores authoritative quantity | No verified source definition | Must be approved before posting |
| Purchase unit | Unit/quantity captured in purchase receiving | `Purchase_details.amount`, no explicit unit column in the listed schema; product/counter fields exist | Preserve raw line values; do not assume base unit |
| Sale unit | Unit used by sale/return lines | `Sales_details.sale_unit`, `sale_unit_change`, `back_unit`, `back_unit_change` | Preserve raw fields; meaning and conversion are UNKNOWN |
| Stock change unit | Unit-like value in corrections/opening/transfers | `product_unit`, `unit_id`, `unit_change` in change/opening/transfer structures | Preserve source values; no conversion inference |
| Batch identity | Manufacturer/production lot identity | No `batch_id`/lot column evidenced in relevant tables | Not available from current schema evidence |
| Expiry | Time/date associated with stock or line | `exp_date`/`new_exp_date`/`old_exp_date` across stock and documents | Nullable source date; precision and business interpretation open |

## Unit findings

- The source unit dictionary is exactly `Product_units`; there is no exact `Product_Unit` table in the inventory.
- `Product_Amount.amount` is `decimal(18,3)`, while change/update and transaction amounts commonly use SQL Server `float`; this is a storage fact, not a business permission for arbitrary fractional stock.
- `Product_units.unit_id` appears in zero-row opening/transfer details and `product_unit` appears in change/update tables. These fields are not enough to prove that the same unit namespace is used across every workflow.
- `Sales_details.sale_unit` is an `int`; `sale_unit_change` is decimal; purchase lines have `amount` and `bouns` but no explicit unit column in the documented schema. These differences make a direct universal conversion unsafe.
- `counter_id` occurs in many line/stock records but is not evidenced as a batch, unit, shelf, or terminal. It remains an opaque source dimension.

## Required conversion representation

The future design should use ProductsCatalog's approved product-specific packaging definition. Inventory consumes that public contract; it does not maintain a competing conversion table. A conversion is valid only when it identifies source unit, target/base unit, exact factor, rounding/fraction policy, evidence/provenance, and effective validity.

Unresolved source values are represented as `UnresolvedUnitMapping`/reject evidence in the migration boundary, not coerced to one, rounded, or treated as tablets. A line cannot post until its quantity unit is approved and convertible to the stock base unit.

## Batch and expiry alternatives

| Alternative | Strength | Risk | Recommendation |
|---|---|---|---|
| A. Expiry-only stock grouping | Fits available `exp_date` evidence; supports visibility by expiry | Cannot prove manufacturer lot; same expiry may combine distinct lots | Safe for legacy records only when explicitly labeled as expiry grouping |
| B. Explicit batch tracking for new/verified records | Strong traceability and future returns/recall | Legacy historical rows remain unbatched; migration needs an unknown-batch state | Recommended target direction if pharmacy owner confirms need |
| C. Treat `counter_id` as batch | Uses an existing column | No evidence proves meaning; can corrupt identity and reconciliation | Prohibited until independently verified |

The design should support a nullable expiry and an explicit `batch_identity_status` such as verified, absent, unknown, or not supplied. It must not infer a batch number from `counter_id` or create a synthetic batch that looks real.

## Expiry policy options

- **Visibility only:** show expiry and near-expiry reports; Sales policy decides whether dispensing is blocked.
- **Backend blocking:** Inventory returns an availability decision that prevents expired stock only after legal/product approval.
- **FEFO allocation:** Inventory selects the earliest eligible expiry only after batch/quantity semantics and operational requirements are verified.

No option is approved by this document. Month/year versus date-only semantics must be preserved rather than converting month/year to the first day of a month. Null or invalid dates remain explicit and are excluded from unsafe assumptions.

## Returns and traceability

Purchase and sales returns must carry the original product identity, unit, quantity, and available expiry/batch evidence. A return-to-stock decision cannot be made from product identity alone. If the source return has no reliable batch linkage, preserve it as unlinked/unknown and require an approved exception path.

## Implementation blockers

Before Inventory posting is implemented, obtain aggregate profiles for unit values, fractional quantities, expiry precision/sentinels, product/counter combinations, and return links. Then approve base unit, conversion, rounding, batch, expiry, near-expiry, expired-stock, FEFO, and return policies.
