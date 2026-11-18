# Customers and Customer Accounts Deep Discovery Plan

## Goal

Produce an evidence-backed Customers/Customer Accounts design for PharmaCore without implementing application features, PostgreSQL schema, APIs, frontend pages, or import executables. Correct stale customer and CashFinancial source claims, profile the isolated legacy restore with aggregate-only SQL, document ownership/contracts/UX/migration gates, and push the verified documentation to `origin/dev`.

## Constraints

- Work only on `dev`; preserve the existing modular-monolith architecture.
- Use `PharmaCoreLegacyAnalysis_20261117` on LocalDB, verify `ONLINE` and `READ_ONLY=True`, and never connect runtime code to the legacy source.
- Reuse the approved restore and backup evidence; never modify or commit the `.bak`.
- Emit counts, distributions, ranges, join coverage, and duplicate excess only; do not export names, contacts, addresses, account values, notes, or credentials.
- Keep evidence classified as `VERIFIED`, `INFERRED`, `UNKNOWN`, or `PROPOSED`; do not infer debt, insurance, contract, or payment semantics from field names.

## Review scope

- Exact source metadata and aggregate counts for `Customer`, `Customer_Class`, `Customer_Area`, `customer_contracts`, `Gedo_customers`, customer-linked sales/returns, `Gedo_Financial`, `Account_Tree`, and related zero-row/financial structures.
- Identity/code/contact completeness and duplicate-candidate counts without revealing values.
- Customer class/area/contract coverage, lifecycle flags, audit coverage, money-field distributions, financial-reference candidates, and walk-in/sentinel history.
- Proposed Customer ownership, Sales/CashFinancial/Reports/Identity/LegacyImport contracts, Arabic RTL UX, privacy/security, migration and reconciliation gates.

## Work units

1. Verify repository state, mandatory architecture/skills, LocalDB instance, database read-only state, and approved backup identity.
2. Create and execute `scripts/profile-legacy-customers.sql` against the isolated restore.
3. Correct the existing Customers brief and CashFinancial source claims without hiding the prior inconsistency.
4. Add a linked Customers deep-study package covering discovery, identity/classification, workflows, integration, UX, backend/contract candidates, migration/reconciliation, and risks/decisions.
5. Update only evidence-affected master documents, Sales/POS, decision register, and cross-module ownership docs.
6. Run SQL/documentation/architecture/diff/sensitive-data checks, inspect the complete diff, commit all task changes, push SSH to `origin/dev`, and verify local/remote SHA equality and clean worktree.

## Completion gate

`READY FOR OWNER REVIEW — IMPLEMENTATION BLOCKED` unless all high-impact identity, duplicate, walk-in, credit, contract/insurance, financial-reference, privacy, and migration decisions are explicitly approved. No target entity or endpoint is implemented by this assignment.
