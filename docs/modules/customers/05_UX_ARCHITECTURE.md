# Customers — UX Architecture

## Product language and direction

The future experience is desktop-first Arabic RTL for pharmacy staff. Use natural labels: `العملاء`, `إضافة عميل`, `بيانات العميل`, `مشتريات العميل`, `حساب العميل`, `المديونية`, and `الحد الائتماني` only when an approved backend contract supports them. Do not show `Id`, `null`, `database`, raw status codes, or unverified financial wording.

No pages are implemented by this assignment. This document defines information architecture and states for a future approved module using the existing shared design system.

## Information architecture

1. **دليل العملاء** — server-side search, approved filters, stable sorting, pagination, and permission-aware columns.
2. **بيانات العميل** — identity/contact, classification and area provenance, lifecycle, source mapping state, and safe actions.
3. **مشتريات العميل** — navigation to Sales history with date basis, walk-in/registered state, source/reconciliation state, and immutable snapshots.
4. **حساب العميل** — read-only CashFinancial summary only when the contract is approved; otherwise `الحساب غير متاح للمراجعة` or `لم يتم اعتماد بيانات الحساب`.
5. **مراجعة التكرار** — candidate comparison, evidence, survivor, reason, approval, and conflict state; no one-click merge.
6. **مراجعة الاستيراد** — source counts, mappings, sentinel rows, rejected/deferred references, and reconciliation evidence without exposing unnecessary personal data.

## Shared components and interaction rules

- Use `DataTable`, `FilterBar`, `SearchField`, `Pagination`, `EmptyState`, and `ErrorState` from `@/common/components` for the directory.
- Use `FormField`, `FormSection`, `FormActions`, `Input`, and `Combobox` for approved identity/classification fields; do not mirror the arbitrary legacy column order.
- Use `DetailDrawer` for quick read-only context when returning to a sale is important; use a dedicated page for high-risk edits and duplicate review.
- Wrap phone, source codes, IDs, dates, and mixed Latin/numeric values with `BidiText`/`dir="ltr"` as appropriate.
- Customer financial values are backend-provided and formatted through the shared money component; React never calculates balances or eligibility.

## Search, forms, and privacy

- Search is server-side, paginated, permission-gated, and debounced only where it reduces request churn.
- Search fields may use approved name/code/phone signals but must not reveal all contact data in result rows.
- Creation/edit forms use explicit labels and show duplicate candidates before save; no default fake customer or invented address.
- Mask or minimize phone/address display by role. Do not put customer details in URLs, browser logs, telemetry, or error messages.
- Mixed-direction values display safely; codes and phone numbers do not inherit confusing RTL punctuation order.

## Required states

- Loading: skeleton/table loading with preserved filter context.
- Empty: `لا توجد عملاء مسجلون` with `إضافة عميل` only when the user has permission.
- Filtered-empty: `لا توجد نتائج مطابقة للبحث` with `مسح البحث`.
- Error/retry: `تعذر تحميل البيانات` and `إعادة المحاولة`, without SQL or internal exception text.
- Unauthorized/forbidden: clear access message and safe navigation; never reveal whether a searched customer exists.
- Validation: field-level Arabic messages, duplicate warning, and preserved input.
- Conflict: stale-record message and reload/review action; never overwrite another edit silently.
- Financial unavailable/unreconciled: distinguish `الحساب غير متاح للمراجعة` from zero balance.
- Migration unresolved: show `يحتاج مراجعة الاستيراد` with source/reason to authorized operators only.
- Success: confirm saved identity or reviewed duplicate without implying account/credit approval.

## Accessibility and responsive behavior

Keyboard focus is visible, labels are associated with inputs, controls have usable hit areas, and duplicate/financial warnings are announced accessibly. Desktop tables remain usable at pharmacy workstations; smaller screens use stacked sections/drawers without hiding identity or safety warnings. Responsive behavior must preserve RTL reading order and keep destructive/merge actions visually and semantically separate.
