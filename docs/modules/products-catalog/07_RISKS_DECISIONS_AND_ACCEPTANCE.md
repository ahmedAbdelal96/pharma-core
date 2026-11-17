# Products and Catalog Risks, Decisions, and Acceptance

| Field | Value |
|---|---|
| Status | READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED BY OPEN DECISIONS |
| Evidence basis | [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md), central [decision register](../../decisions/DECISION_REGISTER.md) |
| Review scope | Product, pharmacy business, database, migration, backend, frontend, UX, security, QA |

## Confirmed strengths

- The Products boundary is separated from Inventory stock truth and Purchases/Sales transaction truth.
- `Products` source identity and historical references are preserved instead of being merged by name.
- Product/vendor, product/stock, purchase-line, and sales-line candidate joins are documented with counts.
- Barcode-like fields, duplicate indicators, nulls, flags, money, float quantities, and unresolved unit fields are called out explicitly.
- `Back_Sales_details` is now assigned to Sales as historical return detail, while LegacyImport retains technical migration responsibility.
- The future UX includes ambiguity, conflict, permission, loading, empty, and reconciliation states in natural pharmacy terminology.

## Material risks

| Risk | Consequence | Control/gate |
|---|---|---|
| Treating a code field as a unique barcode | Wrong صنف at the الكاشير or lost historical references | Profile collisions by field/scope; block ambiguous resolution |
| Guessing box/strip/tablet ratios | Stock drift, unsafe dispensing, unreconcilable invoices | Unit evidence and owner-approved conversion invariant before posting |
| Using current catalog values for old documents | Historical totals and audit trail change over time | Transaction modules store immutable line snapshots |
| Merging `Companys` and `Vendor` | Incorrect supplier/manufacturer identity and balances | Preserve separate source identities; approve role mapping |
| Making `active`/`deleted` semantics automatic | Historical records disappear or become selectable incorrectly | Preserve raw flags; approve lifecycle mapping |
| Products writing stock | Duplicate balance truth and race conditions | Inventory-only movement/balance ownership and public read contracts |
| Enforcing target constraints too early | Valid legacy history is rejected or defaulted silently | Staging/reject reports and expand/validate mapping before constraints |
| Ignoring return detail linkage | Stock/cash reversal cannot be reconciled | Quantify `Back_Sales_details` joins before posting effects |
| Treating classification names as legal/pharmacy meaning | Wrong safety or reporting decisions | Keep group/description/dose/classification concepts separate |

## Open decisions

| ID | Decision | Current position | Owner |
|---|---|---|---|
| PC-D01 | Canonical product identity and source-ID retention | Preserve `Products.product_id` as source tuple; no name/code merge | Product + Architecture |
| PC-D02 | Barcode/code scopes and collision handling | Multiple candidates allowed; exact scope and uniqueness remain open | Product + Pharmacy owner |
| PC-D03 | Unit vocabulary and conversion | Preserve raw values; no box/strip/tablet ratio until verified | Pharmacy owner + Inventory |
| PC-D04 | Company/manufacturer/distributor/supplier roles | Keep `Companys` and `Vendor` distinct; role mapping open | Product + Purchases |
| PC-D05 | Product lifecycle and deleted/active flags | Preserve raw flags; target lifecycle mapping open | Product owner |
| PC-D06 | Catalog price authority | Catalog inputs are not historical sale/purchase truth; current authority open | Product + Sales + Purchases |
| PC-D07 | Duplicate product merge policy | No automatic merge; reviewed reversible mapping required | Product + Migration owner |
| PC-D08 | `Back_Sales_details` parent/original-line linkage | Sales candidate ownership is assigned; quantified joins and posting semantics open | Sales + Inventory + CashFinancial |
| PC-D09 | `Sale_classes` meaning | Sales reference candidate; usage and target meaning open | Sales owner |

These decisions are also recorded centrally as D-014 and D-015 where they affect product-wide policy.

## Acceptance checklist

- [x] Exact relevant table names and row counts are linked to the legacy inventory.
- [x] Important schema fields are separated from operational meanings.
- [x] Product identity, codes, barcode candidates, nulls, duplicates, and lifecycle flags have explicit handling.
- [x] Unit conversion is an explicit blocker, not a guessed rule.
- [x] Inventory, Purchases, and Sales ownership and read boundaries are explicit.
- [x] Historical purchase/sale/return line snapshots and source IDs are protected.
- [x] UX states, RTL/mixed-direction behavior, and natural pharmacy language are specified.
- [x] Migration ordering, rejects, idempotency, and exact-count reconciliation are specified.
- [x] Four generic legacy rows have candidate owners and evidence limits documented.
- [ ] Product owner approves identity/barcode/lifecycle rules.
- [ ] Pharmacy owner approves units, conversion, expiry, and classification semantics.
- [ ] Dependent module owners approve read contracts and historical snapshot boundaries.
- [ ] Targeted aggregate profiling resolves the listed evidence gaps.

## Readiness statement

`READY FOR OWNER REVIEW` means the study is internally consistent and traceable enough for product and pharmacy owners to approve or reject the open decisions. It does not mean the module is implemented, migration-safe for production, or authorized for API/table/frontend work.
