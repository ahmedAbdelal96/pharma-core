# Sales Units, Pricing, and Document Semantics

## Quantity and unit evidence

`Sales_details.amount` is a SQL Server `float` with 39,747 positive values; 89 are fractional and the range is `0.05`–`54`. `sale_unit` contains many raw integer values, and `sale_unit_change` is positive for every exact detail row with range `1`–`1,000`. `counter_id` has 18 distinct values. None of these observations proves a box/strip/tablet conversion or a batch identity.

`Back_Sales_details.back_amount` is positive for all 1,388 return lines, with 4 fractional values. Return `back_unit` has the same style of opaque integer buckets. The source does not provide a safe universal base unit.

ProductsCatalog owns approved product packaging/sellable-unit definitions. Sales requests the definition and passes raw source evidence. Inventory decides whether the normalized quantity is valid for stock posting. An unresolved conversion blocks posting; it is never silently rounded or multiplied.

## Field classifications

| Field | Evidence | Classification | Safe decision |
|---|---|---|---|
| `amount` | Positive `float`, 89 fractional | VERIFIED distribution; unit UNKNOWN | Preserve raw precision; normalize only through approved unit contract. |
| `sale_unit` | Raw integer buckets, many values | VERIFIED source field; meaning UNKNOWN | Preserve raw value; do not name it علبة/شريط/قرص by number. |
| `sale_unit_change` | Positive 1–1,000 | VERIFIED distribution; conversion meaning UNKNOWN | Preserve source value and validation outcome. |
| `counter_id` | 18 values, 1–18 | VERIFIED source dimension; batch meaning UNKNOWN | Preserve opaque key; no batch inference. |
| `sell_price` | Positive line money, 0.35–750 | VERIFIED historical line snapshot | Sales owns captured price snapshot; Products owns current catalog price. |
| `buy_price` | Positive line money, 0.22–585 | VERIFIED historical cost-like snapshot | Preserve; CashFinancial/Reports decide use. |
| `disc_money` | Zero for all exact sale lines | VERIFIED distribution; discount absence not proven | Preserve raw zero; do not assume future discount rule. |
| `disc_per` | Non-null, no negative values in profile | VERIFIED distribution; precedence UNKNOWN | Preserve source value; formula approval required. |
| `total_sell` | Positive line money, 1–1,620 | VERIFIED historical line total candidate | Preserve; do not treat as approved formula. |
| `total_product_disc` | Non-zero in only 6 exact headers, max 10.88 | VERIFIED distribution; meaning UNKNOWN | Preserve source snapshot and reconcile. |
| `network_money` | Zero for all exact headers | VERIFIED distribution; network payment unsupported in this snapshot | Do not design a live card flow as legacy fact. |
| `money_change` | Extreme maximum `6,224,000,396,145` | VERIFIED anomaly | Block formula adoption until sentinel/data-quality interpretation is approved. |

## Arithmetic diagnostics

The safe candidate comparison produced:

| Candidate comparison | Within `0.01` |
|---|---:|
| `bill_money_befor` vs summed `total_sell` | 24,656/24,656 |
| `total_bill` vs summed `total_sell` | 23,512/24,656 |
| `total_after_disc` vs summed `total_sell` | 22,260/24,656 |
| `total_bill_net` vs summed `total_sell` | 19,756/24,656 |
| `total_bill` vs summed `total_sell - total_disc_money` | 23,512/24,656 |

By raw `class`/`sale_class`, class `0` has 1,144 headers outside the simple `total_bill` diagnostic with maximum difference `758`; class `1` has 40 headers all within the diagnostic. This is evidence for a class/status-specific investigation, not proof that class `0` is a particular sale type.

The diagnostic deliberately does not define tax, discount, profit, cost, or change formulas. The backend must use an owner-approved decimal/rounding policy and preserve source snapshots for reconciliation.

## Commercial separation

1. Products catalog price: current reference only.
2. Sale-line captured price: immutable historical snapshot.
3. Line/document discount: separate captured fields until precedence is approved.
4. Collected money: payment intent/confirmation owned by Sales/CashFinancial boundary.
5. Customer debt/credit: Customers/CashFinancial policy only.
6. Cost/profit: Reports/finance definition only; never inferred from `buy_price` and `sell_price` alone.
