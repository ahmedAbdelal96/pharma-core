# Legacy Import Module Brief

R5 source compatibility stages `Shortcoming` rows as `InventoryLegacyShortageEvidence` only. The verified schema has 6,433 rows, 2,450 product-ID matches, 3,983 orphan product IDs, 4,849 non-null vendor IDs unmatched to `Vendor`, and 6,422 zero amounts. Its `class`, `general`, and floating amount semantics are not verified as modern requirements; no row is promoted. Refresh never touches PharmaCore-owned minimum-stock settings, manual shortages, draft links, stock balances, or financial history.

The actual `stock_backup_2026_11_14_160000.bak` read-only refresh fixture contains 6,431 `Shortcoming` rows in backup-set position 1 and 6,433 in position 2. This matches the dated source chronology and later 2026-11-18 aggregate profile; the two additional rows are new evidence in the newer snapshot, not a dropped-row discrepancy. Each snapshot is staged and compared independently; the source is never modified.

**Status:** `PRODUCT, OPENING STOCK, PURCHASE AND SALES HISTORY AVAILABLE`
**Evidence date:** 2026-12-16
**Owner:** LegacyImport / Migration Operations
**Authority:** [legacy inventory](../../database/legacy-schema-inventory.md), [migration strategy](../../database/migration-and-reconciliation-strategy.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md), [coverage checker](../../../scripts/check-legacy-table-coverage.ps1)

## Purpose and scope

Own isolated discovery, staging, mapping, validation, rehearsal, reconciliation, and controlled cutover evidence. It is an operational migration capability, not a runtime dependency on the legacy database and not a general-purpose integration bus.

The permission-protected `/legacy-import` console can inspect `.bak` files from a configured local folder, refresh product, inventory, unit, and store observations, operationalize only evidence-backed products, and preview/import current stock as Inventory-owned opening balances. The import preserves each Product_Amount source row, raw quantity, expiry, vendor, and cost evidence. It never replays historical transactions or connects to the legacy runtime.

Product details also provide a permission-protected, paginated read-only view of archived stock, stock-change, supplier-price, purchase, sale, and return source rows for the matched legacy product ID. The response is explicitly source evidence: it does not create operational movements, update current balances, or replace active sale prices.

The implementation accepts a file in the configured folder or a bounded browser upload, restores a selected backup set only to a fingerprinted, read-only LocalDB/local SQL Server analysis database, records source lineage and row fingerprints in PostgreSQL, and is idempotent for repeated snapshots. Backup-set position and source creation time are preserved; comparison follows source chronology, not import time. Inventory rows require an active mapped product, a source unit backed by the approved level-1 packaging, a valid nonnegative quantity, and valid expiry evidence where expiry is required. Unmapped or invalid rows remain auditable exceptions. The opaque counter ID is retained as evidence and never interpreted as a batch.

### Product catalog promotion contract

- The verified local source snapshot contained 33,551 Products rows. Promotion is a bounded local/development workflow and reports inserted, changed, unchanged, review-required, identifier collision, unresolved lookup, package candidate, price candidate, and elapsed-time counts.
- Product source IDs and codes/barcodes are preserved with source-field provenance. Colliding identifiers are retained as ambiguous review evidence rather than silently discarded or resolved.
- Product readiness is limited to verified active source flags, approved unit mapping, approved packaging, and explicit effective selling prices; the verified catalog stage is available before stock import.
- Repeating a source snapshot is idempotent. A changed source row updates only an unmodified Draft target; manually changed or activated targets are protected from overwrite and reported for review.
- Lookup candidates preserve source table and source ID. No lookup is joined to modern business records by label similarity.
- Original backups are preserved. Generated upload copies and isolated analysis databases follow configured retention periods.

### Inventory opening snapshot

- `Product_Amount` is the sole opening-stock source. Its verified row quantity is retained in the source product's unit1; no conversion is inferred or applied.
- Legacy stores are imported by source ID. Store 1 is selected as primary only when the source row shows stock and historical sales/purchases; inactive secondary stores remain inactive.
- Positions are grouped by product, store, approved source unit, and expiry. `counter_id` remains on each row's audit snapshot and is not a batch identifier.
- A repeated refresh updates an opening balance only when the corresponding identity has no posted modern movement. Otherwise the position is preserved and marked discrepant for reconciliation.
- Cost values are preserved as source evidence only. Import creates no purchases, accounting effects, stock movements, or historical invoices.

## Package index

| Document | Coverage |
|---|---|
| [01 Source inventory and disposition](./01_SOURCE_INVENTORY_AND_DISPOSITION.md) | All 113 tables, dispositions, sensitivity, ownership, and blockers |
| [02 Dependency and import ordering](./02_DEPENDENCY_AND_IMPORT_ORDERING.md) | Safe dependency graph and phase gates |
| [03 Source keys, mapping, and staging](./03_SOURCE_KEYS_MAPPING_AND_STAGING.md) | Source identity, target mapping, idempotency, and staging evidence |
| [04 Domain migration contracts](./04_DOMAIN_MIGRATION_CONTRACTS.md) | Domain-owned validation and promotion boundaries |
| [05 Data quality, exceptions, and reconciliation](./05_DATA_QUALITY_EXCEPTIONS_AND_RECONCILIATION.md) | Rejects, thresholds, and reconciliation evidence |
| [06 Security, privacy, and historical attribution](./06_SECURITY_PRIVACY_AND_HISTORICAL_ATTRIBUTION.md) | Credential, PII, financial, and actor protections |
| [07 Run lifecycle and operator UX](./07_RUN_LIFECYCLE_AND_OPERATOR_UX.md) | Run states, permissions, Arabic RTL operator workflow |
| [08 Backend, PostgreSQL, and contracts](./08_BACKEND_POSTGRESQL_AND_CONTRACTS.md) | Candidate persistence and modular-monolith boundaries |
| [09 Rehearsal, cutover, rollback, and recovery](./09_REHEARSAL_CUTOVER_ROLLBACK_AND_RECOVERY.md) | Disposable rehearsal and pharmacy-safe cutover runbook |
| [10 Risks, decisions, and readiness](./10_RISKS_DECISIONS_AND_READINESS.md) | Independent review, open decisions, and gate |

## Legacy evidence

The latest measured source has exactly 113 non-system pharmacy tables and zero declared foreign keys. Unfiltered SQL Server `sys.tables` returns 114 because the backup also contains empty Microsoft-shipped `dbo.dtproperties` diagram metadata; it is not a pharmacy source table. Candidate joins, exact row counts, data quality, and uncertain semantics are documented separately. Every source table has exactly one row in the coverage matrix.

On 2026-12-21 the existing `SqlServerLegacySourceReader` was exercised against the verified local backup path using LocalDB. It selected backup-set position 2 by source chronology, verified/restored that set to a separately named analysis database, marked the analysis database read-only, and returned the expected exact source counts (33,551 products, 9,692 stock rows, 24,656 sales headers, 39,747 sales lines, 1,183 sales-return headers, 1,388 return lines, 25,866 `Gedo_Financial` rows, 811 purchase headers, and 13,555 purchase lines). The test compared the backup SHA-256 before and after and observed no change. It did not stage or promote records to PostgreSQL.

## Actors and workflows

Migration operators take a dated read-only restore, profile it, approve mappings, load staging, transform deterministically, reconcile, review rejects, and approve cutover. Rehearsals are repeatable and produce evidence artifacts without real records in source control.

## Ownership and consumers

LegacyImport owns mapping manifests, staging/reject evidence, run IDs, reconciliation reports, and cutover gates. Domain modules approve business meaning; no importer invents domain relationships or bypasses target invariants.

## Migration and reconciliation

Use source IDs and natural keys for deterministic/idempotent transforms. Preserve raw values for audit, quarantine unknowns, never reuse unverified password hashes, and stop on threshold breaches. Reconcile counts, key coverage, totals, relationships, balances, history, and security-sensitive records.

## Local product migration rehearsal — 2026-12-15

The original backup was restored only to an isolated, read-only LocalDB analysis database. Its SHA-256 was verified before and after rehearsal as `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358`.

| Measure | Result |
|---|---:|
| Source Products rows staged | 33,551 |
| Catalog products created | 33,547 |
| Deferred for missing Arabic name | 4 |
| Source identity mappings | 33,551 (33,547 mapped, 4 deferred) |
| Identifier evidence rows | 86,736 |
| Identifier collision occurrences | 30,096, kept ambiguous for review |
| Manufacturer reference candidates | 784 |
| Classification reference candidates | 536 |
| Unit reference candidates | 40 |
| Approved packaging definitions / active sale prices | 26,153 / 26,153 |
| Opening stock source rows / imported / exceptions | 9,692 / 9,691 / 1 |
| Stock movements or historical sales/purchases/financial records replayed | 0 |
| Promotion duration | 69.7 seconds |
| Repeat promotion | 0 created, 0 updated, 33,547 unchanged |

Of the imported catalog, 26,153 products now have approved source-backed level-1 packaging and explicit active selling prices and are available to POS when a nonexpired positive stock position exists. Other products remain Draft or unresolved. Manufacturer/classification references are linked only by stable source identity where supported; the source barcode field's collision evidence remains ambiguous and is not treated as a unique POS barcode.

The source backup remains unchanged. The local development database contains the migrated product catalog, 9,691 current opening stock positions, historical purchase/return evidence, and required system foundations. Historical purchase snapshots are unposted and did not create stock movements, modern purchase receipts, sales, payables, or payments. The isolated integration test database is separate from `pharmacore_dev`.

## Historical sales and returns archive — 2026-12-16

The same isolated, read-only source backup supplied `Sales_header` (24,656), `Sales_details` (39,747), `Back_sales_header` (1,183), and `Back_Sales_details` (1,388). PharmaCore keeps these as Sales-owned, read-only historical evidence. The local import reconciled 25,839 headers and 41,135 lines; all 1,388 return lines resolve to their original sales line by the verified `(sales_id, details_id)` pair. The 12 excess repeated pair occurrences are retained and flagged for review.

Customer ID 0 remains anonymous cash-sale attribution; 40 registered-customer sales map to existing customer identities. Store, product, and employee attribution resolved for all documents using stable source IDs; only five employee source records were staged through an explicit safe projection that excludes credentials and permission data. Missing invoice/date values remain source evidence; the UI labels insertion-time date fallback. `Sale_classes` (2 rows) and `Gedo_Financial` (25,866 rows) are retained as classification/deferred financial evidence. Reimport created no duplicate archive rows. Historical imports do not post stock, payments, refunds, receivables, cash movements, or other financial effects. Browser automation was unavailable in the execution environment; the authenticated history API and integration coverage were verified.

**Readiness:** Product readiness, opening-stock snapshot import, source-backed customers/suppliers/associations, and read-only historical purchase and sales archives are implemented and repeatable. Customer activity remains unresolved where source evidence is ambiguous; eligible suppliers follow explicit source lifecycle flags, and missing names remain blocked. `Companys` stays separate from `Vendor`; source commercial prices and deferred financial references remain evidence. The historical purchase archive contains 811 purchases/13,555 lines and 3 returns/61 lines; the sales archive contains 24,656 sales/39,747 lines and 1,183 returns/1,388 lines. Neither archive posts stock or financial effects. Inventory refresh rejects old baselines, locks the same stock identities as posting, and protects positions with modern movements.

Customer and supplier import counts, exceptions, field ownership, and reconciliation contract are documented in [`11_CUSTOMER_SUPPLIER_IMPORT.md`](11_CUSTOMER_SUPPLIER_IMPORT.md).

## Backup-set chronology and R2 preservation — 2026-12-21

The source-reader and full refresh pipeline preserve the selected SQL Server backup-set position and its source creation time as part of snapshot identity. The original backup contains two valid sets. Position 1 is older and position 2 is newer. An isolated LocalDB/PostgreSQL acceptance test executed the actual pipeline in that order, replayed each set to confirm idempotency, exercised conflict handling and recovery, and verified persistence after API restart. The original file hash was `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358` both before and after.

The refresh applies source-owned updates under the established mapping and ownership rules. It does not require legacy-only values to remain unchanged when the newer source legitimately changes them. Modern posted sales, returns, expenses, account movements, account fee settings, cashier shifts and reconciliations were fingerprinted and retained. Opening-stock identities with modern movements were protected and marked for reconciliation when source snapshots changed. No historical invoice or financial evidence was replayed into operational stock or cash. The regression ran only against a verified disposable `pharmacore_test_*` database. The read-only source restores were separate LocalDB databases. `pharmacore_dev` was not used for the write-based acceptance.

The migration review and exact source counts are recorded in [R2 Financial Management — Final Closure](../cash-financial/R2_IMPLEMENTATION_STATUS.md).

### Employee salary preservation (R3)

The safe legacy employee source projection contains source employee ID, employee code, Arabic/English names, and job ID only. It does not import salary or credentials. On refresh, the employee import updates only its explicitly source-owned fields; it does not assign or clear `employees.monthly_salary`, and it never writes monthly salary obligations or payment history. Unknown imported salaries remain SQL `NULL` until an authorized modern salary configuration is entered.
