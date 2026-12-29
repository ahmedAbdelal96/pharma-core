# Inventory Owner Decision Package — 2026-11-22

## Purpose and evidence boundary

This package separates technical conclusions that are supported by the available aggregate evidence from decisions that require pharmacy-owner approval. It does not authorize legacy import, opening-stock activation, stock posting, rounding, or a live legacy connection.

Evidence available and replay-verified:

- Historical aggregate profiling from the isolated database `PharmaCoreLegacyAnalysis_20261117`, previously verified `ONLINE` and `READ_ONLY`.
- `Product_Amount`: 9,692 rows, one store, 3,779 products, 19 counter values, 859 fractional quantities, 0 negative current quantities, 241 null expiry values.
- `Product_amount_Change`: 55,465 rows; 15,048 increases, 40,415 decreases, 8 rows with a negative endpoint, 2 unchanged rows.
- `Product_amount_update`: 689 rows; 105 increases, 582 decreases, no negative endpoint.
- `Product_amount_reg_update`: 2,996 rows; 2,994 unchanged, 2 decreases.
- `Shortcoming`: 6,433 rows; 2,450 product candidates matched and 3,983 unmatched; 1,584 vendor keys null and 4,849 non-null candidates unmatched.
- `Start_stock_*` and `Store_convert_*`: zero rows in the historical profile.
- Product/store candidate joins for the profiled stock and change families matched without orphan candidates; the source database declares no foreign keys.
- The nine inventory and eleven unit-validation result sets matched the twenty local CSV files exactly in schema, row count, and values after rerunning the guarded SQL through .NET SqlClient.

The verified output is aggregate-only. Factor, operation-code, parent-link, and source-semantic conclusions remain bounded where the scripts intentionally do not expose row-level records.

## Compatibility matrix

| Legacy source/relationship | Verified evidence | Classification | PostgreSQL treatment | Import disposition |
|---|---|---|---|---|
| `Product_Amount` composite `(store_id, product_id, counter_id)` | Key shape, 9,692 rows, product/store candidate joins | VERIFIED shape; UNKNOWN current/batch meaning | Preserve complete source tuple, raw quantity, expiry, prices, and counter evidence in `LegacyStockSnapshot` | PRESERVED-ONLY until source semantics and mapping are approved |
| `Product_Amount.amount` | `decimal(18,3)`, 859 fractional rows, range `0.000..526.000` | VERIFIED storage/distribution; UNKNOWN business scale | Keep raw text independently from exact packaging rational and approved operational decimal | PRESERVED-ONLY; no silent rounding |
| `Product_amount_Change` | Old/new quantity history, 55,465 rows, mixed transitions | VERIFIED history shape; UNKNOWN movement completeness | Preserve source row/key/type/actor/time and raw old/new values | PRESERVED-ONLY; never replay automatically |
| `Product_amount_update` | 689 old/new rows and `product_unit` field | VERIFIED history shape; UNKNOWN correction semantics | Preserve as update evidence with source identity and mapping version | PRESERVED-ONLY |
| `Product_amount_reg_update` | 2,996 rows and `paru_id` | VERIFIED history shape; UNKNOWN parent/lifecycle semantics | Preserve parent/source references and unresolved mapping state | PRESERVED-ONLY |
| `Products` ↔ stock/change product IDs | All profiled candidates matched | VERIFIED candidate relationship; source has no FK | Resolve only through reviewed ProductsCatalog mapping | MAPPED candidate; not posting authorization |
| `Stores` ↔ stock/change store IDs | Candidate joins matched; two source Stores rows | VERIFIED candidate relationship; active/branch meaning UNKNOWN | Preserve source store identity and target mapping evidence | DEFERRED activation until scope policy |
| `Product_units` ↔ transaction/unit fields | 47 dictionary rows; cross-workflow namespace not proven | VERIFIED dictionary existence; UNKNOWN universal semantics | Preserve source unit IDs/labels; use approved product packaging only | PRESERVED-ONLY until validation |
| Purchase/sale/return lines | Populations and product joins profiled; unit/effect/return linkage incomplete | VERIFIED row shape; UNKNOWN stock effect | Owning module snapshots source unit/factor/expiry and submits approved effects | DEFERRED |
| `Shortcoming` product/vendor references | 2,450 product matches; 3,983 product candidates unmatched; vendor candidates unmatched | VERIFIED anomaly counts; UNKNOWN namespace/corruption | Preserve raw keys and explicit reconciliation status | PRESERVED-ONLY or REJECTED after row-level mapping review; never guess |
| `Start_stock_*` | Zero rows | VERIFIED population; UNKNOWN historical workflow meaning | Preserve schema evidence only | DEFERRED |
| `Store_convert_*` | Zero rows | VERIFIED population; UNKNOWN transfer semantics | Preserve schema evidence only | DEFERRED |

The classifications are intentionally non-overlapping at the treatment boundary: a row is not both an operationally accepted record and preserved-only evidence. No row-level accepted/mapped/rejected totals are claimed until the guarded restore run is repeated and a mapping manifest exists.

## INV-D01 through INV-D12

| Decision | Evidence-supported technical conclusion | Remaining owner approval |
|---|---|---|
| INV-D01 — `Product_Amount` meaning | Treat it as a legacy snapshot candidate, not a proven current balance or batch ledger; 9,692 rows have no duplicate composite keys, but 1,955/3,779 product-store groups use multiple counters. | Confirm whether the pharmacy treats the row as current available stock and what `counter_id` represents. |
| INV-D02 — movement completeness | Change/update tables are history candidates, not a proven complete ledger; do not replay them. | Approve whether any verified subset may become historical movements. |
| INV-D03 — quantity source of truth | Technical target is Inventory-owned movements plus one approved opening baseline; never combine snapshot and replay. | Approve the cutover baseline and source-of-truth activation. |
| INV-D04 — precision/negative stock | Preserve raw decimal text; never copy legacy float as authority and never silently round. | Approve operational scale, rounding rule, fractional stock, and negative-stock behavior. |
| INV-D05 — `counter_id` | Keep it opaque source evidence; do not map it to batch, expiry lot, or unit. | Provide pharmacy evidence if counter has a documented business meaning. |
| INV-D06 — units/conversion | Product-specific factors are verified: among 166 box/strip/tablet definitions, 164 are divisible; 2 factor pairs are exceptions. Sales factor matching is 39,685/39,747 (99.844%), with 36 unit-slot and 26 factor exceptions. | Approve product-level source mappings, exception treatment, and the allowed conversion/posting policy. |
| INV-D07 — batch/expiry | Preserve nullable expiry and counter evidence; 241/9,692 snapshot rows have null expiry and all observed expiry times are midnight. No batch identity is verified. | Approve batch identity, expiry grouping, and historical missing-expiry treatment. |
| INV-D08 — FEFO/blocking | No evidence authorizes FEFO thresholds or expiry blocking. | Approve thresholds, warnings, and hard-block behavior. |
| INV-D09 — store/branch/transfer | Source store joins are usable as evidence, but active/branch semantics and transfer workflow are unresolved. | Approve store scope, branch behavior, and transfer authorization. |
| INV-D10 — shortage namespaces | Preserve all raw product/vendor keys; matched candidates may be reviewed, unmatched keys must not be guessed. | Approve reconciliation outcome for orphan product/vendor namespaces. |
| INV-D11 — returns | 1,381/1,388 sales returns match a current product unit/factor; 7 remain exceptions. Historical return eligibility and stock re-entry are still not proven. | Approve eligible return linkage and exception handling. |
| INV-D12 — cutover/late transactions | Require a frozen source timestamp, final snapshot, one baseline path, and explicit late-delta handling. | Approve cutover watermark, late-arrival policy, rollback, and sign-off. |

## Activation gate

Technical foundation is sufficient for evidence capture and reconciliation only. Inventory operational posting remains **NOT READY** until the current SQL Server validation is executed on an isolated read-only restore, source mappings are reconciled, and the owner approvals for INV-D01/D03/D04/D06/D07/D08/D09/D11/D12 are recorded. No frontend or posting code is enabled by this package.

## Owner-approved read-only history display — 2026-12-27

The pharmacy owner approved displaying preserved legacy product-linked rows as read-only source evidence in the product detail screen. The view may include `Product_Amount`, the three stock-change/update tables, `Product_Vendor`, purchase/sale detail rows, and return detail rows. It must retain source table and source fields, use the matched legacy product ID, and remain separate from the operational stock ledger and active sale-price state. This approval does not establish movement completeness, operation meaning, purchase accounting, or permission to replay any row.