# Products and Catalog UX Architecture

| Field | Value |
|---|---|
| Status | PROPOSED — READY FOR OWNER REVIEW |
| Audience | Pharmacy administrator, pharmacist, purchaser, inventory staff, and cashier |
| Design authority | PharmaCore frontend architecture, Arabic/RTL pharmacy reference, [product requirements](02_PRODUCT_REQUIREMENTS_AND_WORKFLOWS.md) |
| Implementation status | No routes, pages, components, or frontend data calls are being created |

## UX principles

The future experience is desktop-first because staff work with dense catalog data and keyboard/scanner input. It remains Arabic RTL, with `bdi`/`dir="ltr"` isolation for Latin medicine names, codes, barcodes, dates, and numbers. User-facing copy uses natural pharmacy language: **الأصناف**, **اسم الصنف**, **المادة الفعالة**, **الشكل الدوائي**, **الباركود**, **سعر الجمهور**, **سعر الشراء**, **علبة**, **شريط**, **العبوة**, **الرصيد**, and **شركات التوزيع**.

The UI presents evidence and backend decisions; it does not calculate authoritative stock, prices, discounts, expiry, or permissions.

## Screen architecture (future)

### Catalog list

Route-owned page with:

- a prominent search field: `ابحث باسم الصنف، المادة الفعالة، أو الباركود...`;
- filter bar for approved lifecycle/classification/company/supplier fields only;
- server-side pagination and stable sorting;
- a dense `DataTable` showing name, code/barcode state, approved shape/unit, lifecycle evidence, and action menu;
- explicit filtered-empty and global-empty states;
- permission-aware `إضافة صنف جديد` action;
- keyboard focus order that supports repeated search and row opening.

No raw HTML table or ad-hoc dropdown is permitted. The design uses shared `DataTable`, `FilterBar`, `SearchField`, `Pagination`, `EmptyState`, `ErrorState`, `BidiText`, and `ConfirmDialog` primitives when implementation is approved.

### Product detail

Use a dedicated page or detail drawer based on field count and editing risk. The header shows Arabic/English name and source identity. Sections separate:

1. identity and names;
2. codes and barcode candidates;
3. الشكل الدوائي/classification references when verified;
4. units and packaging evidence;
5. شركات التوزيع and supplier associations;
6. catalog price inputs with explicit `سعر الجمهور`/`سعر الشراء` labels and source/effective-state context;
7. read-only الرصيد summary from Inventory;
8. history and reconciliation links.

### Product form

Use `FormSection`, `FormField`, `Input`, `Combobox`, `FormActions`, and `BidiText`. Fields are grouped by meaning, not by legacy column order. The form displays duplicate warnings before save, preserves entered values on validation failure, and distinguishes “unknown from legacy” from “empty by user choice.”

## Barcode and keyboard behavior

Barcode entry is a focused text input, not a numeric-only field. It accepts scanner or manual text according to the approved catalog contract, trims only where the contract permits, and never discards leading zeros. A scan resolves through the backend; it does not run a client-side product lookup table.

The existing shared `BarcodeScanInput` behavior (focus support, Enter submission, trim/nonblank guard, clear after submit) is a reusable baseline, not proof that Products must use a fixed function key or a scanner timing heuristic. Any F-key shortcut must be approved for the product task and documented with focus/assistive-technology behavior.

## Duplicate and conflict interaction

If the backend returns ambiguous matches, show a blocking conflict state titled `الباركود مرتبط بأكثر من صنف` with a clear list of candidates and actions `فتح الصنف`, `اختيار`, or `إلغاء`. Do not show a success state or select the first candidate. Name similarity warnings use `راجع تشابه الأصناف` and never claim a duplicate without approved evidence.

## Required states

| State | User-facing behavior |
|---|---|
| Loading | Preserve search context and show a compact loading state; do not flash an empty table |
| Empty catalog | `لا توجد أصناف مسجلة` with `إضافة صنف جديد` only when permitted |
| Filtered empty | `لا توجد نتائج مطابقة للبحث` with `مسح البحث` |
| Error/retry | `تعذر تحميل البيانات` with `إعادة المحاولة`; do not leak database or API jargon |
| Unauthorized | Explain that تسجيل الدخول is required without exposing implementation details |
| Forbidden | Explain that the user does not have permission; do not hide the route as if it does not exist |
| Validation | Point to the exact field and retain input; never default uncertain unit or price values |
| Conflict | Block ambiguous identifier selection and present explicit candidates |
| Stale/concurrency | Explain that the record changed and offer reload/review, not silent overwrite |
| Migration evidence | Show raw source ID/status and mapping/reject state to authorized operators only |

## Accessibility and productivity

Use visible focus, labels tied to controls, keyboard traversal, adequate contrast, large click targets, and non-color-only status indicators. Keep the search field and barcode input reachable without a mouse. Preserve Arabic reading order while isolating product codes and numbers. Do not rely on hover-only details or hidden technical identifiers.

## Cross-module display boundary

Products may display a read-only Inventory summary such as `الرصيد المتاح` only when Inventory supplies the value and freshness/context. It may link to purchase/sale history only through approved read contracts. It must not render a mutable product field as the current transaction price or calculate stock from product data.
