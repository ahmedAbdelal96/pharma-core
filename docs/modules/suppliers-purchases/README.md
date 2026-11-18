# Suppliers and Purchases Module

| Field | Value |
|---|---|
| Purpose | Evidence-led discovery for الموردين وشركات التوزيع وفواتير المشتريات ومرتجع المشتريات |
| Status | READY FOR OWNER REVIEW — EVIDENCE-LIMITED IMPLEMENTATION BLOCKED |
| Owning domain | Suppliers/Purchases |
| Evidence date | 2026-11-18 |
| Source authority | [legacy schema](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [legacy data quality](../../database/legacy-data-quality.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md) |
| Analysis database | `PharmaCoreLegacyAnalysis_20261117` — isolated LocalDB, `READ_ONLY` |
| Open decisions | D-019 through D-025 in the [decision register](../../decisions/DECISION_REGISTER.md) |

## Scope and readiness

This study defines the future purchasing and supplier design without implementing application code, PostgreSQL tables, migrations, APIs, services, or frontend pages. It separates verified legacy structure and aggregate observations from inferred business meaning and proposed PharmaCore workflows.

The approved dated backup was inspected through `RESTORE HEADERONLY` and `RESTORE FILELISTONLY`. Backup set `FILE=2` was restored once to the isolated analysis database above, and the database was set read-only. No source records, invoice text, supplier contacts, credentials, or production connection strings were committed.

The study is ready for owner review, but implementation is blocked until quantity/unit semantics, document posting, financial meaning, supplier/company roles, return linkage, and migration exceptions are approved. A row in `Purchase_header` is not treated as proof of stock receipt or payment.

## Study package

- [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md) — exact tables, columns, keys, joins, aggregate profiling, and evidence classifications.
- [`02_SUPPLIER_COMPANY_IDENTITY.md`](02_SUPPLIER_COMPANY_IDENTITY.md) — `Vendor`, `Companys`, `Gedo_Vendors`, `Product_Vendor`, and `Products` ownership.
- [`03_PURCHASING_REQUIREMENTS_AND_WORKFLOWS.md`](03_PURCHASING_REQUIREMENTS_AND_WORKFLOWS.md) — supplier and purchase workflows, states, permissions, and recovery.
- [`04_PURCHASE_LINE_COMMERCIAL_AND_UNIT_SEMANTICS.md`](04_PURCHASE_LINE_COMMERCIAL_AND_UNIT_SEMANTICS.md) — quantities, units, packaging, prices, discounts, bonus, expiry, and totals.
- [`05_RETURNS_AND_CROSS_MODULE_POSTING.md`](05_RETURNS_AND_CROSS_MODULE_POSTING.md) — purchase returns and Inventory/CashFinancial boundaries.
- [`06_UX_ARCHITECTURE.md`](06_UX_ARCHITECTURE.md) — desktop-first Arabic RTL purchasing experience without implementation pages.
- [`07_BACKEND_POSTGRESQL_AND_CONTRACTS.md`](07_BACKEND_POSTGRESQL_AND_CONTRACTS.md) — candidate target concepts, constraints, contracts, authorization, and idempotency.
- [`08_MIGRATION_AND_RECONCILIATION.md`](08_MIGRATION_AND_RECONCILIATION.md) — deterministic mappings, rejects, reruns, cutover, and reconciliation gates.
- [`09_RISKS_DECISIONS_AND_ACCEPTANCE.md`](09_RISKS_DECISIONS_AND_ACCEPTANCE.md) — independent review, unresolved decisions, acceptance checklist, and readiness.

## Ownership boundary

Purchases owns supplier master records, supplier-product commercial relationships, purchase documents, purchase-line historical snapshots, return documents, and the explicit intent to post. Products owns canonical الصنف identity and approved packaging definitions. Inventory owns stock identity, movements, current balances, expiry/batch availability, and stock reconciliation. CashFinancial owns approved payable/cash effects. Reports consumes reconciled facts and never recalculates stock or money independently.

## Evidence and safety rules

- Preserve `(source_system, source_table, source_id)` for every migrated source object.
- Do not merge `Vendor` and `Companys` by name, phone, or code without an approved verified relationship.
- Do not convert `Purchase_details.amount` or `bouns` into علبة/شريط/قرص without verified unit evidence.
- Do not decode `class`, `back`, `sell_back`, `gf_*_type`, or similar flags by their names.
- Do not post stock or money from an import row that has unresolved product, unit, store, actor, return, or financial semantics.
