# 02 — Dependency and Import Ordering

**Status:** PROPOSED ORDER — OWNER APPROVAL REQUIRED

## Ordering principle

The order below is a validation and evidence order, not permission to implement every target module. PostgreSQL remains the runtime source of truth only after the owning domain accepts a reconciled target fact. LegacyImport never bypasses a domain service or posts a business effect directly.

```mermaid
flowchart TD
  R[Run manifest and source snapshot] --> S[Restricted raw staging]
  S --> M[Source identity and mapping]
  M --> REF[Reference/master validation]
  REF --> EMP[Employees and approved identity enrollment]
  REF --> PROD[Products, units, companies, identifiers]
  EMP --> ACT[Historical actor map]
  PROD --> STOCK[Inventory baseline classification]
  PROD --> PUR[Historical purchases and returns]
  PROD --> SALE[Historical sales and returns]
  REF --> CUST[Customers and classifications]
  PUR --> FIN[CashFinancial evidence classification]
  SALE --> FIN
  CUST --> FIN
  STOCK --> REC[Cross-domain reconciliation]
  PUR --> REC
  SALE --> REC
  FIN --> REC
  ACT --> REC
  REC --> CUT[Cutover approval gate]
```

## Proposed phases

| Phase | Evidence/mapping work | Promotion gate |
|---|---|---|
| 0. Provenance | Verify exact LocalDB identity, approved backup set, `ONLINE`, `READ_ONLY`, schema fingerprint, and profile run | Source snapshot is immutable and safe to analyze |
| 1. Technical staging | Preserve source table/key/row status, restricted raw fields, source hash, and run identity | Every staged row has a deterministic source tuple |
| 2. Reference baseline | Stores, Jobs, Employees, Customers/classes, Companies/Vendors, product groups/units/descriptions | Parent identity and unresolved references are enumerated |
| 3. Product identity | Products, identifiers, company/product-vendor relationships, unit evidence | No ambiguous product or unit is promoted as sellable |
| 4. Actor/security | Employee mapping, optional account enrollment, login history, EMP_CONTROL evidence | No credentials/flags are reused; actor coverage is reconciled |
| 5. Inventory baseline | Product_Amount snapshot candidate, change/update evidence, stores/stock identity | Exactly one approved opening-baseline path per stock identity |
| 6. Historical documents | Purchases, sales, returns, customer attribution, source dates and prices | Headers/details/returns map or remain explicit historical rejects |
| 7. Financial evidence | Gedo and candidate document references | No row becomes payment, payable, receivable, journal, or opening balance without codebook approval |
| 8. Reconciliation/rehearsal | Counts, keys, references, effects, idempotency, recovery, operator acceptance | Rehearsal passes all approved gates |
| 9. Cutover | Final snapshot/watermark, delta, freeze, approvals, target activation | Owner-authorized go/no-go and post-cutover monitoring |

Cross-domain dependencies are one-way: Products and Stores are read dependencies for documents and inventory; Employees and Identity supply actor context; Sales/Purchases own commercial history; Inventory owns stock effects; CashFinancial owns only approved financial effects; Reports consumes reconciled contracts.
