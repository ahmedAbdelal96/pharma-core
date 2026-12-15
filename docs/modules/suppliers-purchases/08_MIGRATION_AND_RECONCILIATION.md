# Suppliers and Purchases Migration and Reconciliation

## Migration posture

Migration is deterministic, repeatable, and reviewable. It does not turn every legacy row into an operationally posted document. PostgreSQL becomes runtime source of truth only after source evidence, target mapping, and reconciliation gates pass.

## Implemented historical archive

The `LegacyPurchaseImporter` persists `Purchase_header` and `Back_purchase_header` as `legacy_purchase_evidence` and their source detail rows as `legacy_purchase_line_evidence`. Source identity is unique by `(lineage, table, complete source key)`. Raw JSON retains the original identifiers, actor, store, dates, commercial values, tax-like values, quantities, bonus, expiry, counter, and opaque flags. Supplier, store, and product references map only by stable source IDs. Missing links are explicit review reasons. Reruns update the same source identity and do not create modern purchase documents, receipts, stock movements, payables, or payments.

The Purchases archive endpoint supports server-side paging, source-kind/date/supplier filters, search by document number or source ID, and detail reads. Imported rows use `HistoricalUnposted` and cannot pass through operational purchase mutation routes. Temporary purchase rows remain source staging evidence and are counted separately.

Selected backup reconciliation: 811 purchase headers + 13,555 lines; 3 return headers + 61 lines; 814 historical documents and 13,616 historical lines. All supplier/store/product references mapped. All 13,616 lines retain unresolved unit review because the source contains no purchase-unit column and `counter_id` has no verified unit meaning. No original return-document-to-purchase-line linkage is asserted. The source simple-line arithmetic differs from 69/811 purchase header totals; raw totals and amounts are preserved without adjustment. The current development database retains 9,691 opening stock balances and has zero stock movements, modern purchases, receivables, or sales from this historical import.

Supplier import resolves missing/unusable source codes to stable `LEG-{Vendor ID}` internal codes while preserving the original source code separately. Missing names are displayed as an explicit source-ID placeholder and remain blocked. Supplier lifecycle is activated only for valid-name, source `active=1`, `deleted=0` rows. Customer flags remain lifecycle review evidence: all 25 source `active` values are zero-like, so customers remain inactive and no credit eligibility is granted. Verified product-supplier links to ready products are enabled independently from supplier lifecycle; blocked suppliers remain unavailable for purchases, and legacy prices remain unapproved. Manually changed rows are preserved.

## Minimum source coverage

| Source set | Required treatment |
|---|---|
| 161 `Vendor` rows | Preserve all source IDs and raw identity/status/contact fields; classify supplier role and duplicate candidates. |
| 1,221 `Companys` rows | Preserve all source IDs; keep separate from Vendor until role resolution. |
| 6,092 `Product_Vendor` rows | Preserve composite association and commercial fields; reconcile all product/vendor joins. |
| 833 `Gedo_Vendors` rows | Preserve all rows; classify 601 unmatched `gf_id` references explicitly. |
| 811 `Purchase_header` rows | Preserve headers, dates, source flags, totals, charges, raw references, and actor IDs. |
| 13,555 `Purchase_details` rows | Preserve composite source keys, raw quantities, prices, bonus, expiry, counter, flags, and audit fields. |
| 3 `Back_purchase_header` rows | Preserve return headers and raw financial/source references. |
| 61 `Back_purchase_details` rows | Preserve return lines and composite keys; no fabricated original purchase links. |
| 0 `Order_header`/`Order_details` rows | Record zero-row structure; defer operational migration. |
| 3/79 temporary rows | Quarantine as staging evidence; never treat as posted purchases without an approved lifecycle decision. |

## Source identity map

Use `(source_system='legacy-sqlserver', source_table, source_id)` for single keys and the complete ordered composite key for detail tables. Target IDs are new and never replace source IDs. The import stores mapping status: `Mapped`, `Ambiguous`, `Rejected`, `Deferred`, or `HistoricalUnposted` with a reason.

## Deterministic mapping rules

1. Map Products by approved source `product_id` identity; all 13,555 purchase lines and 61 return lines have product candidate matches in the profile.
2. Map Vendor by source `vendor_id`; all purchase and return headers and all Product_Vendor/Gedo_Vendors vendor candidates matched.
3. Map Companys by source `company_id`; do not merge with Vendor by text similarity.
4. Map Stores by source `store_id`; all observed purchase/return header candidates matched the two Stores rows.
5. Map actor IDs to Employees only as source attribution; all profiled purchase/return actor candidates matched, but this is not a permission or approval mapping.
6. Preserve the 810/811 unmatched `Purchase_header.gf_id` candidates and 601/833 unmatched Gedo_Vendors `gf_id` candidates as unresolved financial references.
7. Preserve `Purchase_header.order_id` as raw evidence; all 811 candidates were unmatched because order tables are empty.
8. Do not use `Purchase_header.back_number` as a return foreign key; the profile found zero numeric matches.

## Unit and posting gates

Every purchase/return line enters a quarantine or historical-unposted path until:

- product identity is mapped;
- store is mapped;
- raw quantity and precision are preserved;
- source unit/counter evidence is classified;
- approved unit conversion exists or the row is explicitly not stock-postable;
- expiry/batch policy is resolved for the target workflow;
- commercial and total reconciliation has a documented result;
- Inventory and, where applicable, CashFinancial effect is explicitly approved.

No default unit, zero money, default supplier, default employee, or guessed batch is allowed.

## Reconciliation gates

The migration run must produce aggregate evidence for:

- source/target row counts by table and status;
- source identity map uniqueness and rerun idempotency;
- header/detail counts and orphan counts;
- supplier/company/product/store/actor reference coverage;
- duplicate bill-number groups (one duplicate excess was observed);
- date basis and null/missing audit fields;
- quantity sign, fraction, and precision distributions;
- expiry nulls and precision/sentinel findings;
- header totals versus approved line formula, with 69/811 currently outside the simple `0.01` diagnostic;
- return counts, internal linkage, original-document linkage, and unlinked exceptions;
- financial candidate references and residuals without labeling raw fields as accounting facts;
- CashFinancial reference-family overlap, raw type combinations, amount/date candidate comparisons, and customer/supplier history formula diagnostics;
- stock movement count and quantity only after Inventory posting is approved.

The accepted tolerance is an owner decision. The current `0.01` comparison is a diagnostic threshold, not an approved reconciliation tolerance.

## Rerun, cutover, and late records

Import runs are identified by backup/source fingerprint and cutover timestamp. Re-running the same run updates reconciliation evidence without creating duplicate target identities or stock/financial effects. A later legacy transaction is handled by an explicit delta run or manual review; it must not silently overwrite the cutover baseline.

Historical records with unresolved semantics remain queryable as historical/unposted evidence. They are not converted into operational inventory or payable facts until a reviewed decision maps them.
