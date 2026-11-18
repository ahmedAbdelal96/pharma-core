# Purchase-Line Commercial and Unit Semantics

## Evidence summary

The critical result is negative: the verified `Purchase_details` schema has no explicit purchase-unit column. `Purchase_details.amount` is a `float`, all 13,555 values are positive, and 257 are fractional (range `0.16`–`527`). `bouns` is non-null and zero in 13,554 rows with one positive value of `10`. These observations do not prove boxes, strips, tablets, base units, or any conversion ratio.

`Purchase_details.counter_id` is a required decimal source field, but the existing Inventory study found no evidence that it is a batch identifier. It must remain opaque until an operational trace proves otherwise.

## Field classification

| Field | Observed type/evidence | Classification | Safe target decision |
|---|---|---|---|
| `Purchase_details.amount` | `float`, 13,555 positive, 257 fractional | VERIFIED value distribution; business unit UNKNOWN | Preserve raw value and precision; do not normalize to base units without approved conversion. |
| `Purchase_details.bouns` | `float`, one positive row, max 10 | VERIFIED distribution; free-quantity meaning INFERRED | Preserve raw field; bonus stock effect requires explicit policy. |
| `Purchase_details.counter_id` | required decimal | VERIFIED source identifier; batch/unit meaning UNKNOWN | Preserve opaque source key; never label as batch automatically. |
| `Purchase_details.buy_price` | SQL Server `money`, all positive, range 0.99–1,343.70 | VERIFIED historical value | Preserve line snapshot as money input; do not treat as current catalog price. |
| `Purchase_details.sell_price` | SQL Server `money`, all positive | VERIFIED historical value | Preserve line snapshot; Products owns current catalog price. |
| `Purchase_details.gain_price` | SQL Server `money`, 32 zero rows | VERIFIED field distribution; formula UNKNOWN | Preserve raw value; no profit calculation until approved. |
| `Purchase_details.tax_price` | SQL Server `money`, 13,480 zero and 75 non-zero | VERIFIED distribution; legal meaning UNKNOWN | Preserve raw tax-like value; CashFinancial/owner validates treatment. |
| `Purchase_details.exp_date` | `datetime`, 644 null, all observed non-null midnight | VERIFIED date evidence | Preserve nullable source date and precision evidence; expiry policy remains open. |
| `Product_Vendor.buy_price` | all 6,092 positive, range 0.99–1,343.70 | VERIFIED commercial association value | Keep separate from historical invoice-line cost. |
| `Product_Vendor.product_disc1..3` | 6,072 rows have some non-zero discount field | VERIFIED distribution; discount meaning UNKNOWN | Preserve raw fields and source association; no automatic invoice formula. |
| `Purchase_header.bill_disc_per` | zero in all 811 | VERIFIED distribution; discount behavior UNKNOWN | Preserve raw zero; do not assume discount feature absent historically. |
| `Purchase_header.bill_disc_money` | zero in all 811 | VERIFIED distribution | Preserve raw value; no defaulting rule for future data. |
| `Purchase_header.bill_other_expenses` | non-zero in 15 rows; max 1,027 | VERIFIED distribution; charge meaning UNKNOWN | Preserve as separate charge candidate; reconcile before total formula. |
| `Purchase_header.bill_tax` | zero in all 811 | VERIFIED distribution; legal meaning UNKNOWN | Preserve raw value; do not infer VAT behavior. |
| `Purchase_header.total_bill` | 0.99–23,007.646, non-zero | VERIFIED historical header total | Preserve as snapshot; reconcile with approved formula before posting. |
| `Back_purchase_details.amount` | 61 positive integers, range 1–5 | VERIFIED distribution; unit UNKNOWN | Preserve raw return quantity; validate against target returnable quantity only after unit policy. |
| `Back_purchase_details.buy_price` | positive 9.36–468 | VERIFIED historical return value | Preserve return-line snapshot; no automatic valuation formula. |

## Units and packaging boundary

ProductsCatalog owns the approved product packaging vocabulary from `Product_units` and the product's verified packaging definitions. Purchases captures the source unit evidence and asks Products for a validated unit interpretation. Inventory owns normalized stock quantity and rejects a movement intent when conversion or precision is unresolved.

The target contract should carry both:

- `sourceQuantity` and raw source unit/counter evidence;
- `approvedQuantity` and `approvedUnit` only after Products/Inventory validation;
- a conversion decision reference explaining the ratio and evidence;
- whether bonus is included in received stock quantity, kept separate, or rejected pending approval.

No silent ratio from `product_unit1`, `product_unit2`, `product_unit3`, `product_unit1_2`, or `product_unit1_3` may be applied merely because those fields exist. The Products study must define their meaning with pharmacy owner evidence.

## Proposed commercial separation

1. Catalog reference price: current Products value, not a historical purchase fact.
2. Supplier commercial offer: Product_Vendor price/discount candidate, with effective-history uncertainty.
3. Invoice line snapshot: immutable purchase-line price/discount/tax/charge values from the document.
4. Inventory valuation input: only an approved, reconciled cost value sent to Inventory.
5. Financial posting amount: only CashFinancial's approved calculation, never duplicated in Purchases.

## Arithmetic evidence

The diagnostic `SUM(amount * buy_price)` versus `Purchase_header.total_bill` was within `0.01` for 742/811 headers and outside it for 69, with maximum absolute difference `1,027`. Since header other expenses can reach `1,027`, that field may explain some differences, but this is an inference, not a formula approval. A future reconciliation must separately test line discounts, bonus, tax-like fields, charges, returns, rounding, and status buckets.

All three return headers matched the simple `amount * buy_price` diagnostic within `0.01`; the sample is too small to establish a universal formula.

## Required owner decisions

- What unit did `amount` represent in the legacy application for each product/workflow?
- Is `bouns` free stock, a commercial discount, or another quantity?
- Is bonus included in Inventory received quantity and supplier payable quantity?
- What are the conversion ratios and precision rules for each product?
- Are expiry dates month/year business dates despite SQL `datetime` storage?
- Are `tax_price`, `co_tax_price`, `gain_price`, `bill_tax`, and `bill_other_expenses` legally/commercially distinct?
