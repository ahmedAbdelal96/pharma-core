# Supplier, Company, and Commercial Identity

## Ownership conclusion

`Vendor`, `Companys`, `Gedo_Vendors`, and `Product_Vendor` are not one proven entity. The target design keeps distinct concepts until a verified business relationship is approved:

| Concept | Evidence | Classification | Target owner | Decision |
|---|---|---|---|---|
| Supplier/distributor | `Vendor` 161 rows; purchase headers and `Product_Vendor` point to `vendor_id` | VERIFIED source; role INFERRED | Purchases | Candidate supplier master with preserved source ID. |
| Manufacturer/company | `Companys` 1,221 rows; `Products.company_id` matches all non-null product references | VERIFIED source/join; role INFERRED | ProductsCatalog read contract, with ownership decision required | Keep separate from supplier until owner confirms role. |
| Supplier financial/history row | `Gedo_Vendors` 833 rows; all `vendor_id` candidates match Vendor | VERIFIED source/join; accounting meaning UNKNOWN | CashFinancial consumes classified source references | Preserve raw row and partial `gf_id` mapping. |
| Product-supplier commercial link | `Product_Vendor` 6,092 rows, composite key | VERIFIED association | Purchases | Preserve prices/discount fields as commercial snapshots or candidates, not invoice history. |
| Product company reference | `Products.company_id` | VERIFIED candidate join | ProductsCatalog | Do not use it to infer a supplier or payable party. |

## Vendor evidence

`Vendor.vendor_id` is unique and non-null for 161 rows. The table includes names, contact fields, address, `company_code`, current/start/max money fields, active/deleted flags, audit IDs, and several employee-contact/detail fields. Aggregate quality evidence reports duplicate excess of 145 for `company_code`, so `company_code` cannot be a unique identity key. The current/start/max money columns are preserved as legacy snapshots with UNKNOWN accounting meaning; they do not become live supplier balances automatically.

`Purchase_header.vendor_id` matches Vendor for all 811 headers. `Back_purchase_header.vendor_id` matches Vendor for all three return headers. `Product_Vendor.vendor_id` matches Vendor for all 6,092 associations. This establishes a strong source-level supplier reference, not the legal or commercial role of every Vendor row.

## Companys evidence

`Companys.company_id` is unique for 1,221 rows. It contains company code, Arabic/English names, contact/address fields, active/deleted flags, and insert audit fields. Every non-null `Products.company_id` candidate in the profile matched `Companys.company_id` (33,551 rows). That is strong identity coverage, but it does not prove whether the company is a manufacturer, brand owner, distributor, or another pharmacy concept.

No merge is allowed based on similar name, phone, address, `company_code`, or `Vendor.company_code`. Duplicate resolution needs an explicit evidence record and owner approval.

## Gedo_Vendors and financial boundary

All 833 `Gedo_Vendors.vendor_id` candidates match Vendor. Only 232 `Gedo_Vendors.gf_id` values matched `Gedo_Financial.gf_id`; 601 did not. The columns `gv_for_him`, `gv_for_me`, and `total` are monetary fields, but their direction and accounting meaning are UNKNOWN. `gv_type` and `Flag` are opaque raw values.

The target migration preserves each Gedo_Vendors row and its raw source identifiers, then classifies it in CashFinancial review. Purchases may expose a supplier-history reference but must not label it payable, payment, opening balance, credit, or debit until the financial owner validates the codebook and reconciliation.

## Implemented local migration

LegacyImport stages `Customer`, `Vendor`, `Companys`, `Product_Vendor`, `Gedo_customers`, and `Gedo_Vendors` as immutable, restricted row evidence bound to a snapshot. The domain importers use `(source lineage, source table, source ID)` for repeat-safe identity. `Vendor` rows without a nonblank, collision-free `vendor_code` remain exceptions; no synthetic code is assigned. Customer ID `0` in sales is a walk-in sentinel and does not create a Customer.

The Customers importer preserves names and contact data, stores raw active/deleted flags, and creates imported customers inactive with no credit eligibility or receivable. Suppliers are created blocked pending lifecycle review. Product_Vendor links are source-ID backed, inactive, and retain source price/discount text separately from `LastBuyPrice`. Refreshes preserve manually changed target profile fields and lifecycle approvals; source changes are reported for review. `Companys` remains evidence/references only, not a merged supplier. Gedo rows remain staging evidence; this import posts no finance entries.

See [`../legacy-import/11_CUSTOMER_SUPPLIER_IMPORT.md`](../legacy-import/11_CUSTOMER_SUPPLIER_IMPORT.md) for the migration results and rerun contract.

## Target concepts

The following concepts are implemented in the current target schema:

- `Supplier`: supplier master owned by Purchases, with stable source tuple, raw lifecycle flags, contact fields, and blocked review status.
- `CompanyReference`: company/manufacturer reference remains separate from Supplier; staged Companys IDs are retained for product-domain mapping.
- `SupplierProductAssociation`: Purchases-owned supplier/product link, preserving composite source ID, product code, prices, discounts, and fingerprints with effective-history uncertainty explicit.
- Financial source observations remain in restricted LegacyImport staging for later CashFinancial reconciliation; no balance is calculated inside Customers or Purchases.

## Duplicate and historical policy

No automatic merge is proposed. Migration generates a deterministic source-to-target identity map; ambiguous duplicate candidates enter a review queue. Existing purchase/return lines retain the source supplier identifier even if a target supplier merge is later approved. Historical attribution is immutable and should not be rewritten to the currently active supplier record.

## Open business-semantic decisions

- Is `Vendor` strictly a distributor/supplier master, or can it include manufacturers and other counterparties?
- What business role does `Companys` represent in this installation?
- Are `Vendor.vendor_current_money` and `vendor_start_money` snapshots, limits, or accounting balances?
- What do `Gedo_Vendors.gv_type`, `Flag`, `gv_for_him`, `gv_for_me`, and `total` mean?
- Is `Product_Vendor` current commercial setup only, or does it represent historical price offers?
