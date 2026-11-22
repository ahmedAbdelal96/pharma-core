# Inventory Product Requirements and Pharmacy Workflows

| Field | Value |
|---|---|
| Status | IMPLEMENTED MODERN PATH — LEGACY POLICY GATES REMAIN |
| Owner | Inventory |
| Evidence | [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md), [cross-module workflows](../../architecture/CROSS_MODULE_WORKFLOWS.md), [product study](../products-catalog/README.md) |
| Implementation status | Modern synthetic/approved workflows are implemented end-to-end; LegacySnapshot/ReconstructedHistory and unresolved legacy policy paths remain fail-closed |

## Product outcome

Pharmacy staff must be able to answer “كام في الرصيد؟ وفين؟ وبأي صلاحية؟” without the system maintaining competing quantities or presenting a guessed unit/batch interpretation. Every posted stock effect must be attributable to a source document or an approved adjustment, retry-safe, and reconcilable.

## Actors

| Actor | Goal | Allowed inventory concern |
|---|---|---|
| Inventory staff | Inspect, count, adjust, transfer, and review discrepancies | Inventory actions with permission, reason, and audit |
| Purchaser | Receive accepted purchase quantities | Purchases owns document; Inventory accepts a typed posting intent |
| Cashier/pharmacist | Sell an available item | Sales owns sale; Inventory authorizes/deducts approved quantity |
| Store supervisor | Approve count/adjustment/transfer | Approval policy remains an owner decision |
| Migration operator | Load a snapshot and preserve historical evidence | LegacyImport owns staging/reconciliation; never invents movements |
| Reports user | Review as-of stock, expiry, shortages, and history | Reports reads authoritative inventory contracts |

## Workflow catalogue

### 1. View current stock

**Actor/goal:** Inventory staff or pharmacist searches الرصيد by صنف and store.
**Trigger:** Open stock overview or search by name/code/barcode.
**Steps:** Products resolves identity → Inventory queries current balance/availability → user sees store, quantity, approved unit, expiry/batch context, freshness, and unresolved state.
**Owner/effect:** Inventory read only; no stock mutation.
**Audit/failure:** Record access only when policy requires; return loading/error/forbidden and stale-data context.
**Open:** Exact available quantity versus reserved quantity, and whether batch/expiry is part of stock identity.

### 2. Receive a purchase

**Actor/goal:** Purchaser receives أصناف from a supplier.
**Trigger:** Purchases posts an approved receiving document.
**Steps:** Purchases resolves product/unit → captures line snapshot and accepted quantity → Inventory validates approved unit/expiry/batch input → Inventory applies one idempotent inbound movement → result links to purchase line.
**Owner/effect:** Purchases owns document; Inventory owns quantity delta.
**Audit/failure:** A missing product/unit or invalid quantity rejects before mutation; retry uses source document/line idempotency and cannot double-add.
**Open:** Bonus quantity, batch/expiry, partial packs, cost valuation, and posting transaction boundary.

### 3. Issue stock through sales

**Actor/goal:** Cashier/pharmacist dispenses an item from شاشة البيع.
**Trigger:** Sales confirms a line/document.
**Steps:** Sales resolves product/unit → Inventory checks available quantity under concurrency → Sales posts the sale with an immutable line snapshot → Inventory applies one outbound movement.
**Owner/effect:** Sales owns sale; Inventory owns stock deduction.
**Audit/failure:** Insufficient stock/conflict rejects without a sale; retry cannot deduct twice; print failure cannot trigger a second stock effect.
**Open:** Negative stock, reservation necessity, batch selection, and atomic boundary between sale/payment/stock.

### 4. Returns

**Actor/goal:** Staff process a مرتجع مشتريات or مرتجع مبيعات.
**Trigger:** Approved return references an original document or an explicit exception.
**Steps:** Owning module validates source line and eligibility → Inventory receives signed movement intent with product/unit/expiry/batch evidence → Inventory posts the opposite movement only once.
**Owner/effect:** Purchases/Sales own return document; Inventory owns stock effect; CashFinancial owns money effect.
**Open:** Return-to-stock eligibility, changed packaging/expiry, orphan returns, and unlinked legacy return evidence.

### 5. Expiry and near-expiry review

**Actor/goal:** Staff identify أدوية قربت تنتهي or منتهي الصلاحية.
**Trigger:** Inventory report/filter or product detail.
**Steps:** Inventory reads stored expiry evidence → applies an owner-approved date interpretation and threshold → displays current availability and action eligibility.
**Owner/effect:** Inventory owns visibility; Sales blocking/FEFO is a separate policy decision.
**Open:** Month/year versus date precision, timezone, threshold, expired-stock disposition, and whether a null expiry is sellable.

### 6. Stock adjustment

**Actor/goal:** Authorized staff correct a verified discrepancy.
**Trigger:** Physical observation or approved reconciliation.
**Steps:** Select stock identity → enter counted/delta quantity and reason → validate concurrency → approve if required → post one adjustment movement and refresh balance.
**Owner/effect:** Inventory owns movement and balance.
**Audit/failure:** Before/after, actor, reason, source, and approval are immutable; stale row conflicts and invalid quantity are actionable errors.
**Open:** Absolute count versus delta input, approval threshold, negative result, and valuation treatment.

### 7. Physical stock count

**Actor/goal:** Staff perform جرد الصيدلية.
**Trigger:** Approved count session for a store/scope.
**Steps:** Freeze or version the expected baseline → capture counted quantities in approved unit → review variances → approve adjustments → post differences with count reference.
**Owner/effect:** Inventory owns count and resulting adjustments.
**Open:** Concurrent sales/purchases, offline counting, partial scope, unit conversion, and count approval.

### 8. Opening stock

**Actor/goal:** Migration/cutover team establish starting stock.
**Trigger:** Approved cutover baseline.
**Steps:** Import source snapshot per store/product and approved stock identity → preserve source timestamp and uncertainty → create one auditable opening baseline/effect according to cutover decision → reconcile to source snapshot.
**Owner/effect:** Inventory owns target baseline; LegacyImport owns mapping evidence.
**Open:** Snapshot versus movement history, late transactions, effective time, and whether source rows can be grouped by expiry/counter.

### 9. Store transfer

**Actor/goal:** Move stock between stores.
**Trigger:** Approved transfer document.
**Steps:** Validate source/destination and product/unit → create paired outbound/inbound movements with one transfer reference → commit or recover as a coherent state.
**Owner/effect:** Inventory owns both sides.
**Open:** Current store/branch scope, in-transit state, batch retention, valuation, and partial receipt.

### 10. Shortages and unavailable items

**Actor/goal:** Review النواقص and decide replenishment.
**Trigger:** Shortage record or stock below an approved threshold.
**Steps:** Preserve shortage source evidence → resolve product/store if deterministic → show unresolved namespace state when not → Purchases may use the record as a read input.
**Owner/effect:** Inventory owns shortage state; Purchases owns replenishment.
**Open:** Meaning of `class`/`general`, threshold, vendor association, lifecycle, and 3,983/4,849 unmatched keys.

### 11. History and discrepancy review

**Actor/goal:** Supervisor reconciles a current balance to source documents and adjustments.
**Trigger:** Discrepancy, audit, report, or migration validation.
**Steps:** Query movement history and balance as-of → distinguish target movements, legacy snapshot, and preserved source evidence → show discrepancy reasons and unresolved links.
**Owner/effect:** Inventory owns stock explanation; Reports presents governed read models.
**Open:** As-of semantics, historical reconstruction coverage, and source timestamp trust.

## Proposed state and recovery rules

Future stock effects should distinguish `Intent`, `Validated`, `Posted`, `Rejected`, `Conflict`, and `Reversed` only after owner approval. A posted movement is immutable; corrections use reversal/adjustment. A retry with the same source reference is idempotent. A partial cross-module failure is visible as pending/recovery evidence, never silently treated as success.
