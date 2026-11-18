# Suppliers and Purchases Deep Discovery Plan

> **For agentic workers:** This is a documentation and evidence plan. It intentionally produces no application code, PostgreSQL tables, migrations, APIs, or frontend pages.

**Goal:** Establish an evidence-backed design for Suppliers and Purchases that preserves legacy supplier, company, purchase, return, unit, commercial, stock, and financial meaning without inventing relationships or posting effects.

**Architecture:** Use the approved dated SQL Server backup restored once into the isolated, read-only LocalDB database `PharmaCoreLegacyAnalysis_20261117`. Store only aggregate profiling results and reusable query definitions; keep the future design as a modular-monolith documentation contract where Purchases owns commercial documents and Inventory/CashFinancial own their posted effects.

**Tech Stack:** SQL Server/LocalDB read-only aggregate profiling, PowerShell/.NET SqlClient execution, Markdown documentation, existing PharmaCore ASP.NET Core/React/PostgreSQL architecture contracts.

**Spec:** User-provided Suppliers & Purchases Deep Discovery assignment in the current conversation.

## Global Constraints

- Do not create application code, PostgreSQL tables, migrations, APIs, services, or frontend pages.
- Never connect to the live pharmacy database or modify the original `.bak`.
- Use only the verified backup set after inspecting `RESTORE HEADERONLY`; preserve the isolated database as reusable analysis state.
- Store no invoice content, supplier contacts, real pharmacy records, credentials, or production connection strings.
- Classify business claims as `VERIFIED`, `INFERRED`, `UNKNOWN`, or `PROPOSED`; do not decode opaque flags by name.
- PostgreSQL remains the future runtime source of truth; legacy source identifiers and unresolved history require explicit mapping decisions.
- Purchases owns commercial documents and posting intent; Inventory owns stock movements; CashFinancial owns approved financial effects.
- Push the complete relevant work to `origin/dev` over SSH only after fresh verification.

## Review Focus

- Restore safety: backup set and logical files must be verified before restore, and the analysis database must be read-only.
- Supplier/company identity: `Vendor`, `Companys`, `Gedo_Vendors`, `Product_Vendor`, and `Products.company_id` must not be merged without observed evidence.
- Purchase quantities: `Purchase_details.amount`/`bouns` and return quantities must not be assigned a box, strip, tablet, or base-unit meaning without proof.
- Posting integrity: a purchase retry, partial stock failure, or financial failure must not duplicate effects.
- Historical reconciliation: headers/details, returns, totals, dates, actors, source IDs, and rejected/unlinked rows must remain deterministic and reviewable.

## Work Units

1. Inspect repository guidance, current module briefs, Products and Inventory studies, central architecture/decision documents, and the approved backup.
2. Verify backup metadata, restore set `FILE=2`, restore to a new isolated LocalDB database, and set it read-only.
3. Run reusable aggregate-only profiling for schema, keys, references, purchase/return documents, quantities, prices, discounts/bonus, expiry, statuses, arithmetic, actors, and financial candidates.
4. Expand `docs/modules/suppliers-purchases/` into a navigable nine-document study package with evidence classifications and explicit unknowns.
5. Update Products, Inventory, CashFinancial, architecture, decision register, roadmap, and table-coverage references only where this study changes or clarifies a conclusion.
6. Run documentation, coverage, architecture, sensitivity, diff, and link checks; inspect the final diff; commit and push to `origin/dev`.

## Completion Gate

- The restore metadata, database name, read-only state, and exact profiling query outcomes are documented.
- Every required source table and the relevant columns/relationships have a mapping decision or explicit `UNKNOWN`/deferred status.
- No source row content or private contact/financial detail is committed.
- The module remains `READY FOR OWNER REVIEW` only if essential evidence is sufficient; otherwise the report states evidence-limited and implementation-blocked.
- Local and remote `dev` HEAD are equal and the worktree is clean.
