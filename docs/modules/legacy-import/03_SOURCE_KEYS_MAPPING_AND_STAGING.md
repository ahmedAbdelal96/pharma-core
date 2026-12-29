# 03 — Source Keys, Mapping, and Staging

**Status:** PROPOSED TECHNICAL DESIGN — OWNER APPROVAL REQUIRED

## Source identity

Every staged observation is identified by:

`(source_system, source_database, source_table, source_snapshot_id, source_key_json)`

Use `source_system = legacy-sqlserver` for the approved restore. `source_snapshot_id` identifies the backup/source fingerprint and read-only profile, not merely a timestamp. `source_key_json` is canonicalized with ordered field names and preserves decimal/integer formatting safely. A generated target UUID never replaces the source identity.

## Complete source archive

Every successful refresh archives every non-system source table and every row from the isolated backup into PostgreSQL, including tables whose operational mapping is still `ARCHIVE/PRESERVE` or `DEFER`. `legacy_archive_tables` records each table's SQL Server column/type/key metadata and expected source row count; `legacy_archive_rows` retains each row's source key where available, stable row ordinal, exact invariant value text, and fingerprint. The workflow is not complete unless extracted and stored row totals reconcile for all archived tables. This raw archive is historical evidence; it does not by itself create active products, stock movements, invoices, payments, or account balances.

Credential-like columns (`password`, `passwd`, `pwd`, `secret`, and `token`) are deliberately omitted from row payloads and their names are listed in table metadata. This prevents legacy credentials from being preserved or reused. No other source columns are silently dropped by the archive layer.

The stable logical source record identity is `(source_lineage_id, source_table, canonical_source_key)`. `source_lineage_id` is assigned to a verified legacy database family and is not regenerated from a backup timestamp or restored database name. A source snapshot is an observation of that logical record, not its identity.

For the implemented Products/Product_Amount slice, `Products.canonical_source_key` is only the verified `product_id`; product names, prices, barcodes, units, and lifecycle flags are payload evidence used to calculate the row fingerprint. `Product_Amount.canonical_source_key` is the verified `(store_id, product_id, counter_id)` tuple; `pa_id` is preserved as the observation record ID when present. A source backup FILE position and source creation timestamp are snapshot provenance, never part of the logical product identity.

The observation key is `(source_record_id, source_snapshot_id)` plus a row fingerprint/version. The mapping key is `(source_record_id, mapping_version)`. The import-attempt key is `(run_id, batch_id, source_record_id, mapping_version)`. A target mapping is unique by `(target_domain, source_record_id)`, and a business effect is unique by `(owner_domain, source_record_id, effect_type, effect_version)`. These constraints prevent a successive backup, changed mapping, or retry from creating duplicate entities or stock/financial effects.

When the same source key is observed with changed content, preserve both observations and classify the change as a source correction, new historical version, or key-reuse collision. A mapping version may produce a new decision and attempt, but never a second target identity automatically. Posted historical facts are immutable; master corrections require an approved domain mapping decision.

## Composite and reused identifiers

| Source family | Required identity treatment |
|---|---|
| Purchase details | Preserve `(purchase_id, details_id)`; `details_id` is not globally unique |
| Purchase returns | Preserve `(back_purchase_id, details_id)` and any source detail identity |
| Sales details | Preserve `(sales_id, details_id)` plus `sales_details_id` where present |
| Sales returns | Preserve `(back_sales_id, details_id)` and original `(sales_id, details_id)` candidate; 12 duplicate original-pair groups remain review blockers |
| `gf_id` references | Namespace by source family and context; 254 of 25,855 distinct matched IDs occurred across more than one family |
| Products/barcodes/codes | Preserve every source identifier and candidate; no name/barcode-only merge |
| Employee actors | Preserve numeric/string source actor and resolved Employee source ID; unknown actors remain unresolved |

## Staging boundary

LegacyImport owns restricted staging, mapping manifests, validation issues, rejects, run evidence, and cutover controls. Domain modules own the meaning and acceptance of target facts. Do not create one unbounded generic table that hides domain constraints; use a small common run/mapping ledger plus domain-specific staging shapes where the source contract requires them.

Sensitive raw values require a separate retention decision. `Employee.pass` is forbidden. Credentials, session tokens, personal contacts, national IDs, raw financial/private records, and workstation names are not written to Git and are not emitted by aggregate profilers.

## Mapping statuses

`PendingReview`, `Mapped`, `MappedHistorical`, `Ambiguous`, `Rejected`, `Deferred`, `UnresolvedReference`, and `HistoricalUnposted` are evidence statuses, not business lifecycle states. Each status requires a reason, mapping version, run ID, actor/approval where applicable, and reconciliation counts.

An unresolved source row remains queryable in restricted staging. It is not silently dropped, assigned to an administrator, converted to a fake customer/product, or posted into Inventory/CashFinancial.
