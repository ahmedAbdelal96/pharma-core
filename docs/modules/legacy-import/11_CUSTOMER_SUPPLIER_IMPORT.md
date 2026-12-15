# Customer and Supplier Import

## Source and mapping contract

The local backup reader stages `Customer`, `Vendor`, `Companys`, `Product_Vendor`, `Gedo_customers`, and `Gedo_Vendors` as source-ID keyed immutable evidence on each snapshot. Raw rows are retained in restricted JSONB staging; UI results and audit evidence contain counts and exception identifiers, not contact or financial PII.

Domain importers own target writes. Customers use `(lineage, Customer, customer_id)`; suppliers use `(lineage, Vendor, vendor_id)`; product-supplier links use `(lineage, Product_Vendor, PV_id|product_id|vendor_id)`. Relationships resolve products through existing `LegacyProductMapping` and suppliers through the stable Vendor ID. `Companys` stays separate. Duplicate source codes, target code collisions, missing identifiers/names, or unresolved parent mappings become actionable exceptions rather than synthetic records.

The `Customer` table is customer identity only. Sales customer ID `0` remains a cash-sale sentinel and never creates a fictional walk-in row. `active` and `deleted` are preserved raw: imported customers begin inactive, cash-only, and flagged for lifecycle review. Suppliers begin Blocked. Product-supplier links begin inactive. Raw `Product_Vendor` buy/tax/sell prices and discounts are evidence, never `LastBuyPrice` or an approved purchase price. `Gedo_customers` and `Gedo_Vendors` rows remain financial evidence only; no receivable, payable, opening balance, account movement, or historical transaction is posted.

Reruns with the same source fingerprint are unchanged. New snapshots update fields only while the target value still equals the prior imported value; manual corrections and lifecycle decisions survive and conflicts are returned for review. Association activity and `LastBuyPrice` are always preserved. The caller must apply only the current verified backup baseline under the source-lineage advisory lock.

## Local migration result

Source totals are 25 Customer rows, 161 Vendor rows, 1,221 Companys rows, 6,092 Product_Vendor rows, and 911 deferred financial evidence rows (78 Gedo_customers + 833 Gedo_Vendors). Missing/unusable supplier codes use stable `LEG-{Vendor ID}` internal codes; source codes and missing-name exceptions remain preserved. Supplier activation requires a valid source name and explicit `active=1, deleted=0`. Customer lifecycle flags remain unresolved (all 25 `active` values are zero-like), so customers remain inactive. No credit or financial effects are inferred.

After import: 25 Customers remain visible and inactive pending lifecycle review. Supplier rows resolve by stable Vendor ID, with six explicitly active source records eligible for normal workflows and missing-name rows blocked. All 6,092 supplier/product links retain raw commercial values independently from approved current prices; only mapped ready products attached to eligible suppliers can be activated. Companys remains a separate reference domain. No financial effects are posted.

The same backup contains 811 purchase headers, 13,555 purchase lines, 3 returns, and 61 return lines. Purchases owns a read-only historical evidence archive for them; all raw fields are preserved, and no inventory movement or payable is generated. Temporary purchases remain staging evidence (3 headers/79 lines). See [`../suppliers-purchases/08_MIGRATION_AND_RECONCILIATION.md`](../suppliers-purchases/08_MIGRATION_AND_RECONCILIATION.md).

## Inventory refresh concurrency

Inventory import and normal stock posting both lock `stock_identities` rows `FOR UPDATE` in stable ID order, inside a database transaction. Import also acquires the source-lineage advisory transaction lock and rechecks the current baseline. If a source position changes expiry or identity after modern movements exist, the original balance remains untouched and the incoming snapshot is marked discrepant; it cannot create a second opening balance. Old snapshots are rejected.
