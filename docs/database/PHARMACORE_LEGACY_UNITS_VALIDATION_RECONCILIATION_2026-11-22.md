# Legacy unit validation and implementation gate

## Execution status

The supplied aggregate evidence report was reviewed on 2026-11-22. The guarded SQL validation script was **NOT RUN** in this environment because `sqllocaldb`, `sqlcmd`, and a SQL Server/LocalDB engine were unavailable. The `.bak` file was not attached to a runtime database and was not modified. Therefore the report is not a replacement for a read-only `RESTORE`, `CHECKDB`, and script execution on the isolated database named by the guard.

## Evidence classification

| Area | Classification | Decision |
|---|---|---|
| Product/unit/source row counts in the supplied report | VERIFIED(report extraction only) | Preserve as evidence; independently verify before import |
| `Product_units` duplicate labels and stable source IDs | VERIFIED(report extraction) | Keep source IDs; never merge by Arabic/English label |
| `product_unit1_2` / `product_unit1_3` as reference-level factors | INFERRED | Allow explicit product packaging drafts; do not auto-import or post stock |
| Owner behavioral evidence: reference-unit presentation is expected in the pharmacy workflow | INFERRED / OWNER BEHAVIOR CONFIRMED | Keep display/reference decomposition separate from raw source and authoritative quantity; this does not approve rounding or stock posting |
| Sales/returns unit and factor snapshots | INFERRED | Future transaction owners must snapshot unit/factor at document time |
| Fractional stock compatibility | INFERRED | No float reuse; quantity scale/rounding remains a product decision |
| Exact exception counts from the report | UNKNOWN until guarded SQL runs | Reconcile against the isolated restore before enabling conversion |
| Live legacy connection or password reuse | FORBIDDEN | Runtime/development code has no legacy connector |

## Target implementation gate

PharmaCore now owns a PostgreSQL `UnitDefinition` dictionary, versioned per-product packaging definitions, exact decimal/rational preview, approval history, allowlisted audit events, and a narrow Inventory read contract. It does **not** migrate legacy packaging automatically, rewrite transaction history, create stock balances, or treat an approved target definition as proof of opening stock.

The next legacy step is to run [`PHARMACORE_LEGACY_UNIT_VALIDATION_READONLY.sql`](PHARMACORE_LEGACY_UNIT_VALIDATION_READONLY.sql) against a dated, isolated, read-only LocalDB restore and attach its aggregate output to this decision record. Only after the owner reviews discrepancies may a separate LegacyImport task map source IDs into explicit packaging drafts.

The owner behavioral confirmation supports the reference-level interpretation only. It does not close D-015/D-016/D-029 and does not authorize conversion, rounding, negative quantities, batch/expiry grouping, or operational Inventory posting.
