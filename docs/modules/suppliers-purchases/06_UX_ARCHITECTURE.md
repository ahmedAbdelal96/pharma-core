# Suppliers and Purchases UX Architecture

## Experience direction

Desktop-first, Arabic RTL, keyboard-oriented pharmacy workflow for fast purchasing at a counter or receiving desk. The screens are design contracts only; no frontend pages are implemented in this assignment. Use natural language: الموردين, شركات التوزيع, فاتورة مشتريات, سعر الشراء, بونص, استلام البضاعة, تاريخ الصلاحية, مرتجع مشتريات.

## Information architecture

1. **الموردين** — searchable directory, active/inactive state, source-review badge when identity is unresolved.
2. **تفاصيل المورد** — contact information, أصناف مرتبطة, purchase history, returns, and a separate financial-reference area that never pretends to be a balance until approved.
3. **فواتير المشتريات** — server-paginated list with supplier, store, bill number, bill date, workflow state, posting state, and reconciliation state.
4. **فاتورة مشتريات** — header, line editor, totals review, source/evidence panel, and posting action.
5. **استلام البضاعة** — explicit accepted quantities, unit/evidence status, expiry/batch entry, and blocked lines.
6. **مرتجع مشتريات** — linked return when proven, legacy-unlinked return when not, returnable quantity, reason, and posting state.
7. **مراجعة الاستيراد** — quarantined rows, identity conflicts, arithmetic discrepancies, unknown units, orphan financial references, and reconciliation evidence.

## Purchase-entry interaction

- Keep supplier/store/document header visible while lines are edited.
- Fast product lookup by barcode/code/name through the approved Products contract; do not show an invented product if identity is ambiguous.
- Support keyboard-first line entry, scanner input, Enter-to-add, and clear focus order.
- Use `<DataTable>`, `<SearchField>`, `<Combobox>`, `<FormField>`, `<FormSection>`, `<FormActions>`, `<MoneyDisplay>`, `<BidiText>`, and relevant shared components when implementation is approved.
- Never render raw money/quantity strings or use an ad-hoc dropdown.
- Keep raw source quantity/unit evidence visually distinct from an approved normalized quantity.

## Safety states

Every data-driven view must cover loading, empty, filtered-empty, error/retry, unauthorized, forbidden, validation failure, stale/concurrent edit, and unsaved-changes states. Purchasing additionally needs:

- Duplicate فاتورة مشتريات warning with supplier/store/period context.
- Unknown unit or unresolved conversion blocking استلام البضاعة.
- Invalid or fractional quantity warning without coercion.
- Missing/ambiguous expiry or batch evidence.
- Supplier/company identity conflict.
- Posting conflict or retry result with no duplicate effect.
- Partial line acceptance clearly separated from rejected lines.
- Legacy historical/unlinked return badge and explanation.
- Financial reference unknown state; never display a guessed supplier balance.

## Numeric and direction rules

The backend supplies authoritative money, quantity, date, totals, and posting status. The frontend does not perform authoritative arithmetic in JavaScript. Wrap Latin drug names, barcodes, source IDs, bill numbers, dates, and numeric values in `BidiText`/`dir=ltr` as appropriate. Use `MoneyDisplay`, `PackQuantityDisplay`, `ExpiryBadge`, and `BatchDisplay` only after the corresponding backend semantics are approved.

## Permission and audit UX

Hide or disable posting/return/override actions based on server authorization, but also handle a server `403` if permissions changed while the screen was open. Show actor, timestamp, source ID, reason, and posting/reconciliation status in a review drawer. Do not expose password or private supplier data beyond the approved contract.

## Responsive behavior

Desktop is primary because purchase entry is dense and keyboard-heavy. At narrower widths, preserve line identity and totals; move secondary evidence into a drawer or stacked sections rather than horizontally truncating product names, source IDs, or amounts. Scanner and keyboard operations must remain usable without relying on hover.
