# Sales and POS UX Architecture

## Experience direction

Desktop-first Arabic RTL شاشة البيع for high-frequency pharmacy work. The cashier should complete repeated scan/search, line correction, payment review, and receipt actions with minimal unnecessary clicks while integrity states remain visible and understandable.

Use natural terms: شاشة البيع, الكاشير, صرف الفاتورة, تعليق الفاتورة, استرجاع الفاتورة, سعر البيع, سعر الجمهور, الرصيد, تاريخ الصلاحية, رقم التشغيلة, العميل, مرتجع مبيعات, وإعادة الطباعة.

## Information architecture

1. **شاشة البيع** — search/scanner, cart, line editor, customer context, totals, and primary action `صرف الفاتورة [F9]` only after the contract is approved.
2. **الفواتير** — server-paginated posted/history list with document date basis shown honestly, source/reconciliation state, cashier, customer/walk-in, and print/reprint action.
3. **تفاصيل الفاتورة** — immutable snapshots, stock/payment effect references, receipt preview, and audit timeline.
4. **مرتجع مبيعات** — original sale/line resolution, returnable quantity, reason, stock re-entry decision, refund status.
5. **مراجعة الاستيراد** — missing invoice/date metadata, sentinel customer, raw status/unit/payment fields, duplicate return pairs, and historical-unposted state.

## Checkout interaction

- Use shared `SearchField`, `BarcodeScanInput`, `Combobox`, `DataTable`, `FormField`, `MoneyDisplay`, `PackQuantityDisplay`, `ExpiryBadge`, `BatchDisplay`, `BidiText`, `Dialog`, and `ConfirmDialog` when implementation is approved. New Sales/POS flows use centered dialogs; the current frontend contract retires side drawers for new work.
- Scanner input uses a visible focused field and the existing keyboard-wedge contract; do not invent timing heuristics or native device dependencies.
- Product lookup supports approved barcode/code exact match, Arabic/English name search, and explicit multi-match selection. Ambiguous matches require the cashier to choose.
- Keep cart line, unit, availability, expiry/batch, price, and discount context visible without showing raw IDs or database jargon.
- Use keyboard focus order and visible focus; fixed F-key mappings remain a product decision even though `F9` is common pharmacy language.

## Safety and error states

Handle loading, empty, filtered-empty, error/retry, unauthorized, forbidden, validation, stale/concurrent edit, unsaved changes, payment uncertain, stock conflict, ambiguous product, unknown unit, expired/unavailable stock, duplicate request, and print failure.

Print failure copy must clarify that the sale was not repeated and can be reprinted from history. Do not show `GUID`, `null`, `PENDING`, `OUT_OF_STOCK`, or database terms to the cashier; use natural Arabic state copy.

## Printing

Sales owns receipt content and a template snapshot tied to the posted transaction. SystemSettings owns configured print capability. Posting commits first; `window.print()`/browser print runs after success. A cancelled/failed print does not reverse or duplicate the sale. Reprint uses the stored transaction snapshot and never creates a new sale.

## Responsive and accessibility behavior

Desktop is primary because the cart is dense and keyboard-oriented. At smaller widths, preserve product identity, amount, unit, price, and status; move secondary audit/evidence into a drawer or stack. Support keyboard-only operation, visible focus, sufficient contrast, clear labels, and bidirectional isolation for Latin drug names, barcodes, source numbers, and dates.
