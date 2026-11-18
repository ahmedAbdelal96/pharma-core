# CashFinancial — UX and Navigation Architecture

## UX direction

Desktop-first, Arabic RTL, keyboard-friendly for pharmacy operators, and conservative with financial meaning. The interface must distinguish `مؤكد`, `معلق`, `تاريخي`, `غير متطابق`, and `غير معروف` instead of presenting a guessed balance as حقيقة.

## Minimum proposed navigation

| Navigation item | Initial status | User goal |
|---|---|---|
| `الحركة المالية` | Proposed initial | Review classified effects and source references |
| `المدفوعات` | Proposed initial | Confirm approved payment intents and view status |
| `تحصيلات العملاء` | Proposed after balance rules | Record approved customer collection |
| `مدفوعات الموردين` | Proposed after payable rules | Record approved supplier payment |
| `المرتجعات والاستردادات` | Proposed initial with Sales/Purchases contract | Review and approve financial reversal |
| `التسويات` | Proposed initial for authorized users | Review residuals and manual adjustments |
| `أرصدة العملاء` / `أرصدة الموردين` | Read-only/reconciled view | Show basis and as-of date, never an editable duplicate |
| `تقفيل الوردية` | Deferred/optional | Count a drawer only if owner approves sessions |
| `الحسابات المالية` | Deferred | Use only if chart/accounting scope is approved |
| `مراجعة ترحيل البيانات القديمة` | Migration-only | Classify and reconcile source evidence |

## Screen contract

Every proposed screen must document goal, actor, permission, source contract, server-side filters/pagination, lifecycle state, loading/empty/filtered-empty/error/forbidden/conflict states, confirmation safety, audit evidence, and reconciliation status. Long histories use a server-side `DataTable`/filter bar; money uses the shared `MoneyDisplay`; codes/IDs/dates use `BidiText` or equivalent direction isolation. No raw HTML table, direct `fetch`, or frontend financial calculation.

## Critical states and copy

- No activity: `لا توجد حركة مالية في الفترة المحددة`.
- No filtered result: `لا توجد نتائج مطابقة للفلاتر`.
- Unreconciled source: `السجل التاريخي غير متطابق — لا يمكن استخدامه كرصيد مؤكد`.
- Pending confirmation: `في انتظار تأكيد الدفع`.
- Conflict/duplicate: `تم العثور على عملية مرتبطة بالفعل — لم يتم تسجيلها مرة أخرى`.
- Permission: `ليس لديك صلاحية تنفيذ هذه العملية`.
- Failure: `تعذر تحميل البيانات` / `إعادة المحاولة`.

The labels remain subject to product-owner approval, but must follow natural Egyptian pharmacy terminology and must not expose `gf_id`, raw type codes, PostgreSQL, or internal error names to cashiers.

## Accessibility and privacy

Visible focus, keyboard navigation, clear labels, adequate contrast, confirmation for irreversible-looking actions, and RTL-safe mixed Arabic/Latin/number rendering are mandatory. Customer/supplier financial details are permission-scoped; logs and exports are minimized and redacted. A financial UI cannot hide an uncertainty or turn a failed reconciliation into a green success state.
