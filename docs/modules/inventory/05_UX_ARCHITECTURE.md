# Inventory UX Architecture

| Field | Value |
|---|---|
| Status | PROPOSED — READY FOR OWNER REVIEW |
| Audience | Inventory staff, pharmacist, purchaser, cashier, supervisor, migration/reconciliation operator |
| Design authority | PharmaCore frontend architecture, Arabic/RTL pharmacy reference, [inventory workflows](02_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) |
| Implementation status | Backend evidence/status contract delivered; frontend route and posting/balance UI remain a separate task and operational posting is blocked |

## Information architecture

Inventory should be one coherent work area with task-focused views, not one giant screen and not a maze of tiny routes:

1. **الرصيد والمخزون:** search/filter current stock by store, صنف, approved unit, expiry/batch state, and availability.
2. **تفاصيل رصيد الصنف:** identity from Products, store positions, approved unit/expiry/batch context, freshness, and links to history.
3. **حركة المخزون:** movement timeline with source document, signed quantity, unit, actor, reason, and posted/reversed state.
4. **الجرد والتسويات:** count sessions, variance review, and approved adjustment action.
5. **النواقص:** shortage review with unresolved product/vendor namespace states.
6. **الصلاحية:** expiry/near-expiry visibility using backend-provided dates and thresholds only.
7. **التحويل بين المخازن:** future workflow only after store/transfer policy approval.
8. **المراجعة والاستيراد:** authorized migration snapshot/reconciliation evidence, separate from daily operations.

## Stock overview

Use a dense shared `DataTable` with server-side search, filters, sorting, and pagination. The primary search supports Arabic/English name, approved code/barcode, and source ID when authorized. Display `الرصيد` with its store, unit, as-of/freshness, and unresolved-data indicator. Never show a raw number without unit context.

Use the existing shared components: `DataTable`, `FilterBar`, `SearchField`, `Pagination`, `EmptyState`, `ErrorState`, `MoneyDisplay`, `PackQuantityDisplay`, `ExpiryBadge`, `BatchDisplay`, `BarcodeScanInput`, `BidiText`, `ConfirmDialog`, `DetailDrawer`, and `Dialog` as the approved interaction requires. No raw table or direct fetch from components.

## Product stock detail

Open a detail drawer when the user needs to preserve list context; use a page when the record has movement, batch/expiry, count, or reconciliation depth. Sections:

- صنف identity and approved product data from Products;
- store/location positions;
- approved unit and packaging status;
- expiry and batch grouping with explicit unknown/absent state;
- current balance and availability decision from Inventory;
- movement history and source document links;
- النواقص and discrepancy indicators;
- permission-controlled adjustments and count actions.

The screen must distinguish **current stock** from **historical quantity** and **legacy snapshot**. A legacy snapshot is labeled as a snapshot, not presented as a movement or a reconstructed balance.

## Adjustment and count flow

Use a focused dialog or page based on quantity complexity and approval risk. The user selects a stock identity, enters a measured quantity or delta according to the approved workflow, selects a reason, reviews before/after, and confirms. The backend returns the final authoritative result. A stale record shows a conflict and reload/review action; it never overwrites silently.

## Scanner and keyboard

Barcode search is an explicit text input that preserves leading zeros and sends resolution to Products. The existing `BarcodeScanInput` behavior can be reused when the approved task needs it: focus support, Enter submission, trimming of nonblank input, and clear-after-submit. Function-key shortcuts are task decisions; do not force F2/F9 on every inventory view.

Keyboard users must reach search, filters, row actions, and confirmation without a mouse. Focus remains visible, and scanner input must not submit an adjustment or sale accidentally.

## Required states and copy

| State | Natural pharmacy copy/behavior |
|---|---|
| Loading | Keep filters/search visible and show `جارٍ تحميل الرصيد` without flashing empty data |
| Empty | `لا توجد أرصدة مسجلة` with scope context |
| Filtered empty | `لا توجد نتائج مطابقة للبحث` with `مسح البحث` |
| Error | `تعذر تحميل الرصيد` with `إعادة المحاولة` |
| Unauthorized/forbidden | Explain sign-in/permission without exposing database or status codes |
| Insufficient stock | `الرصيد المتاح لا يكفي الكمية المطلوبة` and show authoritative available quantity/unit |
| Unit unresolved | `وحدة الصنف غير محددة؛ لا يمكن تقفيل الحركة` with review path |
| Expiry unknown | `الصلاحية غير مسجلة` rather than guessing a date |
| Expired | `منتهي الصلاحية` only when backend date/policy confirms it |
| Conflict | `تغير الرصيد أثناء العملية` with reload/review; no silent retry |
| Migration mismatch | `الرصيد يحتاج مراجعة المطابقة` for authorized operators with source/reason details |

Use natural terms such as **الرصيد**, **المخزون**, **النواقص**, **الرواكد**, **تاريخ الصلاحية**, **رقم التشغيلة**, **جرد الصيدلية**, **تعديل الرصيد**, and **التحويل بين المخازن**. Do not show `float`, `NULL`, `GUID`, `PostgreSQL`, or raw status codes to pharmacy users.

## Responsive, RTL, accessibility

Desktop density is primary, but narrow viewports must preserve the primary action and prevent horizontal data loss. Use `BidiText` for codes, batch numbers, dates, and numeric values. Status must not rely on color alone. Permission-controlled buttons remain understandable when disabled/hidden, and error/retry focus is managed accessibly.
