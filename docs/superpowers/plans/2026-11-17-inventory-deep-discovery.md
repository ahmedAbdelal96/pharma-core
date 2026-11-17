# Inventory and Stock Management Deep Discovery Plan

> **For agentic workers:** This is a documentation-only discovery plan. No application implementation is authorized by this plan.

**Goal:** Establish an evidence-traceable Inventory design that identifies the legacy stock facts and limits, defines one future source of truth, and protects Products/Purchases/Sales from duplicated quantity ownership.

**Architecture:** Keep Inventory as the owning module for stock identity, balances, movements, adjustments, counts, transfers, shortages, and batch/expiry facts only where evidence and owner decisions justify them. Use narrow typed in-process contracts in the existing ASP.NET Core modular monolith and PostgreSQL as the future runtime source of truth; LegacyImport owns staging and reconciliation, not business meaning.

**Tech Stack:** Markdown governance, existing PowerShell evidence/check scripts, ASP.NET Core 10 modular-monolith conventions, EF Core/Npgsql target constraints, React/TypeScript shared design-system and RTL pharmacy UX guidance.

**Spec:** User assignment pasted on 2026-11-17; existing [Inventory brief](../../modules/inventory/README.md), [Products study](../../modules/products-catalog/README.md), and [legacy evidence](../../database/legacy-schema-inventory.md).

## Global Constraints

- Discovery and design only: do not create entities, tables, migrations, APIs, services, frontend pages, or application code.
- Use exact legacy table names; the verified unit table is `Product_units`, not `Product_Unit`.
- Never connect runtime/development code to live SQL Server; never publish real records or backups.
- Preserve source IDs, null/blank values, unmatched references, historical snapshots, and explicit reject/defer decisions.
- Inventory owns stock truth; Products owns product identity and approved units; Purchases/Sales own document and line snapshots.
- Do not guess unit conversion, batch identity, expiry behavior, negative-stock policy, or completeness of old/new quantity tables.
- Use natural Egyptian pharmacy terminology and existing frontend shared components in UX specifications.

## Review Focus

- `Product_Amount` may be a current snapshot, not a movement ledger; prove what is known and define safe opening migration. Test: evidence table separates snapshot facts from movement claims.
- `counter_id` may be a namespace or operational counter, not a batch; do not use it as a batch ID. Test: batch section explicitly blocks unsupported identity.
- Quantity fields use `decimal(18,3)`, `float`, and unit fields across tables. Test: quantity policy distinguishes precision, conversions, rounding, and unresolved values.
- `Shortcoming` has 3,983 unmatched product keys and 4,849 unmatched vendor keys. Test: anomaly section preserves namespaces and rejects invented matches.
- Historical purchase/sale/return links may be incomplete. Test: reconciliation section requires exact row/key accounting and prevents double-counting snapshot plus movements.

## Work units

1. Reconcile current source evidence, table names, row counts, candidate joins, and the missing isolated-restore limitation.
2. Produce legacy inventory evidence and aggregate-profile status without fabricating unavailable distributions.
3. Define stock source-of-truth alternatives and select a proposed boundary with explicit migration consequences.
4. Define units, packaging, batch, expiry, shortages, and inventory business workflows.
5. Define the smallest coherent Inventory domain and Products/Purchases/Sales/Cash/Reports contracts.
6. Define desktop-first RTL UX architecture, states, keyboard/scanner behavior, and safe quantity display.
7. Define snapshot/opening-balance migration, historical evidence preservation, deterministic reruns, reconciliation, and cutover gates.
8. Update Products only for proven evidence changes, update master boundaries/decision register where needed, run documentation checks, commit, push SSH to `origin/dev`, and verify remote SHA.

## Deliverables

- `01_LEGACY_DISCOVERY.md`
- `02_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md`
- `03_DOMAIN_MODEL_SOURCE_OF_TRUTH_AND_INVARIANTS.md`
- `04_UNITS_BATCHES_AND_EXPIRY.md`
- `05_UX_ARCHITECTURE.md`
- `06_BACKEND_DATABASE_AND_CROSS_MODULE_CONTRACTS.md`
- `07_MIGRATION_AND_RECONCILIATION.md`
- `08_RISKS_DECISIONS_AND_ACCEPTANCE.md`
- Updated Inventory README, central decisions, and affected master architecture only where evidence requires it.

## Completion gate

The package may be marked `READY FOR OWNER REVIEW` only when source facts, unknowns, proposed rules, source-of-truth choice, cross-module contracts, UX safety, and reconciliation gates agree. It must remain `NOT IMPLEMENTED` and must not claim that legacy inventory migration or application testing has occurred.
