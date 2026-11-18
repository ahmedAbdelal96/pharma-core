# PharmaCore MVP and Vertical-Slice Implementation Plan

**Status:** `ARCHITECTURE BASELINE — READY FOR OWNER REVIEW`
**MVP definition:** A secure, single-store pharmacy operating core that can create/receive/dispense real pharmacy items, preserve auditability, and run with a controlled legacy evidence transition. It is not a complete ERP or final legacy cutover.

## MVP operational scope

The first usable release includes:

- secure first-install bootstrap, login/session lifecycle, account suspension, role/scope enforcement, audit, and employee-account linking;
- pharmacy/store configuration required by the operating site and browser-safe receipt settings;
- product catalog with approved product identity, barcode lookup, approved unit definitions, price fields, and duplicate review;
- inventory positions and immutable movements with one approved opening baseline, store scope, expiry/batch evidence, count/adjustment workflow, and negative-stock policy;
- supplier master and purchase receiving with line quantity/unit/bonus/expiry capture, draft/posted separation, and Inventory receipt contract;
- fast POS sale for approved units and approved tender scope, walk-in customer outcome, stock concurrency, receipt/reprint behavior, and immutable posted sale;
- basic registered customer identity and approved credit/settlement only if CashFinancial decisions are accepted;
- essential reports: operational counts, current stock/expiry/shortage views, posted sales/purchases, and visible reconciliation warnings. Financial KPIs remain blocked until their definitions are approved;
- staged legacy evidence and migration readiness visibility, but no production cutover until the rehearsal gates pass.

## Explicitly deferred

Full accounting/ledger, supplier/customer historical balance promotion, insurance/contracts, multi-branch synchronization, advanced payroll/commission, controlled-medicine legal workflows, automated FEFO, complex split/network/credit tenders, offline POS, raw-printer agents, broad sensitive exports, and complete historical financial posting.

## Vertical slices

| Slice | Scope and ownership | PostgreSQL/backend | Frontend UX | Dependencies and migration impact | Mandatory tests / acceptance |
|---|---|---|---|---|---|
| 0. Secure foundation | Platform + Identity bootstrap contract | Replace `IsActive` authority with approved status/lockout; credential/session/audit/override contracts; no anonymous writes | Login, forced password change, forbidden/expired session, safe error states; no raw IDs/secrets | Bootstrap owner decisions; no legacy hashes; current foundation schema must be forward-compatible | Real PostgreSQL migration/integration; 401/403, lockout, revocation, concurrency, audit, restart; owner can log in and revoke a session |
| 1. Employees and account link | Employees minimum master, lifecycle, Identity link | Employee source ID, job reference, current optional account link; field-level privacy DTOs | Employee list/detail with Arabic labels, sensitive-field permission, suspension confirmation, conflict state | Employee evidence: 5 rows, Jobs 8; no automatic role mapping; actor attribution contract | PostgreSQL FK/unique tests, masking, lifecycle/session revocation, legacy mapping reconciliation; owner can create/link/suspend one employee |
| 2. System Settings | Pharmacy identity, store scope, receipt baseline | Mapped `pharmacy_profiles`/settings only, concurrency and protected write | Arabic-first configuration, print preview, browser print failure/retry; no raw device promises | Identity and store scope; `co_inf` null/blank/opaque fields remain explicit | API/UI/DB integration, concurrency, protected write, print/reprint acceptance |
| 3. Products/Catalog | Product identity, barcode, approved units | Product/source mapping, identifier candidates, unit/conversion constraints, paginated queries | Search by اسم الصنف/المادة الفعالة/الباركود, duplicate review, unit display, loading/empty/error | Legacy Products/Product_units/Companys evidence; owner approves conversion | Real PostgreSQL unique/collision tests, source-ID mapping, barcode ambiguity; pharmacist can find and approve an item |
| 4. Inventory baseline | Stock positions, movements, count, expiry | Inventory-owned movement ledger/projection, snapshot import evidence, idempotent baseline, store scope, concurrency | الرصيد, التشغيلة, الصلاحية, الجرد, النواقص; count/adjust conflict and permission states | Product/unit decisions; 9,692 snapshot candidates; one baseline only | Quantity decimal tests, duplicate effect/idempotency, baseline reconciliation, negative/expiry policy; operator can reconcile a count |
| 5. Purchases/receiving | Supplier + draft/posted purchase | Header/lines/returns, decimal precision, Inventory receipt contract, no unapproved payable | شركات التوزيع, فاتورة شراء, بونص, الصلاحية; draft/posted/reject states | Supplier/company distinction, unit/bonus/total decisions; 811/13,555 history | PostgreSQL transaction/rollback, line totals, duplicate retry, stock effect; purchaser receives an approved invoice |
| 6. Sales/POS | Sale, walk-in, approved tender, receipt | Fast product lookup, cart validation, stock reservation/effect, CashFinancial tender, immutable posting | Keyboard/barcode-first شاشة البيع, F9 only when approved, error/conflict, reprint | Product/Inventory/Purchases and payment decision; 24,656/39,747 history preserved | End-to-end real DB sale, concurrent stock, idempotent confirmation, payment failure, reprint; cashier completes a sale |
| 7. Customers + Cash slice | Registered customer and minimum cash/payment | Customer identity/eligibility; CashFinancial confirmed tender and bounded settlement | Customer search/privacy, walk-in vs registered, payment confirmation, no guessed balance | D-109/D-112 decisions; financial codebook still blocks historical balances | Authorization, decimal/money, balance conservation, refund boundary; owner verifies a payment/settlement |
| 8. Essential Reports | Operational read contracts | Server pagination, metric dictionary, provenance/date basis/reconciliation status | KPIs with source/as-of/warnings, export permission, blocked states | Consumes only approved public contracts; no shadow facts | Query/integration/permission/export tests; operator sees stock/sales status without false financial KPI |
| 9. Legacy rehearsal and cutover | LegacyImport controlled run | Run/snapshot/observation/mapping/attempt/effect/reject/reconciliation/approval artifacts | Operator console with role separation, RTL states, cutover artifact, recovery | All prior slices, exact source lineage, sanitized rehearsal | Repeat run, changed snapshot, duplicate key/effect, reject/retry, activation/recovery, full reconciliation; no production cutover until go/no-go |

## Definition of Done for every slice

1. Approved owner scope and decision IDs are linked.
2. Legacy equivalent, source fields, identifiers, relationships, and disposition are classified.
3. One write owner and narrow public contracts are documented and enforced.
4. Backend DTO validation, authorization, ProblemDetails, pagination, concurrency, idempotency, and audit behavior are tested where applicable.
5. PostgreSQL migration is forward-only, reviewed, and verified against a dedicated real database; InMemory is not accepted.
6. Frontend uses the canonical module structure and shared components, with Arabic pharmacy copy, RTL/mixed-direction handling, keyboard/accessibility, and relevant loading/empty/error/forbidden/conflict states.
7. Unit, architecture, and real PostgreSQL integration tests pass; E2E is run when interaction crosses the browser/API boundary.
8. A realistic pharmacist/cashier/operator acceptance journey passes without manual database edits.
9. Final diff, migration/reconciliation evidence, unresolved decisions, and rollback/recovery behavior are reported.

## Recommended first implementation slice

Slice 0 — **Secure foundation** — is implemented and independently reviewable. It is bounded to bootstrap, login/session, account status/lockout, role/permission resolution, employee-account linking, audit, and safe recovery. Do not start Products, System Settings UI, or LegacyImport execution until their own owner decisions and legacy mapping evidence are accepted. D-100 remains a run-bound cutover authorization decision and is not a normal durable permission.
