# R1-A grouped reporting API handoff

**Delivery note:** R1-B consumed these contracts and is now implemented; see [R1 implementation status](R1_IMPLEMENTATION_STATUS_2026-12-17.md). This document remains the API contract reference, not a pending UI assignment.

**Scope:** Backend contracts delivered for R1-A. R1-B owns the report UI wiring; these endpoints do not change existing report response shapes.

## Operational Sales Analysis

- `GET /api/reports/sales-analysis/groups`
- `GET /api/reports/sales-analysis/groups/details`
- Group dimensions: `BusinessDate`, `Customer`, `Store`, `Product`, `Employee`, `PaymentMethod`.
- The request repeats the report's `from`, `to`, `storeId`, `customerId`, and `search` filter scope. Details also send `dimension` and the returned `groupKey`.
- Every group page returns `totalGroupCount` and totals over the full filtered invoice population, independent of the current group page. Previous-period counts/amounts and per-metric percentage changes are included.
- Grain rule: invoice totals are returned for invoice-level dimensions; product groups return line totals; payment-method groups return payment-allocation totals. Unsupported cross-grain values are `null`, never copied across a one-to-many join.
- Details return invoices for date/customer/store/employee groups, sale lines for product groups, and allocations for payment-method groups.

## Stock Availability

- `GET /api/reports/stock-availability/groups`
- `GET /api/reports/stock-availability/groups/details`
- Dimensions: `Product`, `Store`, `Unit`, `ExpiryStatus` (`unknown`, `expired`, `expiring`, `valid`). Expiring uses the current pharmacy business date through 90 days ahead.
- Group results distinguish `positionCount`, `availablePositionCount`, `sellablePositionCount`, established-zero and unestablished positions. `physicalQuantityText` and `sellableQuantityText` are present only when all relevant quantities are known and the group is within one unit; the `*IsExact` and `hasMixedUnits` flags describe availability.
- Expansion accepts the same search/store/status/expiry filters plus returned `dimension` and `groupKey`. It returns the normal availability row contract, including exact numerator and denominator where a balance is rational.

## Historical Sales Activity

- `GET /api/reports/historical-sales/groups`
- `GET /api/reports/historical-sales/groups/details`
- Dimensions: `SourceChronology`, `Product`, `Customer`, `Store`, `Actor`. Actor grouping requires `actorRole=Cashier` or `InsertedBy` so those source roles are not merged.
- Requests preserve `sourceTable`, `insertedFrom`, `insertedTo`, customer/store/product filters and search. Details repeat the full scope with the returned group key.
- Metrics are header, line and mapped-line counts only. Source insertion date is not a sale date; no revenue, cost, tender or balance is inferred.

## Permissions and API types

The existing report permission sets still apply. Customer and employee dimensions are additionally checked before returning a label or total; payment-method groups also require `reports.financial.view` and `cash.summary.view`. Do not generate filter options from response counts or group totals the caller is not authorized to inspect.

Typed request/response records live in `Modules/Reports/DTOs/ReportingFoundationDtos.cs`. Domain read contracts live under Sales and Inventory interfaces. Keep frontend money and quantity values as the API's decimal/rational text; do not convert them to JavaScript `number` for arithmetic.

API responses use camelCase JSON. For a paged group, render the returned `items`, page fields and `totalGroupCount`; show full filtered totals from the response summary rather than summing only the visible page. Expansion must resend the original report filters verbatim.
