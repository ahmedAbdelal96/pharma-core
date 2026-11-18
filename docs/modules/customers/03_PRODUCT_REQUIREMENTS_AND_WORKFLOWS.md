# Customers — Product Requirements and Pharmacy Workflows

## Product boundary

The Customers module is a focused pharmacy customer directory and attribution capability, not a general CRM. It supports identity, privacy-safe search, history navigation, approved eligibility, and audited duplicate review. Sales owns the sale; CashFinancial owns money; Customers does not invent balances or payment rules.

## Workflow design matrix

| Workflow | User and objective | Owner and required information | Validation/state/effects | Permission, audit, recovery, acceptance |
|---|---|---|---|---|
| Search for customer | Authorized cashier or staff member finds a registered customer quickly | Customers; approved search term, scope, page, sort | Server-side search; no client-wide data load; read-only | Customer-search permission; audit only safe metadata; acceptance: relevant paginated results and no unauthorized disclosure |
| Add customer | Authorized staff records a new customer when identity is needed | Customers; required identity fields approved by policy | Validate input and duplicate candidates; `Draft` → `Active` only after save; no sale/cash effect | Create permission, actor/reason audit; conflict returns 409; acceptance: no duplicate silent create and source mapping absent is explicit |
| Edit customer information | Authorized staff corrects contact/profile data | Customers; target ID and concurrency token | Validate changed fields; preserve audit trail; no history rewrite | Update permission; stale version is a conflict; acceptance: only approved fields change and historical sale snapshots remain unchanged |
| View customer history | Staff reviews registered-customer purchases and returns | Sales public read contract; customer ID and date/filter/page | Reports exact date basis and source/reconciliation state; no recalculated financial truth | History permission; access is scoped; acceptance: historical source links and missing-source state remain visible |
| Use walk-in attribution | Cashier completes an ordinary sale without creating a fake customer | Sales; explicit `WalkIn` attribution | `Draft` → `Posted` with no Customer FK requirement; raw legacy sentinel preserved only for migrated history | Sales posting permission; audit sale/actor; acceptance: walk-in sale posts without a fabricated master row |
| Attach registered customer to sale | Cashier associates a sale with a known customer | Sales consumes Customers resolution contract | Resolve active/allowed target; immutable sale snapshot captures customer reference/display snapshot; no customer balance write | Sales permission plus customer-read permission; conflict/unknown resolution blocks or asks for decision; acceptance: sale history remains attributable |
| Review return history | Staff reviews customer-linked sales returns and walk-in returns | Sales; source return references and attribution state | Preserve `customer_id=0` as historical sentinel; no refund/stock effect from read | Return-history permission; audit access; acceptance: return history distinguishes walk-in, registered, and unresolved |
| Review account eligibility | Authorized cashier checks whether a customer may use an approved credit/contract workflow | Customers policy contract plus CashFinancial authority where money is involved | `Unknown`/`NotConfigured` is safe; no eligibility inferred from legacy money fields; no write effect | Eligibility permission; reason and source contract are logged; acceptance: unknown never displays as approved credit |
| View approved financial balance | Finance-authorized user views an authoritative balance | CashFinancial public read contract; customer reference and as-of context | Read-only, reconciled or explicitly unreconciled result; Customers stores no copy | Finance/customer-balance permission; safe audit; dependency failure is visible; acceptance: no second editable balance |
| Apply customer-specific discount when approved | Cashier applies a product/sale policy only after product/finance approval | Sales owns sale price calculation; Customers exposes policy eligibility only | Backend calculates; legacy discount fields remain snapshots until decoded; no client math | Explicit discount permission; audit reason and source; acceptance: unsupported policy blocks rather than defaults |
| Review classes/contracts | Authorized staff reviews supported classification references | Customers; class/area source mapping; contracts only if populated/approved | Empty `customer_contracts` appears as not configured, not as no entitlement; class/area labels preserve source provenance | Admin/product permission; audit edits; acceptance: no insurance or contract workflow appears from empty evidence |
| Merge duplicate identities | Customer administrator resolves an approved duplicate | Customers; candidate pair, evidence, survivor, reason | Review → approved/rejected; non-destructive redirect; historical source IDs retained | High-privilege permission and dual review if required; immutable audit; rollback is a reviewed reverse decision, not destructive undo |
| Retire/deactivate customer | Authorized staff stops ordinary selection without losing history | Customers; target ID, reason, concurrency token | Active → Retired; existing sales/history remain readable; no financial reversal | Lifecycle permission; reason required; acceptance: retired history and source mapping remain available |
| Review unresolved legacy references | Migration/operator investigates source rows not safely mapped | LegacyImport staging; source tuple, raw flags, reason, reconciliation status | `Staged` → `Mapped`, `Rejected`, `Deferred`, or `AcceptedAsHistoricalUnknown`; never auto-create identity | Migration permission; evidence and decision audit; acceptance: counts reconcile with zero unexplained loss |

## Shared workflow invariants

- Customer identity is never created merely to satisfy a sale foreign key; walk-in is a first-class Sales attribution.
- Posted sales and returns retain immutable customer attribution snapshots and original source references.
- Credit, payment, refund, balance, and ledger effects belong to CashFinancial and are idempotent/reconciled there.
- Every write has an actor, reason where material, concurrency check, and a safe conflict path.
- Empty, filtered-empty, unauthorized, forbidden, validation, dependency-unavailable, conflict, and unresolved-migration states are product states, not hidden exceptions.

## Out of scope until separately approved

Insurance claims, insurer billing, loyalty, marketing, messaging, household CRM, patient medical records, automated credit scoring, external payment providers, and automatic identity merging are not part of this study.
