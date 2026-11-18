# Sales and POS Deep Discovery Plan

> **For agentic workers:** This is a documentation and evidence plan. It intentionally produces no application code, PostgreSQL tables, migrations, APIs, frontend pages, or POS business logic.

**Goal:** Establish an evidence-backed Sales/POS design that preserves legacy sales, return, customer, cashier, stock, payment, printing, and financial meaning without inventing transaction states or effects.

**Architecture:** Reuse `PharmaCoreLegacyAnalysis_20261117`, restored from verified backup set `FILE=2`, and enforce `READ_ONLY` before profiling. Store only aggregate results and safe query definitions. Keep Sales as the retail document owner while Products, Inventory, Customers, CashFinancial, Identity/Employees, SystemSettings, and Reports retain their approved ownership boundaries.

**Tech Stack:** SQL Server/LocalDB read-only aggregate profiling, PowerShell/.NET SqlClient execution, Markdown documentation, existing PharmaCore ASP.NET Core/React/PostgreSQL modular-monolith contracts.

**Spec:** User-provided Sales & POS Deep Discovery assignment in the current conversation.

## Global Constraints

- Do not create application features, PostgreSQL tables, migrations, APIs, frontend pages, or POS business logic.
- Never connect to the live pharmacy database or modify the original `.bak`.
- Verify backup identity, isolated server, database name, and `is_read_only=True` before profiling.
- Store no customer names/contact values, invoice content, credentials, raw financial transactions, or production connection strings.
- Classify claims as `VERIFIED`, `INFERRED`, `UNKNOWN`, or `PROPOSED`; never decode opaque flags by names or frequency alone.
- Inventory alone writes stock effects; CashFinancial alone writes approved cash/financial effects; Customers owns customer identity; SystemSettings owns print configuration.
- Preserve source composite identifiers and explicit unresolved/sentinel classifications.
- Push the complete relevant work to `origin/dev` over SSH only after fresh verification.

## Review Focus

- Sales header completeness: missing invoice numbers/dates must be classified without treating the rows as invalid.
- Sales detail reconciliation: all 39,768 rows must be categorized as matched, null-key, orphan, duplicate-join, or another proven category.
- Customer semantics: unmatched/sentinel customer IDs must not become fabricated customers.
- Unit/stock/payment safety: ambiguous unit, expiry, price, payment, or stock semantics must block unsafe posting.
- Return integrity: original sale/line links must use verified composite keys and must not create duplicate stock/refund effects.

## Work Units

1. Verify the reusable analysis database and approved backup metadata; restore read-only if unavailable only under the existing safe procedure.
2. Create and run an aggregate-only Sales/POS profiling script covering source counts, keys, links, header data quality, details gap, customer sentinels, units, prices, payment-like fields, returns, and financial references.
3. Expand `docs/modules/sales-pos/` into a navigable nine-document study package with evidence classifications and explicit unknowns.
4. Correct only material cross-module evidence in Products, Inventory, Purchases, Customers, CashFinancial, SystemSettings, architecture, decisions, and roadmap documents.
5. Run coverage, links, architecture, sensitivity, diff, and profiling checks; inspect the final diff; commit and push to `origin/dev`.

## Completion Gate

- The exact 21-row `Sales_details` gap is reconciled into explicit aggregate categories.
- Sales header missing dates/numbers, customer sentinel values, units, prices, payment-like fields, returns, and financial references are documented from executed profiles.
- No historical source row is silently discarded or promoted to operational posting.
- The module remains `READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED` while high-impact business decisions remain open.
- Local and remote `dev` HEAD are equal and the worktree is clean.
