# Customers Module Brief

**Status:** REVIEWED — NOT READY FOR IMPLEMENTATION
**Evidence date:** 2026-11-18
**Owner:** Customers
**Authority:** [legacy schema inventory](../../database/legacy-schema-inventory.md), [legacy relationships](../../database/legacy-relationships.md), [coverage matrix](../../database/LEGACY_TABLE_COVERAGE_MATRIX.md)

## Purpose and scope

Own customer identity, contact data, classification, account/credit policy if approved, and privacy-safe references from sales. It does not own sale documents or financial posting.

## Legacy evidence

- `Customer` (25), `Gedo_customers` (78), `Customer_class` (4), `Customer_Contract` (1), and customer-related tables are candidates.
- Sales-to-customer matching is sparse: 40 matched candidates and 24,616 orphan/sentinel candidates in the documented analysis.
- A numeric or blank customer value may represent walk-in/sentinel semantics rather than a missing real person.

## Actors and workflows

Authorized staff search/create customers, attach a customer to a sale when needed, and review account eligibility. Sales must support walk-in customers without mutating master data or fabricating a customer record.

## Ownership and consumers

Customers owns identity and customer policy. Sales references it; Cash/Financial may consume approved balances; Reports groups by customer only where the source relationship is reliable; Identity does not own customer access.

## Migration and reconciliation

Preserve source identifiers, raw names/contact values, class/contract values, and sentinel codes. Separate real customers from walk-in/unknown rows. Reconcile source counts, duplicate candidates, sales links, and rejected/ambiguous identity matches.

## Risks and open decisions

Clarify deduplication authority, privacy/consent, walk-in representation, credit/contract semantics, archival rules, and whether `Gedo_customers` is a master, transaction, or reporting source.

**Readiness:** NOT READY — identity and sentinel semantics are not verified.

## Sales/POS evidence correction — 2026-11-18

The exact sales profile found 24,616 headers with raw `customer_id=0` and only 40 headers matching a `Customer.customer_id`; all 24,656 headers carry a non-null source value. The `0` population is preserved as walk-in/sentinel evidence, not repaired by creating a customer. Customer migration must reconcile the 25 master rows, 78 `Gedo_customers` rows, and the sale references separately, with no invented credit/account relationship.
