# PharmaCore Discovery and Delivery Roadmap

| Field | Value |
|---|---|
| Purpose | Separate domain discovery, implementation, and legacy migration order |
| Status | REVIEWED — owner approval required before business implementation |
| Owning domain | Product and Architecture |
| Last reviewed | 2026-11-18 |
| Related | [`../architecture/FINAL_ARCHITECTURE_REVIEW.md`](../architecture/FINAL_ARCHITECTURE_REVIEW.md), [`../architecture/CROSS_MODULE_CONTRACT_MATRIX.md`](../architecture/CROSS_MODULE_CONTRACT_MATRIX.md), [`MVP_AND_IMPLEMENTATION_PLAN.md`](MVP_AND_IMPLEMENTATION_PLAN.md), [`../database/MIGRATION_CUTOVER_READINESS_MATRIX.md`](../database/MIGRATION_CUTOVER_READINESS_MATRIX.md) |

## Discovery sequence

1. **Foundation and governance:** Platform, Identity security prerequisites, documentation, source evidence, and migration vocabulary.
2. **Products and Catalog:** product identity, codes/barcodes, units, groups, descriptions, companies, and lifecycle semantics.
3. **Inventory:** store scope, quantities, batches/expiry, opening stock, adjustments, transfers, shortages, and reconciliation.
4. **Purchases and Suppliers:** document lifecycle, supplier relationships, line quantities/prices/bonus, returns, and posting effects.
5. **Sales/POS:** cashier workflow, customer attribution, discounts, payment, returns, delivery, posting, and stock/cash effects.
6. **Customers and Cash/Financial:** credit/contracts, cash movements, account definitions, and balance reconciliation.
7. **Reports:** metric definitions and reconciliation after source domains are understood.
8. **LegacyImport and cutover:** only after each owning module has an approved mapping and acceptance evidence. LegacyImport discovery now defines the 113-table disposition, run lifecycle, source identity/idempotency, rejects, reconciliation, rehearsal, cutover, rollback, and operator UX contract; this does not authorize implementation or production import.

System Settings discovery is already documented, but its browser-safe scope and production bootstrap gate must be respected. Identity is a security prerequisite for protected production writes; an empty database is never an authorization signal.

## Implementation sequence

| Stage | Candidate scope | Entry gate | Exit gate |
|---|---|---|---|
| 0 | Platform, documentation governance, migration evidence | Architecture contract read; clean source evidence | Checks and authority map pass |
| 1 | Secure Identity foundation and Employees identity only | Account/permission model approved; password policy defined; no legacy hash reuse | AuthZ tests, employee/account mapping, audit decision, real PostgreSQL verification |
| 2 | Bounded System Settings | Protected production write path or approved deployment bootstrap; mapped fields only | API/UI/DB tests, concurrency, capability-aware print/scanner evidence |
| 3 | Products and Catalog | Product identifiers, units, barcode policy, lifecycle semantics approved | Legacy mapping/reconciliation and catalog contract verified |
| 4 | Inventory | Product/unit/batch/expiry/quantity rules approved; legacy snapshot-versus-movement and cutover baseline policy approved | Movement/balance invariants, per-store/product reconciliation, and PostgreSQL integration pass |
| 5 | Purchases and Suppliers | D-019..D-025 approved; Inventory posting, unit conversion, and money precision rules approved | Header/detail/returns/supplier reconciliation pass; no unresolved posting or financial references |
| 6 | Sales/POS and Customers | Product/inventory/purchase contracts, payment and return rules approved | End-to-end posted sale/return/cash/stock tests pass |
| 7 | Cash/Financial and Reports | Accounting definitions and report ownership approved | Reconciliation evidence and permission tests pass |
| 8 | LegacyImport and cutover | Module-by-module mappings, 113-table disposition, run/reject/reconciliation contracts, thresholds, rollback/cutover runbook, and owner decisions approved | Sanitized dry run, reconciliation sign-off, repeat-import idempotency, operator/recovery rehearsal, and explicit cutover authorization |

## Migration sequence

1. Preserve source backup identity and restore only into a dated isolated SQL Server environment.
2. Stage reference/master identities with source IDs: employees/accounts (without passwords), stores, vendors/companies, customers/classes/contracts, product groups/units/descriptions, and products.
3. Reconcile product identifiers, barcodes, units, companies, and lifecycle statuses before inventory or documents.
4. Reconcile stock/batches/expiry and movement/opening balances before accepting purchase/sale posting.
5. Import purchase/sales/return documents with parent-child, line, total, actor, customer/vendor, and stock/cash reconciliation. Purchases must preserve composite detail IDs, duplicate bill-number evidence, unlinked returns, raw unit/bonus values, and unresolved financial references rather than defaulting or guessing.
6. Import financial/cash history only after definitions, date basis, and balance thresholds are approved.
7. Run parallel validation and cutover with source freeze/watermark rules; record rejected and late-arriving transactions.

## LegacyImport implementation gate

The LegacyImport package under [`../modules/legacy-import/README.md`](../modules/legacy-import/README.md) is the governing discovery package for migration operations. It must be implemented only after the owner decisions and receiving-domain contracts are approved. The migration capability must remain isolated from the live legacy database, must not replay historical documents as new operational effects, and must preserve reproducible aggregate reconciliation evidence. A successful application build or row-count comparison alone cannot satisfy the Stage 8 exit gate.

## Final architecture baseline

The final review and implementation plan are [`../architecture/FINAL_ARCHITECTURE_REVIEW.md`](../architecture/FINAL_ARCHITECTURE_REVIEW.md) and [`MVP_AND_IMPLEMENTATION_PLAN.md`](MVP_AND_IMPLEMENTATION_PLAN.md). The exact next slice is secure Identity foundation plus minimum Employees account linking. It remains owner-gated; roadmap order is not an implementation approval.

These sequences are recommendations (`PROPOSED`), not approved business decisions. Detailed module documents must replace open gates with evidence and explicit approval, not with guessed defaults.
