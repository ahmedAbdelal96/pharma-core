# Sales Returns and Posting Consistency

## Legacy return evidence

`Back_sales_header` has 1,183 rows and `Back_Sales_details` has 1,388 rows. All return lines match return headers, all return `sales_id` values match `Sales_header`, all products match `Products`, and all return lines match an original sale line by `(sales_id, details_id)`.

The composite pair is essential: joining by `details_id` alone is ambiguous for all 1,388 return lines. There are 1,376 distinct original line pairs and 12 duplicate pair excess rows, so target migration must aggregate/reconcile repeated returns rather than create duplicate reversals.

All return headers have `customer_id=0`; no return customer matches Customer. Return cashier and financial candidate joins match available Employee/Gedo_Financial rows, but that does not prove a refund or stock effect occurred.

## Proposed return lifecycle

`DraftReturn` → `ApprovedReturn` → `StockReversalPending` and/or `RefundPending` → `Completed`.

Exceptions: `UnlinkedHistoricalReturn`, `Rejected`, `PostingFailed`, `Reversed`, and `HistoricalUnclassified`.

For a future operational return:

1. Resolve original posted sale and original line by the verified source/target identity.
2. Calculate returnable quantity as accepted quantity minus prior approved returns under one approved unit model.
3. Capture return unit, expiry/batch, price, discount, reason, actor, and customer/walk-in context.
4. Ask Inventory whether goods can re-enter sellable stock; damaged/expired/unknown goods require an explicit exception path.
5. Ask CashFinancial to reverse/refund the approved effect once.

Historical rows with unverified effect lineage remain preserved as historical return documents and do not automatically reverse stock or cash.

## Posting consistency

Sales stores one immutable document/line snapshot and one posting attempt reference. Inventory owns one stock movement per approved line. CashFinancial owns one payment/refund effect. Each effect has a stable idempotency key derived from source document/line/effect type. Repeated requests, browser refresh, uncertain responses, and print retry cannot create duplicate stock or refunds.

The single PostgreSQL modular monolith can coordinate local transaction state without distributed transactions. If an effect fails after the document is stored, the document remains explicit `PostingFailed`/pending and is retryable; it is never reported as fully posted.
