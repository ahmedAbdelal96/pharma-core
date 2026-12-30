# ProductsCatalog module

ProductsCatalog owns the modern catalog identity and safe identifier resolution boundary. It does not own stock balances, batches, expiry posting, purchase/sale documents, supplier lifecycle, financial calculations, or legacy import execution.

## Delivered operational slice

- Server-side paginated product search across Arabic/English names, scientific-name candidates, source IDs, and identifiers.
- Product create/edit with modern identity ownership, optimistic `xmin` concurrency, and centralized mutation audit. Ordinary edit cannot change lifecycle or legacy source identity.
- Multiple identifier candidates with raw value/provenance, leading-zero preservation, no global uniqueness assumption, and explicit `NO_MATCH`, `SINGLE_MATCH`, or `AMBIGUOUS_MATCHES` resolution.
- Exact-name duplicate review candidates without automatic merge or destructive selection.
- Raw legacy flag/reference/unit evidence fields remain separate from modern lifecycle and unit approval. No box/strip/tablet conversion is enabled.
- Retire/restore are soft lifecycle operations. Products referenced by future historical documents must never be hard-deleted.

Identifier writes require `products.barcode.manage` in addition to the owning product mutation permission. Product history uses the shared audit query boundary and requires the existing audit permission.

## Public reader contract

Other modules consume `IProductsCatalogReader` only. It returns a narrow `ProductCatalogReferenceResponse` containing product identity, lifecycle, identifier summary, and explicit unit-evidence status; it does not expose ProductsCatalog entities or allow mutation. Inventory uses this contract for product search and stock-detail identity.

Legacy source identity and legacy identifier provenance are migration-owned. The ordinary product endpoints reject source tuple input, preserve existing identifier IDs and provenance, reject removal of legacy identifiers, and route lifecycle changes through the reasoned retire/restore endpoints.

## Deferred by evidence policy

The module deliberately does not interpret `Products` active/deleted flags, `product_unit*`, `product_sale_unit`, `company_id`, `group_id`, `pd_id`, `site_id`, price fields, controlled-drug flags, expiry behavior, or `Product_Vendor` roles. These values remain raw evidence until the documented owner decisions and targeted profiles are approved.

Future Inventory, Purchases, Sales, Reports, and LegacyImport code must use public interfaces rather than this module's entities or private services.

## Owner product rules (2026-12-30)

`POST /api/products/quick` creates a workable item in one transaction from
the purchase-invoice modal (name, optional barcode, expiry-tracked checkbox,
base public/box price, flexible units with composition) and returns it ready
to drop onto the invoice line; duplicate barcode/name is rejected clearly.
`isExpiryTracked` controls whether purchase lines must carry an expiry date;
the same unified item structure serves medicines, cosmetics and supplies.
Smaller-unit sale prices derive exactly from the base public price and unit
composition (line totals round to the piaster only: 1 strip of a 100 EGP
3-strip box = 33.33, 2 = 66.67, 3 = 100); a manually fixed smaller-unit price
(`priceKind: Manual`) is preserved across base-price changes with a warning
that it differs from the automatic calculation. The barcode normally lives
on the full box, so scanning defaults to the largest unit; the internal item
code is never typed by the employee.

## Owner priorities 2026-12-30

- Bulk public-price preview/apply (`/api/products/prices/bulk/*`) accepts search-selected products or CSV `barcode,publicPrice` (2 MB, 1000 rows). Apply is all-or-nothing, stale-base-price checked, idempotent, audited, preserves manual-fixed smaller-unit prices, and enqueues labels only for changed base prices.
- Label queue (`/api/products/label-queue`) is separate from sale/purchase posting; print failure never blocks either. Single-price and purchase catalog base-price changes enqueue labels when the price actually changes. Printed labels cannot be cancelled; reprint from Printed state. Queue snapshots carry item code/ID (unique ProductCode/InternalCode, else legacy source ID) and supplier code only when the purchase supplier is known — never invented and never confused with the PrintBarcode value; responses include the current System Settings label layout for printing.
- Alternative data is documented only by explicit owner/pharmacist save: active ingredients, canonical strength, and controlled dosage form. `scientificNameCandidate` is only a prefill hint and never proves a match or therapeutic equivalence.
