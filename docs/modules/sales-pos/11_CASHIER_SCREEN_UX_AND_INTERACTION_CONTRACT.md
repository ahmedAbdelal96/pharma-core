# Cashier Screen UX and Interaction Contract

Status: `IMPLEMENTED FRONTEND CONTRACT — OWNER APPROVAL STILL REQUIRED FOR OPEN D-026–D-035 POLICY DECISIONS`

The cashier workspace is implemented under `frontend/src/modules/sales/`. The live route is `/sales`; invoice history/detail, returns, and customer lookup are bounded routes/dialogs. Physical scanner/printer delivery is not claimed unless the real Chromium command is reported as passed.

This is the design contract for a desktop-first Arabic RTL `شاشة البيع`. It is intentionally written against the existing PharmaCore React design system and the verified backend boundaries. It does not create routes, components, or business rules in this task.

## 1. Operator goal

The الكاشير must be able to scan or find an صنف, choose an approved `علبة/شريط/قرص` unit, see the real stock/expiry decision, correct the cart, review the total, complete an approved payment flow, and receive an unambiguous posted/failed/pending result with no duplicate effect.

The screen must optimize repeated work without hiding safety boundaries. A fast shortcut may reduce clicks; it may not bypass product ambiguity, permission, unit, batch/expiry, stock, payment, or concurrency validation.

User-facing language is Egyptian pharmacy language:

- `شاشة البيع`, `الكاشير`, `إضافة صنف`, `سعر الجمهور`, `سعر البيع`, `الكمية`, `علبة`, `شريط`, `قرص`, `التشغيلة`, `الصلاحية`, `العميل`, `صرف الفاتورة`, `تعليق الفاتورة`, `مرتجع مبيعات`, `طباعة الفاتورة`, `إعادة الطباعة`.
- Do not show `GUID`, raw database IDs, `NULL`, `PENDING`, `OUT_OF_STOCK`, or internal exception names to the cashier.
- Latin names, barcodes, source numbers, dates, and amounts must use `BidiText`/direction isolation.

## 2. Information architecture

The proposed module owns these screens; they are not implemented yet:

| Screen | Route proposal | Why it is a page | Primary content |
|---|---|---|---|
| شاشة البيع | `/sales` | High-frequency workspace with a persistent cart | Scanner/search, cart, customer, totals, payment state, post result |
| الفواتير | `/sales/invoices` | Server-paginated historical collection | Date basis, invoice status, cashier, customer/walk-in, posting/print state |
| تفاصيل الفاتورة | `/sales/invoices/:id` | Rich immutable record and effect timeline | Line snapshots, Inventory/CashFinancial references, receipt snapshot, audit |
| مرتجع مبيعات | `/sales/returns` | Separate controlled workflow | Original sale/line lookup, returnable amount, disposition, refund state |

Simple product selection, unit choice, discount authorization, customer choice, payment confirmation, conflict review, and print preview use centered `Dialog` overlays. The current frontend architecture retires side drawers for these flows; do not use `DetailDrawer` for a new Sales/POS contract.

## 3. Desktop screen layout

```text
┌─────────────────────────────────────────────────────────────────────────────┐
│ TopBar: pharmacy/store context · session/status · user/profile               │
├─────────────────────────────────────────────────────────────────────────────┤
│ [F2 امسح الباركود أو اكتب الكود] [بحث بالاسم] [العميل: نقدي/اختيار عميل]   │
├───────────────────────────────────────┬─────────────────────────────────────┤
│ سلة البيع                              │ الصنف المحدد / تعديل السطر          │
│ DataTable:                             │ الاسم التجاري / الشكل الدوائي       │
│ الصنف | الوحدة | الكمية | السعر | خصم │ اختيار الوحدة | التشغيلة/الصلاحية    │
│ | الإجمالي | الحالة | حذف             │ الرصيد المتاح | تعديل الكمية/السعر  │
│                                       │                                     │
│                                       ├─────────────────────────────────────┤
│                                       │ الإجماليات والدفع                     │
│                                       │ الإجمالي · الخصم المسموح · المستحق   │
│                                       │ وسيلة الدفع المعتمدة · المدفوع       │
│                                       │ الباقي · [صرف الفاتورة F9]           │
└───────────────────────────────────────┴─────────────────────────────────────┘
```

### Permanently visible

- Barcode/scanner input, with `F2` focus shortcut as the recommended default.
- Manual product search trigger and current search text/result state.
- Cart rows with product identity, selected unit, quantity, captured price, line total, and a short safety status.
- Customer/walk-in context.
- Store/session/cashier context supplied by the approved identity/operations contract.
- Document total and the primary action state.
- Network/posting result banner after every mutation.

### Dialog-only or secondary content

- Ambiguous barcode candidates and deliberate product selection.
- Full product details, all available stock identities, batch/expiry choices, and source evidence.
- Authorized discount reason/approval.
- Registered customer search/create; walk-in remains the default only when the approved policy allows it.
- Payment confirmation, split-tender details, credit eligibility, or refund authorization.
- Receipt preview and print confirmation.
- Concurrency conflict, uncertain posting/payment, and retry/reconciliation details.

## 4. Product resolution behavior

### Scanner

1. The scanner field is rendered with the existing `BarcodeScanInput`; it remains available after every successful scan, error, cancellation, and line edit.
2. A keyboard-wedge scanner submits on `Enter`. Do not add timing heuristics or native-device assumptions.
3. The input is cleared only after the request is accepted by the UI state machine; a failed request preserves the code in the error context and refocuses the field.
4. A unique approved identifier resolves directly to one product/unit candidate.
5. `NO_MATCH` shows `الصنف غير موجود بالكود ده` and keeps focus for the next scan.
6. `AMBIGUOUS_MATCHES` opens a centered selection dialog. The first candidate is never selected automatically.
7. A code can resolve to a product but still require unit selection. No unit is silently guessed from a raw legacy integer.

### Manual search

- Use `SearchField`/`Combobox` with the shared async debounce and stale-response cancellation behavior.
- Search Arabic/English commercial name and approved identifier candidates through a typed module service; do not fetch from a component.
- Keep the last query and selected result visible while the cashier edits the line.
- Show `لا توجد أصناف مطابقة` for a filtered-empty result and `تعذر تحميل الأصناف — إعادة المحاولة` for an API failure.
- For thousands of products, use server pagination/limit and an explicit search term; never load the whole catalog into the browser.

## 5. Cart and line editing

### Adding and merging lines

- A repeated scan of the same product/unit may merge into the existing line only when product identity, selected unit, packaging definition/version, price basis, discount state, store, and batch/expiry identity are equal.
- If any of those differ, add a separate line and explain why.
- Do not merge two ambiguous identifiers or two different batches merely because the display name matches.
- The backend owns the final line identity and duplicate/idempotency behavior.

### Editing a line

- The selected line editor uses `FormField`, controlled decimal text input, `Combobox` for approved units, and the existing pharmacy display components.
- Quantity remains a decimal string in form state. React must not call `Number()`, `parseFloat`, or `toFixed()` for authoritative stock/money values.
- Unit changes cause a server-backed revalidation of the selected packaging version, stock identity, price basis, and line total.
- Price override is hidden/disabled unless the backend returns the exact permission and permitted scope. The cashier never edits the catalog price.
- Delete/cancel line uses a focused confirmation only when the line has a nontrivial override/discount; ordinary draft removal can be immediate with undo only if that interaction is approved.

### Stock, batch, and expiry display

- Show the latest Inventory decision, not a cached promise: `الرصيد متاح`, `الرصيد غير مُثبت`, `التشغيلة غير محددة`, `الصلاحية غير معروفة`, `منتهي الصلاحية`, or `الكمية غير كافية`.
- When one product has multiple stock identities, open a deliberate batch/expiry dialog. Each option shows store, unit, exact quantity, `رقم التشغيلة` if verified, and `تاريخ الصلاحية` if verified.
- FEFO is not silently applied. If an owner-approved policy later selects FEFO, the selected identity and reason must still be visible and auditable.
- Unknown or expired inventory never becomes sellable just because a quantity exists.

## 6. Keyboard and scanner contract

The following is the recommended default map; the actual key assignment remains an owner decision until the module is approved:

| Key/action | Result | Focus rule |
|---|---|---|
| `F2` | Focus/select scanner field | Select existing text |
| Scanner `Enter` | Resolve/add product | Return to scanner after success or handled error |
| `/` or explicit search button | Open product search dialog | Search input focused |
| `ArrowUp/ArrowDown` | Move through current dialog/list | Preserve visible focus |
| `Enter` | Select highlighted option or activate focused action | Never submit a hidden action |
| `Escape` | Close current dialog or cancel line edit | Return focus to the opener |
| `F9` | Open final review/post dialog | Block if cart validation is incomplete |
| `Ctrl+Enter` | Optional approved submit alternative | Must not bypass final review |

Focus must be restored after a modal closes. A scanner arriving while a product dialog is open must not mutate the hidden cart; the dialog either handles the code deliberately or the operator closes it first.

## 7. Customer context

- Default display is `عميل نقدي`/`WalkIn` only after Customers and CashFinancial approve that representation.
- The raw legacy `customer_id=0` is historical evidence, never a new Customer row.
- Selecting a registered customer is required only for an approved credit, contract, insurance, delivery, or customer-history workflow.
- Customer search must be permissioned and privacy-minimized. Avoid exposing phone/address fields in the main cart.
- A customer selected for a draft must be revalidated at posting; a stale customer/credit decision blocks the post with an actionable conflict.

## 8. Totals, discount, and payment area

- The cart displays `سعر الجمهور`/`سعر البيع`, line total, authorized discount state, and document total using `MoneyDisplay` and backend-provided decimal strings.
- React may display values; it does not calculate authoritative totals, discount precedence, tax, change, credit, or financial effect.
- `صرف الفاتورة [F9]` is disabled until line, unit, stock/batch/expiry, customer, permission, and payment prerequisites are satisfied by the current backend state.
- Payment intent and confirmation are separate states. A spinner or browser navigation is never a payment confirmation.
- No successful payment, card, split, credit, or drawer effect is shown until CashFinancial returns the typed outcome.

## 9. Result, error, and recovery states

| Technical state | Cashier-facing message | Allowed action |
|---|---|---|
| `Posted` | `الفاتورة اتصرفت بنجاح` | View/print/reprint receipt |
| `ValidationFailed` | `راجع بيانات الصنف أو الكمية` | Focus first invalid line |
| `AmbiguousProduct` | `اختار الصنف المقصود` | Select a candidate explicitly |
| `StockConflict` | `الرصيد اتغير — راجع التشغيلة والكمية` | Reload selected stock and review |
| `PaymentUncertain` | `نتيجة الدفع غير مؤكدة — ما تعيدش الدفع قبل المراجعة` | Reconcile/retry through approved CashFinancial flow |
| `PostingFailed` | `الفاتورة ما اتصرفت — مفيش خصم مؤكد من الرصيد` | Retry the same idempotency key or escalate |
| `PostedPrintFailed` | `الفاتورة اتصرفت، والطباعة لم تكتمل` | Reprint from invoice history |
| `Forbidden` | `مش مسموح لك بالعملية دي` | No client-side bypass; supervisor workflow if approved |
| `Conflict` | `البيانات اتعدلت من مستخدم تاني` | Reload/review, never overwrite silently |
| network loss | `الاتصال انقطع — راجع نتيجة الفاتورة قبل أي محاولة جديدة` | Query operation status using the same idempotency key |

After a browser refresh or double-click, the UI queries the operation state and never creates a new key automatically. A print retry can only request the stored receipt snapshot.

## 10. Responsive, accessibility, and performance targets

Desktop is the operational baseline. At smaller widths:

- Keep scanner/search, selected product identity, unit, quantity, price, line status, and primary action visible.
- Move only secondary evidence and audit details into a centered dialog or a responsive stacked section; do not hide a blocking safety state.
- Keep RTL layout and isolate Latin/number values with `BidiText`.
- Use semantic labels, keyboard focus, visible focus rings, `aria-live` for scan/post results, and high-contrast surfaces from the existing design system.
- Tables use `DataTable`; no raw HTML table or ad-hoc dropdown is introduced.

These are proposed acceptance targets, not measured production results:

| Target | Proposed threshold |
|---|---:|
| Scanner Enter → visible accepted/rejected feedback | p95 ≤ 150 ms when API is healthy |
| Search request after debounce | 300 ms debounce; p95 API ≤ 500 ms on the agreed local dataset |
| Cart interaction feedback | ≤ 100 ms for local focus/edit state |
| Large cart rendering | 100 lines remains usable without blocking the scanner |
| API posting transaction | Measured separately; no UX target may override transaction integrity |

The acceptance plan must report measured values separately from these design targets.
