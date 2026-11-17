# Products & Catalog Deep Discovery Plan

**Date:** 2026-11-17
**Scope:** Documentation and read-only legacy investigation only
**Constraint:** No application code, database tables, migrations, APIs, frontend screens, or production import

## Objective

Turn the existing Products/Catalog brief into an evidence-traceable domain study that can safely guide Inventory, Purchases, Sales, UX, backend contracts, and future migration work.

## Evidence boundary

- Use the dated isolated SQL Server evidence already recorded in `docs/database/`.
- Preserve the distinction between `VERIFIED` schema/observations, `INFERRED` working hypotheses, `UNKNOWN` semantics, and `PROPOSED` target design.
- Do not publish raw pharmacy records or connect runtime code to SQL Server.
- Keep PostgreSQL as the future runtime source of truth, with legacy IDs/history retained through explicit mapping and reconciliation.

## Work units

1. Correct the coverage matrix ownership of the four generic rows, with special treatment for `Back_Sales_details`; separate module ownership from LegacyImport responsibility and cross-module reads.
2. Add a Products evidence study covering source tables/columns, nulls, duplicate indicators, identifiers, barcodes, lifecycle, company/supplier relationships, price fields, unit fields, and related transaction/stock references.
3. Define the proposed product identity and packaging model without guessing conversions, and document blockers where evidence is insufficient.
4. Define Products boundaries and public in-process read contracts for Inventory, Purchases, and Sales without implementing them.
5. Define pharmacy UX architecture, Arabic terminology, keyboard/barcode behavior, and all relevant state/permission/conflict paths without building screens.
6. Define migration ordering, mappings, collision/reject handling, idempotency, and reconciliation thresholds for the real legacy catalog and historical line references.
7. Update only affected master documents and decision rows, run documentation/coverage/architecture checks, review the diff, commit, push SSH to `origin/dev`, and verify the remote SHA.

## Deliverables

- Products legacy investigation
- Product requirements and workflows
- Product entity/data ownership and cross-module contracts
- UX architecture
- Backend/database architecture
- Migration and reconciliation design
- Risks, decisions, acceptance, and readiness
- Updated module entry point and central decision register only where evidence changes it

## Completion gate

The Products study may be marked `READY FOR OWNER REVIEW` only when every proposed target field and integration dependency is traceable to evidence or explicitly marked as a product decision. It must not be marked implemented.
