# ProductsCatalog module

ProductsCatalog owns the modern catalog identity and safe identifier resolution boundary. It does not own stock balances, batches, expiry posting, purchase/sale documents, supplier lifecycle, financial calculations, or legacy import execution.

## Delivered operational slice

- Server-side paginated product search across Arabic/English names, scientific-name candidates, source IDs, and identifiers.
- Product create/edit with source identity preservation, lifecycle (`Draft`, `Active`, `Retired`), optimistic `xmin` concurrency, and centralized mutation audit.
- Multiple identifier candidates with raw value/provenance, leading-zero preservation, no global uniqueness assumption, and explicit `NO_MATCH`, `SINGLE_MATCH`, or `AMBIGUOUS_MATCHES` resolution.
- Exact-name duplicate review candidates without automatic merge or destructive selection.
- Raw legacy flag/reference/unit evidence fields remain separate from modern lifecycle and unit approval. No box/strip/tablet conversion is enabled.
- Retire/restore are soft lifecycle operations. Products referenced by future historical documents must never be hard-deleted.

Identifier writes require `products.barcode.manage` in addition to the owning product mutation permission. Product history uses the shared audit query boundary and requires the existing audit permission.

## Deferred by evidence policy

The module deliberately does not interpret `Products` active/deleted flags, `product_unit*`, `product_sale_unit`, `company_id`, `group_id`, `pd_id`, `site_id`, price fields, controlled-drug flags, expiry behavior, or `Product_Vendor` roles. These values remain raw evidence until the documented owner decisions and targeted profiles are approved.

Future Inventory, Purchases, Sales, Reports, and LegacyImport code must use public interfaces rather than this module's entities or private services.
