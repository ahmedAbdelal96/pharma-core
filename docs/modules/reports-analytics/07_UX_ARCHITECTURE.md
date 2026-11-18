# Reports UX Architecture

## Information architecture

Use a focused Reports area with pharmacy language:

- `التقارير` overview and saved authorized views;
- `المبيعات` and `المرتجعات`;
- `المشتريات` and `مرتجعات الشراء`;
- `المخزون`;
- `الصلاحية`;
- `النواقص` and `الرواكد` only after their definitions are approved;
- `نشاط الموظفين` within permission scope;
- `التسويات ومراجعة الترحيل` for evidence and exceptions.

Do not overload the home dashboard with financial KPIs that are currently blocked.

## Report screen contract

The filter bar must make the data meaning visible: date basis, from/to dates, store, status, source population, product/supplier/customer scope, and whether returns are included. The active basis should be shown in Arabic, for example `تاريخ الإدخال من المصدر` or `تاريخ الترحيل`—never as an unexplained generic “date”.

Use the shared design system: `DataTable`, `FilterBar`, `SearchField`, `Pagination`, `EmptyState`, `ErrorState`, `MoneyDisplay`, `PackQuantityDisplay`, `ExpiryBadge`, `BidiText`, `DetailDrawer`, and `ConfirmDialog` where needed. No raw table, direct fetch, or unformatted currency/quantity is acceptable.

## Required states

- loading with the selected scope retained;
- empty source population versus empty filtered result;
- error with retry and correlation ID;
- forbidden/partially redacted data;
- stale or delayed read model with last refreshed time;
- unreconciled/blocked metric with a clear reason, not a zero;
- conflict or export-in-progress state;
- responsive RTL layout, keyboard navigation, accessible table headers, and screen-reader labels.

## Dashboard principles

The first overview may show verified source counters and reconciliation exceptions. Each card must identify its source, as-of time, date basis, and status. A card labelled `المبيعات` cannot imply revenue if it is only a count of source headers. Trend charts require a verified date basis and stable grain; otherwise show a provenance warning or defer the visualization.

## Language and safety

Use natural Egyptian/Arab pharmacy terminology: أصناف، نواقص، رواكد، سعر الجمهور، سعر الشراء، علبة/شريط، تاريخ الصلاحية، رقم التشغيلة، تقفيل الوردية، شركات التوزيع. Do not translate unresolved business meanings into confident labels such as “صافي الربح” or “رصيد المورد” before approval.
