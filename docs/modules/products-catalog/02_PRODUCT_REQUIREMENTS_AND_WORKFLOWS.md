# Products and Catalog Product Requirements and Workflows

| Field | Value |
|---|---|
| Status | PROPOSED — READY FOR OWNER REVIEW |
| Owner | ProductsCatalog |
| Evidence | [`01_LEGACY_DISCOVERY.md`](01_LEGACY_DISCOVERY.md), [`PRODUCT_CAPABILITIES_AND_SCOPE.md`](../../product/PRODUCT_CAPABILITIES_AND_SCOPE.md), [`PHARMACY_USER_WORKFLOWS.md`](../../product/PHARMACY_USER_WORKFLOWS.md) |
| Non-goal | No implementation, API, table, migration, or screen in this assignment |

## Product outcome

Give pharmacy staff a trustworthy way to find and maintain أصناف without losing legacy identity or creating unsafe assumptions for المخزون, المشتريات, or شاشة البيع. A catalog record is useful only when its source identity, searchable codes, unit evidence, lifecycle state, and ambiguity are visible to the owning workflow.

## Actors and permissions

| Actor | Proposed capability | Boundary |
|---|---|---|
| Catalog administrator | Add, correct, retire, restore, and review catalog records | Backend permission and audit required; no destructive delete of referenced history |
| Pharmacist/senior staff | Search, inspect, approve product attributes and safety classifications | Cannot grant their own permissions or rewrite posted history |
| Purchaser | Resolve a product and inspect approved catalog/unit/supplier inputs | Purchases owns document and cost snapshots |
| Inventory staff | Resolve a product and inspect approved unit/batch context | Inventory owns stock, batch, expiry, and movement decisions |
| Cashier/pharmacist | Fast search/barcode resolution and read-only product context | Sales owns price/discount/posting; ambiguity must stop the line |
| Migration operator | Stage, map, reconcile, reject, and report source records | LegacyImport owns evidence, not product meaning or manual merges |

## Core workflows

### 1. Search and resolve

Search by Arabic/English name, scientific-name candidate, preserved internal code, approved barcode candidate, or source product ID. Search is server-side and paginated for 33,551 source products. Results show the evidence needed to distinguish similar أصناف: name, code/barcode candidates, الشكل الدوائي or unit only when verified, active/deleted raw state, and an ambiguity indicator.

An exact identifier match may still return multiple candidates if the source allows duplicates. The caller receives `no match`, `one match`, or `ambiguous` as an explicit outcome; it never receives an arbitrary first row.

### 2. Add a new item

The future form captures only approved fields. Requiredness is decided by product policy, not inherited from nullable SQL columns. It validates duplicate candidates before save, preserves entered values, and records who made the change. It must not silently invent a barcode, unit conversion, company, expiry behavior, or pricing rule.

### 3. Edit or retire

Edits to mutable catalog attributes create auditable history or a controlled correction. A product referenced by historical purchase/sale/return lines is never deleted or merged destructively. Retirement prevents new operational selection only after the dependent workflow defines that rule; historical display continues to use snapshots and source identifiers.

### 4. Review product detail

The detail view separates:

- identity and source keys;
- Arabic/English/scientific names;
- codes and barcode candidates with collision state;
- approved unit definitions and unresolved legacy unit values;
- group/description/dose/company references with evidence status;
- supplier associations and catalog price inputs;
- read-only stock summary supplied by Inventory;
- historical document references supplied by Purchases/Sales;
- audit, migration, rejects, and unresolved decisions.

Products does not calculate current stock, profit, tax, FEFO, batch availability, or historical invoice totals.

### 5. Barcode ambiguity resolution

After a scan, an exact single result can be selected only when the identifier scope and status are approved. Multiple matches display a clear conflict list with the identifier, Arabic/English name, source product ID, and any verified distinguishing data. Staff choose explicitly or cancel; the system never chooses by name similarity or insertion order.

### 6. Duplicate review

Name/code similarity is a warning and a review queue, not an automatic merge. A merge decision must preserve both source IDs, historical references, line snapshots, and a reversible mapping record. Until approved, both records remain selectable according to their lifecycle and ambiguity rules.

## Requirements and acceptance criteria

| ID | Requirement | Acceptance evidence |
|---|---|---|
| PC-01 | Every migrated catalog record retains source system/table/key | Mapping and reconciliation report with zero unexplained missing source keys |
| PC-02 | Search supports Arabic/English names, approved codes, and barcode candidates | Server-side query tests against realistic catalog volume and mixed-direction display tests |
| PC-03 | Ambiguous identifiers stop selection and expose choices | API/contract test with duplicate identifier candidates and UX conflict state |
| PC-04 | Product edits cannot rewrite posted transaction snapshots | Cross-module contract and integration test |
| PC-05 | Unit/conversion values are never guessed | Unresolved conversion fixtures are rejected/deferred with reason codes |
| PC-06 | Inventory stock is read-only from Products | Ownership audit and negative test that Products cannot write Inventory balances |
| PC-07 | Supplier/company roles remain distinct until evidenced | Mapping review shows source IDs and unresolved role classification |
| PC-08 | Deleted/active source flags are preserved separately from target lifecycle | Reconciliation report includes raw values and approved interpretation |
| PC-09 | Product list supports loading, empty, filtered-empty, error, unauthorized, forbidden, and conflict states | Frontend contract/state tests when implementation is approved |

## Explicit non-requirements for this phase

No assumed therapeutic equivalence, automatic substitution, FEFO, batch allocation, expiry threshold, negative stock, price calculation, tax calculation, supplier balance, barcode generation, or controlled-medicine workflow is approved by this document.
