# Legacy unit validation and implementation gate

## Execution status

The supplied aggregate evidence report was revalidated on 2026-11-22. Both guarded scripts were **EXECUTED** through .NET SqlClient against `(localdb)\MSSQLLocalDB`, database `PharmaCoreLegacyAnalysis_20261117`. The guard confirmed `ONLINE`, `READ_ONLY`, database identity, and LocalDB instance identity. All 9 inventory result sets and all 11 unit-validation result sets matched the 20 local CSV files in schema, row count, and values.

The current backup fingerprint is SHA-256 `DF38A911CE3D1908100E31462F64B11E89BA2C4979D56ACA73D6BA7E9B54E358` and size `125,996,544` bytes. The backup was not modified or restored again in this task. Historical `RESTORE VERIFYONLY`, `DBCC CHECKDB`, and backup-set metadata remain recorded in the repository execution record; the current task used the already-restored read-only database as required.

### Concrete resolution path

Install one approved local SQL Server option through the Windows installer/UI with owner approval: SQL Server Express/Developer Database Engine plus the current `sqlcmd` utility, or SQL Server LocalDB through Visual Studio Installer. Do not install silently from the agent and do not use the production instance. Then restore backup set `FILE = 2` to a new database named `PharmaCoreLegacyAnalysis_20261122` on that local instance, verify database name, source backup identity, `ONLINE`, and `READ_ONLY`, run `CHECKDB`, execute `scripts/profile-legacy-inventory.sql`, and execute `PHARMACORE_LEGACY_UNIT_VALIDATION_READONLY.sql` without changing its guards. Store aggregate output only outside the repository or in a reviewed evidence document; never commit source rows or the backup.

## Evidence classification

| Area | Classification | Decision |
|---|---|---|
| Product/unit/source row counts in the supplied report | VERIFIED(report extraction only) | Preserve as evidence; independently verify before import |
| `Product_units` duplicate labels and stable source IDs | VERIFIED(report extraction) | Keep source IDs; never merge by Arabic/English label |
| `product_unit1_2` / `product_unit1_3` as reference-level factors | INFERRED | Allow explicit product packaging drafts; do not auto-import or post stock |
| Owner behavioral evidence: reference-unit presentation is expected in the pharmacy workflow | INFERRED / OWNER BEHAVIOR CONFIRMED | Keep display/reference decomposition separate from raw source and authoritative quantity; this does not approve rounding or stock posting |
| Sales/returns unit and factor snapshots | INFERRED | Future transaction owners must snapshot unit/factor at document time |
| Fractional stock compatibility | INFERRED | No float reuse; quantity scale/rounding remains a product decision |
| Exact exception counts from the report | VERIFIED by guarded SQL and CSV replay | Preserve exception categories; owner decides operational treatment |
| Live legacy connection or password reuse | FORBIDDEN | Runtime/development code has no legacy connector |

## Target implementation gate

PharmaCore now owns a PostgreSQL `UnitDefinition` dictionary, versioned per-product packaging definitions, exact decimal/rational preview, approval history, allowlisted audit events, and a narrow Inventory read contract. It does **not** migrate legacy packaging automatically, rewrite transaction history, create stock balances, or treat an approved target definition as proof of opening stock.

The next legacy step is owner review of the verified exception categories and a non-operational reconciliation dry-run. Only after that review may a separate LegacyImport task map source IDs into explicit packaging drafts.

The owner behavioral confirmation and verified SQL support product-specific reference-level packaging interpretation. They do not authorize rounding, negative quantities, batch/expiry grouping, or operational Inventory posting.
