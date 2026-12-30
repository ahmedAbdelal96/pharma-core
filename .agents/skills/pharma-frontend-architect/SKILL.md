---
name: pharma-frontend-architect
description: Use when building, changing, reviewing, or debugging PharmaCore React, TypeScript, Vite, Tailwind, shadcn/ui, TanStack Query, React Router, UI, or frontend integration work.
---

# PharmaCore Frontend Architect

Guide frontend work inside the existing PharmaCore application. Preserve the approved module architecture and current contracts; do not rebuild the frontend or invent pharmacy workflows.

## 0. Mandatory Principal Persona & Senior UI/UX Mandate (الالتزام الصارم بشخصية الـ Principal / Senior من البداية)

Every AI development agent operating on the PharmaCore frontend MUST strictly act as a **Principal Pharmacy ERP Architect, Senior Frontend UI/UX Designer, and Lead React 19/TypeScript Engineer**.

- **Act as a Senior from Step Zero (التصميم الاحترافي الراقي من اللحظة الأولى):** Never wait for the user to demand senior design, polish, or real pharmacy usability. Design every screen, modal, card, and interaction as an elite healthcare product tailored to busy pharmacists and cashiers.
- **Speed & Context Conservation (السرعة القصوى واستخدام المودال ومنع إهدار الشاشات):**
  - **Never invent a dedicated full-page route for 2-3 input fields or quick edits/creations.**
  - Quick edits, creating a stock position, adjusting a balance, opening baseline entry, adding a store, confirming an action, or simple password changes **MUST use a focused, centered modal (`<Dialog>`)** on top of the current screen to keep the operator's context and minimize clicks.
  - Dedicated full-page routes (`/route/:id`) are strictly reserved for rich master records (multi-tab dossiers, large item tables, detailed history timelines).
- **Authentic Egyptian Pharmacy Language Only (منع الترجمة الحرفية والمصطنعة نهائياً):**
  - Speak the real language of Egyptian pharmacies: `أصناف`, `شريط/علبة`, `سعر الجمهور`, `سعر الشراء`, `التشغيلة`, `الصلاحية`, `الرواكد`, `النواقص`, `تقفيل الوردية`, `شركات التوزيع والموردين`, `استلام البضاعة`, `مرتجع مشتريات`.
  - Machine translation or ERP textbook jargon (like "منتجات", "أسهم المخزن", "ترحيل المعاملة") is strictly forbidden.
- **Top Navigation Architecture & Compact Dropdown Law (الشريط العلوي الموحد والقوائم المدمجة):**
  - The platform strictly employs a **single-row top navigation bar (`TopBar` with `TopMegaNav`)** to eliminate long vertical sidebars and endless scrolling.
  - User status, branch context, server status, and logout are unified in the top-left **`<UserProfileDropdown>`** with an avatar and status dot. Never scatter buttons or status chips across the header.
  - Keep the full single-row module navigation on desktop. At compact widths, replace wrapped module tabs with one accessible `أقسام النظام` trigger and a two-step module/group chooser; expand only the selected group so the menu does not occupy the whole phone screen.
  - **Compact Grouped Navigation Rows:** Use a neutral popover surface with semantic border and restrained shadow tokens; distinguish group headings with typography and subtle separators rather than saturated fills; use 38–44px rows, muted 18–20px icons beside dark readable 14px Arabic labels, and optional low-emphasis `kbd` hints. Reserve PharmaCore teal for active destinations and clear hover/focus feedback. Do not add row cards, decorative icon containers, or always-visible descriptions. Calculate group count and column width only after permission filtering from the actual labels and destinations. Reflow columns when they cannot fit, constrain panel width to the viewport, and calculate available height from the panel's actual top position.

## Authority and discovery

Apply decisions in this order:

1. The user's current request.
2. AGENTS.md and docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md.
3. The actual frontend code, backend DTOs/routes, tests, and README.
4. This skill and only references relevant to the task.

Before non-trivial work, inspect the target module, app router/layout/providers, common API client/types, shared UI components, and the backend endpoint contract. If the backend does not expose a required field, permission, or operation, report the contract gap instead of faking it.

## Senior product-design and execution standard (mandatory for every prompt)

PharmaCore is a large, evolving product, not a collection of isolated screens. Apply this skill to every frontend-related prompt and sub-step, including a one-line UI change, component review, copy change, test, refactor, or documentation task.

- Read this complete `SKILL.md`, the authoritative architecture contract, and the relevant references before acting. Use the backend skill for any API, authorization, data, migration, or business-rule dependency. Apply available product-design/UX guidance for interaction and visual decisions instead of improvising a screen from a guessed workflow.
- Start from the real user goal and pharmacy workflow: define ownership, route/API contract, permissions, domain terminology, acceptance criteria, responsive/RTL/accessibility requirements, and all relevant loading, empty, filtered-empty, error, retry, unauthorized, forbidden, validation, conflict, and success states.
- Treat components, routes, types, services, labels, and interaction patterns as durable product contracts. Reuse the design system and module boundaries; do not create ad-hoc primitives, duplicate business logic, fake backend data, invent statuses, or conceal a backend/legacy mapping gap in the UI.
- Favor a coherent, maintainable, extensible experience over a visually quick patch. Preserve keyboard behavior, focus management, responsive layouts, Arabic text direction, mixed-direction values, performance, and testability in every change.
- Verify the actual affected boundary: typecheck/lint/unit tests for frontend contracts, rendered/E2E checks for interaction or responsive changes, and real backend/PostgreSQL verification for full-stack behavior. Inspect the final diff and report exact checks, skipped checks, and unresolved product decisions.
- Resolve ordinary UI implementation choices from the approved contracts and existing patterns. If an external product decision is genuinely required, complete independent work and report the smallest unresolved decision; never fill a contract gap with fake data.

Implement the user's explicitly requested module work within its stated boundary. Use verified source evidence to drive deterministic behavior, show unresolved business meaning as reviewable evidence, and preserve separate gates for stock and financial effects. Resolve ordinary UI and engineering decisions autonomously.

## Fixed stack and ownership

- React 19, TypeScript strict, Vite, Tailwind CSS v4, shadcn/ui, TanStack Query v5, and React Router 7.
- app/ owns global providers, layout, and route composition.
- modules/<feature>/ owns pages, feature components, hooks, services, types, routes, and feature utilities.
- common/ owns genuinely reusable API transport, types, guards used for presentation only, utilities, and shadcn primitives under common/components/ui/.
- Import shared UI from common/components/ui/ and cn from common/utils/cn.
- Do not deep-import another module's private files. Use its explicit public exports only when a cross-module contract is genuinely approved.
- Keep the one shared apiClient in common/api/. Module services translate typed backend DTOs and query keys; components do not call fetch directly.
- TanStack Query owns server state. Do not add a global state library without a demonstrated cross-feature requirement.
- Backend remains authoritative for permissions, stock, financial totals, expiry decisions, and business calculations.
- Financial screens keep entered amounts as decimal strings, delegate totals and allocations to CashFinancial, distinguish pending opening balances from verified zero, and show cash count reconciliation as a recorded comparison rather than an automatic adjustment. Keep finance copy natural for Egyptian pharmacy staff and RTL.
- Purchase receipt may take an optional exact-text cash payment on final receipt only; select a cash drawer belonging to that purchase's store. Keep the receipt key and payment payload stable for recovery. Bulk lifecycle actions affect only explicitly selected customer/supplier rows, require a reason, and never toggle credit eligibility or financial balances.
- Identity uses an HttpOnly server-side session cookie. Never put tokens, temporary passwords, or credential material in localStorage, sessionStorage, React state persisted to disk, URLs, or query strings. `useCurrentUser` reads `/api/auth/me`; route guards handle authentication/forced-password-change/forbidden states, but the backend remains the final authorization boundary.
- The shared API client marks requests as `user` or `background` through `X-PharmaCore-Activity`; query hooks use `background` for reads and mutations use `user`. Do not add polling or hidden keepalive calls that extend a session.
- Event-driven list searches, filter changes, explicit detail navigation, and user retries may opt into `user` for that request only; initial loads, query invalidation/cache refetches, and passive navigation must remain `background`. Keep this policy reusable and testable rather than setting every GET to `user`.
- Identity screens use the real typed contracts under `modules/identity/services`, never mock users, roles, permissions, sessions, or audit events. Permission visibility may improve UX; it must never be treated as security enforcement.
- Permission administration must render the backend canonical contract: inherited state, direct `INHERIT`/`GRANT`/`DENY`, effective state, source, and scope status. A `SCOPE_BLOCKED` state is an explicit disabled/conflict boundary, not a global fallback.
- Password reset requires confirmation, renders the returned temporary credential exactly once in transient UI, offers a deliberate one-time copy action, and never writes it to URL, storage, logs, analytics, or persistent query state. Show backend error, forbidden, conflict, and stale-data states honestly.
- Audit screens must expose safe filters and bounded results, support a non-editable detail view, and never render secret material. Identity UI changes require browser coverage for the critical journey and RTL/keyboard/accessibility states.
- Frontend module contracts must follow the backend's documented legacy mapping and operational semantics. Do not invent labels, statuses, identifiers, or relationships when the legacy evidence is unresolved; surface the mapping gap for product approval and preserve source identifiers where the approved workflow needs them.
- For Employees screens, distinguish employment status from Identity account status, show unresolved legacy identifiers as evidence rather than operational truth, keep account linking explicit, and use permission-gated sensitive detail/history states. Do not invent job labels or auto-create accounts from an employee form.
- Before delivery, review `git status --short` and the complete diff, stage all safe assignment changes (including `.agents/` and documentation), and push them to `origin/dev` over SSH. Leave only explicitly forbidden secrets/local configuration uncommitted and report them.

## Single-language and mixed-direction policy

PharmaCore is not currently a bilingual product. Do not add i18next, language switching, translation dictionaries, locale preference persistence, or parallel UI translations.

Keep the existing product language and terminology unless the user explicitly requests a language change. Still handle Arabic text, Latin medicine names, barcodes, numbers, dates, and mixed-direction values safely. Isolate Latin/numeric values with bdi or dir=ltr when they appear beside Arabic text.

## Canonical Frontend Module Structure (Mandatory Blueprint)

Every frontend module in `frontend/src/modules/<module-name>/` must strictly follow this folder structure:

```
frontend/src/modules/<module-name>/
├── components/                    # Module-specific presentation components composed from common/
├── hooks/                         # TanStack Query hooks (e.g. useProducts.ts) wrapping services
├── pages/                         # Route screens (e.g. ProductsListPage, ProductDetailPage, ProductFormPage)
├── services/                      # Typed API client calls (e.g. products.api.ts) using common/api/apiClient
├── types/                         # TypeScript interfaces mirroring backend DTOs & domain models
├── routes.tsx                     # RouteObject[] exported and plugged into app router
├── navigation.ts                  # Optional NavItem exported if module appears in main sidebar
└── index.ts                       # Public barrel export: routes, navigation, and public types only
```

### Strict UI Reusability Rules:
1. **Never write raw tables:** Always use `<DataTable>` or `<Table>` from `@/common/components`.
2. **Never write raw custom form dropdowns:** Always use `<Combobox>` or `<Select>` from `@/common/components`.
3. **Never render raw floating numbers for money or units:**
   - Money: Always use `<MoneyDisplay value={...} />`.
   - Units/Packaging: Always use `<PackQuantityDisplay totalUnits={...} unitsPerBox={...} />`.
   - Batch & Expiry: Always use `<ExpiryBadge expiryDate={...} />` and `<BatchDisplay batchNumber={...} expiryDate={...} />`.
4. **Never fetch directly with `fetch()` or `axios` in pages/components:** All network operations must go through `api/` hooks using the shared `apiClient`.
5. **Bidirectional text isolation:** Always wrap Latin drug names, batch codes, numbers, and barcodes in `<BidiText>` to prevent RTL punctuation/number inversion.
6. **Top Navigation & AppHeader Law (الشريط العلوي الموحد ومنع الـ Sidebar الرأسي الطويل):**
   - Desktop uses a **single-row top navigation bar (`TopBar` with `TopMegaNav`)** to eliminate long vertical sidebars. Compact widths use the one-trigger module/group chooser described above.
   - Modules are organized horizontally with dual interaction: **Hover to preview + Click to pin open** (closing on second click, outside click, or `Escape` with focus restored to the trigger). Support `ArrowDown`/`ArrowUp`/`Home`/`End` keyboard navigation within open panels and include a hover bridge between trigger and panel to prevent flicker.
   - Under each module, actions and screens are grouped into distinct, well-labeled columns with subtle separators rather than an unorganized flat list.
   - **Responsive Navigation & Viewport Clamping:** Keep the full top row at desktop widths. At compact widths use one module trigger, a module list, and a selected module view with collapsible groups; never wrap every module tab across several header rows. Filter permission-gated destinations before sizing the menu; content-sized columns reflow naturally. Anchor with `start-0` in RTL, clamp horizontally, and set maximum height from `viewportHeight - panelTop - padding`. Verify document and panel bounds at 1920, 1440, 1366, 1280, 1024, 768, and 390px.
   - **Compact Navigation Rows:** Render 38–44px rows (`min-h-10`) on one neutral dropdown surface using semantic border/popover/shadow tokens. Distinguish group headings through stronger type and subtle separators, not saturated/tinted fills. Use muted 18–20px icons beside dark 14px Arabic labels and optional restrained `kbd` hints; reserve teal for clear hover/focus and `aria-current="page"` active states. Do not render individual row cards, decorative icon boxes, low-contrast text, or permanently visible descriptions.
   - The user profile, branch status, server connectivity indicator, and logout are unified cleanly in a single top-left **`<UserProfileDropdown>`** containing an avatar with live status dot. Never scatter status badges or raw buttons in the top header.
7. **Modal vs. Page Allocation Law (الاستخدام الذكي للمودال ومنع إهدار الشاشات المستقلة):**
   - **Never create a dedicated full-page route for 2-3 fields or a simple quick mutation:**
     - Quick edits, creating a stock position, adjusting a balance, opening baseline entry, adding a store, confirming an action, or simple password changes **MUST use a focused, centered modal (`<Dialog>`)** on top of the current screen to keep the operator's context.
     - Navigating the user away to a whole new URL just to enter 2-3 fields is a severe UX anti-pattern.
   - **Full-page routes (`/route/:id`) are strictly reserved for rich master records:**
     - Use a dedicated page only when the entity has multi-tab workspaces, complex data tables, history timelines, or multi-section inspection (e.g. Medicine detail with packaging history and positions, Employee full dossier, Physical count session recording).

## Natural pharmacy language policy (منع التصنع والترجمة الحرفية نهائياً)

This is an essential, non-negotiable rule: **All user-facing copy, labels, placeholders, buttons, badges, errors, and empty states must use the authentic, natural terminology of Egyptian and Arab pharmacy practice.**

- **Strictly prohibit machine/literal translations and artificial textbook phrasing:**
  - Say **"أصناف"** or **"أدوية"**, never "منتجات", "سلع", or "كيانات".
  - Say **"اسم الصنف"** or **"الاسم التجاري"**, never "اسم العلامة التجارية" or "اسم السلعة".
  - Say **"المادة الفعالة"**, never "المكون النشط" or "الاسم العام".
  - Say **"الشكل الدوائي"** (أقراص، كبسول، شراب، حقن، نقط، مرهم...), never "شكل الجرعة" or "نموذج العبوة".
  - Say **"رقم التشغيلة"** (or **"التشغيلة"**), never "رقم الدفعة الحرفي" or "الوجبة".
  - Say **"تاريخ الصلاحية"** (or **"الصلاحية"**), never "تاريخ الانتهاء للصلاحية" or "انقضاء الصلاحية".
  - Say **"أدوية قربت تنتهي"** or **"قرب ينتهي"**, never "وشيك الانتهاء" or "يقترب من النفاد" or "تلف وشيك".
  - Say **"منتهي الصلاحية"**, never "منقضي الصلاحية".
  - Say **"الرصيد"** or **"المخزون"**, never "أسهم المخزن".
  - Say **"علبة / شريط / قرص / كبسولة / أمبول"**, never "حزمة / شريحة / غلاف / تدبير".
  - Say **"النواقص"** or **"حد الطلب"**, never "عجز المخزون" or "نقص السلع".
  - Say **"الرواكد"** (or **"أصناف راكدة"**), never "المخزون الميت" or "السلع الراكدة حرفياً".
  - Say **"سعر الجمهور"** (or **"سعر البيع"**), never "سعر التجزئة" or "سعر البيع للعامة".
  - Say **"سعر الشراء"** or **"سعر التكلفة"**, never "تكلفة التوريد الخام".
  - Say **"الكاشير"** or **"شاشة البيع"** or **"نقطة البيع"**, never "مكتب الصرف" or "نقطة الشراء".
  - Say **"الوردية"** or **"تقفيل الشيفت / تقفيل الدرج"**, never "إغلاق النوبة" or "تسوية الصندوق".
  - Say **"شركات التوزيع"** or **"الموردين"**, never "مزودي الخدمة" or "البائعين".
  - Say **"مرتجع مبيعات"** and **"مرتجع مشتريات"**, never "إرجاع السلع" or "رد المنتجات".
  - Say **"مسودة"** or **"قيد المراجعة"**, never "مخزن غير مؤكد" or "مسودة معلقة حرفية".
- **Keep actions direct, simple, and natural:**
  - Buttons must use everyday action verbs: **"حفظ"**, **"إضافة صنف"**, **"تعديل"**, **"حذف"**, **"إلغاء"**, **"طباعة الفاتورة"**, **"صرف الفاتورة [F9]"**, **"إغلاق"**, **"إعادة المحاولة"**.
  - Never use pretentious, bloated, or artificial terms like "ترحيل المعاملة المالية", "نشر القيد", "تقديم النموذج", "التماس شراء", "بوابات الجودة".
- **Always consult `references/arabic-rtl-pharma.md` before writing any user-facing text.**

## Modern High-Contrast Design System & Visual Standards (Mandatory)

PharmaCore screens must NEVER look like naked, flat, washed-out prototypes or generic 2005 software. Every screen must adhere to the high-contrast healthcare design system detailed in `references/modern-design-system.md`:

1. **High-Contrast Canvas & Surfaces:**
   - **Page Canvas:** Cool subtle slate `bg-slate-50/80` (never pure blinding white across the whole viewport).
   - **Surface Cards:** Pure crisp white `bg-white` with a solid perimeter border (`border-slate-200`) and subtle elevation (`shadow-xs hover:shadow-sm`). Low-contrast "ghost cards" blending into the background are strictly forbidden defects.
   - **Primary Healthcare Emerald:** Base `bg-emerald-600 hover:bg-emerald-700 text-white`, light surface `bg-emerald-50 text-emerald-700 border-emerald-200`, focus ring `ring-2 ring-emerald-500/20`.
2. **Five Mandatory Screen Archetypes:**
   - **Archetype 1 (Modern Split Auth):** Never float a lonely, tiny card in a huge empty screen. Use a two-column layout on desktop: a rich branded emerald/navy showcase panel on one side and a sleek, icon-adorned card on the other side.
   - **Archetype 2 (High-Density ERP Data Grid):** Compact row height (34px - 38px max; `py-1.5` to `py-2` cell padding). Never allow tables to blow up vertically with 50px-70px rows causing endless scrolling. Filter bar with chips and search icon, sticky header `h-9 bg-slate-50/75 text-slate-600 font-semibold`, subtle row hover highlight `hover:bg-emerald-50/30`, and status pills with glowing dots.
   - **Archetype 3 (Executive KPI Cards):** Multi-column grid, squircle icon badge in tinted background, bold monospace metric value (`text-2xl font-extrabold text-slate-900`), and trend delta badges.
   - **Archetype 4 (Grouped Multi-Section Forms):** Group related fields into distinct cards (`<FormSection>`) with icon, title, and subtitle. Sticky top/bottom action bar with keyboard shortcuts (`F9`, `Enter`, `Esc`).
   - **Archetype 5 (Centered Reusable Modal Dialog):** Side drawers (DetailDrawer) are **strictly retired and prohibited**. The centered modal (<Dialog>) in the middle of the screen is the primary standard overlay (size: sm, md, lg, xl, 2xl) for focused creation forms, confirmations, and lightweight inspection.
3. **Detail View Hierarchy & Routing Law (قاعدة عرض التفاصيل: صفحة مستقلة vs نافذة منبثقة):**
   - **Simple Metadata / Event Inspection / Quick Forms -> Centered Modal Dialog (<Dialog>):** For lightweight records (active sessions, audit event diffs, password reset dialogs, confirmation dialogs). Side drawers are forbidden.
   - **Rich Domain Entities -> Dedicated Full-Page Route (/route/:id):** For complex business entities with sub-records, financial ledger lines, inventory batches, permissions matrices, or timeline tabs (Employees, Users, Products/Drugs, Invoices, Customer dossiers). **Cramming rich entities into modals or drawers is strictly prohibited.**
4. **Multi-Record Presentation Law:**
   - Every multi-record dataset (sessions, audit logs, accounts, transactions) MUST be rendered as a compact `<DataTable>` with search, filters, and pagination. NEVER render unstyled vertical card stacks for collections of records.
5. **Strict Anti-Ugly Rules:**
   - No vast empty voids with a single tiny card floating in the center.
   - No borderless white-on-white surfaces.
   - No raw HTML tables or unstyled inputs.
   - All codes, Latin names, and dates MUST use `<BidiText>` for bidirectional isolation.
   - All currency must use `<MoneyDisplay>`.

## Task depth

- Small fix: inspect the component and contract, make the narrow change, run focused checks.
- Feature: confirm the approved user task and backend contract, implement a module-owned flow, test states and integration.
- High-risk data, permission, financial, or reporting UI: verify backend authority, accessibility, empty/error/permission states, numeric/date semantics, and E2E behavior.

Do not impose a modal, drawer, table, or page layout universally. Choose the interaction pattern from the user's task, data density, editing risk, and need to preserve context.

## UI and domain safety

Use reusable shadcn primitives, project tokens, responsive layout, keyboard accessibility, visible focus, and clear contrast. Every data-driven view should deliberately handle the states relevant to its task: loading, success, empty, filtered-empty, error/retry, unauthorized/forbidden, and concurrency/conflict where applicable.

Pharmacy safety principles are constraints on approved workflows, not pre-approved features:

- Do not use JavaScript floating-point arithmetic for authoritative money, tax, stock, or totals.
- Preserve backend-provided decimal values and units; do not duplicate calculations in React.
- Treat expiry month/year semantics, batch identity, unit conversion, controlled medicines, immutable posted documents, and reconciliation as domain decisions requiring verified requirements.
- FEFO, POS shortcuts, cashier flows, expiry thresholds, purchasing automation, multi-branch behavior, and controlled-medicine workflows must not be implemented from this skill alone.

## Full-stack coordination

When a task changes both sides, use the backend skill too. Confirm the real route and DTO shape, update typed frontend services and tests with the backend, and verify the full flow against a real local API. Do not use mock data to hide a backend gap.

The current backend contract uses direct DTO/object responses, PagedResult for approved paginated lists, ProblemDetails for errors, and X-Correlation-ID for correlation. Do not add a { data, meta } envelope or X-Request-Id dependency in the frontend unless the backend contract is intentionally changed.

For cookie-authenticated mutations, preserve the trusted-origin contract; do not add a client-side CSRF token that implies the backend accepts it unless the backend contract is changed. Use the real backend permission and session contracts for loading, forbidden, conflict, and expired-session states.

## Verification

Run the checks relevant to the change and report each as PASSED, FAILED, or NOT RUN:

    npm --prefix frontend run typecheck
    npm --prefix frontend run lint
    npm --prefix frontend test -- --run
    npm --prefix frontend run build
    npm --prefix frontend run test:e2e

For E2E, run the API and frontend against the local environment and real PostgreSQL when the flow needs data. Browser tests do not replace API/integration tests. Also run the relevant backend checks for a full-stack change. Do not claim a check that was not run.

## Reusable System Settings UX contracts

The Settings module is an Arabic-first RTL shell at `/settings/:section` with profile, receipt printing, barcode-label preview, browser device guidance, and keyboard-wedge scanner testing sections. It uses the shared API client and TanStack Query, treats 404 as an unconfigured state, and shows 403/409 honestly. Browser print actions must use the shared isolated print-document utility: preview and print consume the same escaped markup, the hidden iframe contains only the receipt or label, and the action reports only that the browser print dialog was requested. They do not claim printer discovery, physical delivery, or saved device assignment. Read-only forms pass `canSubmit={false}` to `FormActions` so users without edit permission do not receive an enabled save action. Barcode previews use an explicitly labeled CODE128 demo value rendered by a maintained encoder; they must not decode or imply a validated legacy `bar_type` or hardware symbology.

## Reusable Products & Catalog UX contracts

The ProductsCatalog UI is an Arabic-first RTL catalog at `/products` with a full-page detail route `/products/:id`. Lists use `DataTable`, `FilterBar`, `SearchField`, `Combobox`, `Pagination`, and `BarcodeScanInput`; forms use `FormSection`, `FormField`, `FormActions`, and `BidiText`. Do not replace these with raw tables, ad-hoc selects, direct `fetch`, or a detail drawer for the primary product record.

- Search and identifier scan are separate user actions. Exact identifier resolution must render `NO_MATCH`, navigate only for `SINGLE_MATCH`, and show a deliberate candidate dialog for `AMBIGUOUS_MATCHES`; never choose the first match.
- Product detail must distinguish identity, source evidence, identifier conflict status, lifecycle, loading/error/empty/read-only states, and audit history. Source evidence is not a promise of approved packaging, price, expiry, stock, or therapeutic equivalence.
- Latin names, codes, dates, and barcode values use `BidiText`; all copy uses natural Egyptian/Arab pharmacy terms such as `أصناف`, `المعرّفات`, `الباركود`, `دليل العبوة`, and `توقف الصنف`.
- Product edit/create flows must honor backend permission and `409` concurrency states. Identifier mutation controls are independently gated by `products.barcode.manage`; browser acceptance must cover create, reload, edit, duplicate review, ambiguity, audit visibility, and a real forbidden mutation.
- Product packaging lives at the dedicated full-page route `/products/:id/packaging`, not in a drawer. It uses `Combobox` for unit selection, `FormSection`/`FormField` for level editing, `DataTable` for version history, and centered `Dialog` overlays for adding units and approval reasons.
- Show packaging status as `مسودة`, `معتمدة`, `نسخة سابقة`, or `مرفوضة`; distinguish validation warnings from errors; expose the exact fraction when the backend returns `EXACT_RATIONAL`; never format a null numeric value with `toFixed` or imply that a conversion proves stock exists.
- The frontend gates edit/approve actions with `products.packaging.edit`/`products.packaging.approve`, but the backend remains authoritative. Inventory may render the approved packaging snapshot as reference only while its stock state remains `NOT_ESTABLISHED`.
- Packaging factors and quantities are controlled decimal strings in form state and API requests; the page must not call `Number()` for authoritative quantities. Render backend `decimalQuantity` strings or `exactNumerator/exactDenominator` strings as received, and never use JavaScript floating-point conversion for pharmacy quantities.
- Legacy catalog readiness is backend-provided. Show eligible, unresolved, and inactive counts; render source IDs, raw package factors, direct source prices, and the backend review reason. `product_print_barcode` is only a legacy print flag, not a barcode. Do not create translations or infer missing prices/conversions in the client.
- The conversion direction is `quantity × toFactor ÷ fromFactor`; the UI must show independent examples consistently (علبة→شريط 3, علبة→قرص 30, شريط→قرص 10, and reverse fractions) without implying that a mathematical preview posts stock.
- After saving a draft, select the returned draft ID and show its `مسودة` status. History rows select their definition ID, approval submits that selected definition's concurrency token, and pagination changes must refetch the requested server page. Keep the approved definition visible in history and handle `409` approval conflicts with a reload/review message.

## Reusable Inventory UX contracts

The Inventory UI is an Arabic-first RTL operational workspace under `modules/inventory/` with dedicated full-page routes and centered modal overlays:
- **الرصيد والمخزون (`/inventory/stock` & `/inventory/stock/:id`):** Displays authoritative balances, store scope, batch/expiry context, and packaging decomposition. A missing opening balance is rendered honestly as `الرصيد غير مُثبت`, never as `0` or `نفد من المخزن`.
- **Packaging and Rational Quantities:** Preserves the pharmacy packaging hierarchy (علبة مرجعية، شريط، قرص). Never presents all medicine stock as tablets by default. Uses `PackQuantityDisplay` and `decomposePackaging` to break down exact rational fractions (e.g., `2/3 علبة` = 2 شريط للعبوة ذات 3 أشرطة، `1/3 علبة` = 1 شريط، `3 أشرطة` = 1 علبة). Authoritative quantities must never pass through JavaScript floating-point arithmetic.
- **المخازن (`/inventory/stores`):** Allows creating and activating modern draft stores. Legacy stores awaiting mapping remain draft evidence; activation returns `422` with `INV-D09` and is rendered as a policy gate, not a generic failure.
- **رصيد البداية (`/inventory/opening-balances`):** Supports manual modern baseline draft creation, approval, and activation into operational stock. Legacy snapshots remain preserved evidence with blocked activation (`INV-D03`/`INV-D12`).
- **حركة المخزون (`/inventory/movements`):** Filterable timeline of immutable posted movements with signed exact quantities. Reversals require an explicit reason and unique idempotency key; paired store transfers are identified and reversed atomically across both stores.
- **تعديل الرصيد (`/inventory/adjustments`):** Multi-section form for authorized adjustments and scrap/breakage entries. Displays current balance before mutation, requires approved units, and handles `409` (insufficient stock) cleanly.
- **التحويل بين المخازن (`/inventory/transfers`):** Enforces paired atomic transfer between two distinct active modern stores. Renders both movements and linked transfer identity.
- **جرد الصيدلية (`/inventory/counts` & `/inventory/counts/:id`):** Full count session workflow (creation, line recording with server pagination, expected vs counted vs variance review, and atomic variance posting). Handles concurrent stock conflicts (`409`) without losing recorded count lines.
- **الصلاحية والتشغيلات (`/inventory/expiry`):** Honest display of verified expiration dates and batch status (`Verified`, `Absent`, `Unknown`, `NotSupplied`) without fabricating automated FEFO thresholds or fake dates.
- **مطابقة المخزون والترحيل (`/inventory/reconciliation`):** Executive KPI dashboard distinguishing modern active stock from legacy evidence cutover blockers (`INV-D03`, `INV-D04`, `INV-D06`, `INV-D09`, `INV-D12`).

## How to approach common task shapes

### Backend-only module task

Read the backend architecture, target module, DbContext/configuration, and contract. Add only the backend-owned entity/DTO/service/controller/DI pieces required by the approved use case, write regression and PostgreSQL tests, then verify the frontend was not changed unnecessarily.

### Frontend-only feature task

Read the existing route, module, common API client, and current backend DTO contract. Put all feature code in its module, reuse common UI, implement relevant UI states and keyboard/accessibility behavior, add component/API tests, and use an existing endpoint. If the endpoint is missing, continue independent work and report the contract gap; never invent data to fill it.

### Full-stack reporting feature

Use `docs/modules/reports-analytics/R0_REPORTING_ARCHITECTURE_AND_BUSINESS_METRICS.md` and `03_METRIC_DICTIONARY.md` for the approved catalog, UX, formula, date and availability contract; check their explicit delivery status before promising roadmap features. The backend owns bounded queries, full-filter totals, authorization, and DTOs; the frontend owns filters, tables/charts, loading/error/empty/partial states, and query caching. Use pharmacy business dates, preserve exact decimal/rational strings, and never sum quantities from mixed units in JavaScript. Verify real PostgreSQL and rendered flows with Playwright. Exports use the typed API service, underlying data plus export permissions, safe file handling, audit coverage, and the same filters/scope as the report.

### Reporting workspace implementation pattern

- Add only implemented reports to the server-filtered static catalog. Reuse `modules/reports/components/ReportWorkspace` for page heading, business-time context, date presets, debounced search, reset, print, and CSV action placement. Keep report rows in module-owned pages/hooks/services/types and use shared `DataTable`, `Pagination`, `MoneyDisplay`, `PackQuantityDisplay`, `ExpiryBadge`, `BidiText`, and semantic design tokens.
- Keep report filters in query keys and send them to the API; use request cancellation, bounded server pagination, stable sort keys, and clear stale/loading/error/empty states. Never present a previous query's data as current, calculate financial totals in React, or merge quantities across units.
- Separate operational reports from imported historical evidence in headings, dates, totals, navigation, and exports. Label source insertion timestamps; never call them transaction dates. Drill-downs must point to an existing route and preserve context when that route supports it.
- Provide keyboard-visible focus, accessible labels for filters and controls, mobile-safe tables, and print styles that remove interactive controls. CSV download helpers must use API-generated safe files and surface size/error limits. `window.print()` and CSV do not satisfy an XLSX or polished print-layout requirement by themselves.
- Keep reporting search on a full-width mobile toolbar row; keep historical source filters inside the shared collapsible filter control. Close saved-view/column-option disclosures when their action completes so menus never cover results. Inspect actual multi-page PDFs, including later pages, after print CSS changes.
- Current R1 coverage and remaining gaps are recorded in R0 §2.1. In particular, browser-local favorites/recents are device-local convenience only, not user-owned saved views; do not repeat that pattern for cross-device preferences.

### Grouped reporting, print, and export standards

- Use `GroupedReportTable` for server-paged groups and lazy, independently paged detail rows. Keep the original report filter scope in the detail request, pass an `AbortSignal`, reset expanded groups when scope changes, and surface group-local retry states. Never preload details or derive authoritative totals from visible rows.
- Label measures by their grain. Invoice dimensions show invoice counts/values, product dimensions show sale-line counts/values, payment dimensions show allocation counts/values, and historical reports show source evidence counts only. Keep group subtotals attached to each group and API full-filter totals visually separate from page totals.
- For stock groups, show physical, available, sellable, established-zero, and unresolved position counts separately. Never add incompatible units. Display API decimal/rational text exactly; presentation may remove insignificant trailing decimal zeroes through string-only formatting, never JavaScript floating-point arithmetic.
- Reporting workspaces keep search, compact date presets, contextual filters and grouping in one toolbar; column preferences and saved-view actions live in a compact options menu. On phones, collapse secondary filters and show returned records in readable cards regardless of saved desktop column visibility. Never show pagination without visible corresponding results.
- Inventory reports label physical balances and sellable balances separately and display API-provided sale eligibility/reasons. Do not reproduce POS expiry, batch, store, or provenance rules in the frontend. Print output hides the complete application shell and all interactive/sort controls, translates grouping/filter labels to Arabic, repeats headings, and keeps the bounded 10,000-row full-result contract; inspect generated PDF pages in browser evidence.
- Exports must use the selected detail/group mode and exact active filters. Keep CSV formula-safe and respect API size limits. Use XLSX numeric cells only where precision is preserved; retain exact identifiers, money, and rational quantities as text.
- For Inventory opening-cost review, keep Unknown visibly distinct from VerifiedZero, require the backend's evidence-backed permissioned approval flow, preserve exact rational quantities, and show audit history. Cost approval must never look like a stock receipt. On phones, render accessible review/history cards instead of clipping wide desktop tables.
- For negative inventory adjustments, require the explicit backend-owned loss reason (expiry, damage, destruction, shortage or authorized other); keep count correction as a separate server classification. Show the reason in movement history and do not infer monetary loss from expiry/quarantine.
- Stock/report screens consume API-owned `sellable` and non-sellable reason values; never reproduce POS eligibility logic in React. Show physical quantity separately from sellable quantity, preserve rational formatting, and present unknown cost as unknown rather than zero. Do not render complete valuation, COGS or profitability when the API reports incomplete coverage.
- Inventory-loss reporting presents only posted, classified losses; keep reason, source movement, exact quantity/unit, known cost and unresolved coverage visible. Count corrections are not loss, and a missing cost is labeled unresolved rather than rendered as zero. Protect the report behind both operational inventory and cost-report permissions.
- Full-result print must fetch all server pages using `fetchAllReportPages` (100 rows per request, hard 10,000-row cap), reject rather than truncate above the cap, preserve filters and group mode, and include API full-scope totals. Use `ReportPrintDocument` with repeated table headings, report/source notes, pharmacy identity, timestamp, and print-only styles. Clear print state after the browser `afterprint` event; do not unmount the document as soon as `window.print()` returns.
- Verify populated desktop and mobile states, all group dimensions, expansion, exports, and multi-page print in real Chromium against a named disposable PostgreSQL database. Capture and inspect report and print screenshots; document fixture population and never seed `pharmacore_dev` for browser acceptance.
- Contextual report links must preserve supported entity filters in route search parameters. Initialize the report filter from that route state and show the link only when the caller has both report permission and permission to view the entity identity.

## Relevant references

- references/modern-design-system.md: authoritative high-contrast visual tokens, card styling, and the 5 mandatory screen archetypes.
- references/component-architecture.md: ownership, imports, API services, and shared UI.
- references/quality-gates.md: risk-based frontend checks.
- references/arabic-rtl-pharma.md: terminology and mixed-direction handling, not multilingual UI.
- references/pharmacy-domain-safety.md: safety invariants to review for approved pharmacy workflows.
- references/ux-laws.md: task-specific interaction and accessibility heuristics.
- references/owner-requirements-detailed-ar.md: Ahmed's detailed Arabic requirements record, including his explanations verbatim, numeric acceptance examples, cross-rule links, and unresolved points. Read it before work on items, units, purchases, sales, returns, permissions, or related accounts; do not re-ask settled rules recorded there.
- references/barcode-scanner-capture.md: the ONE reusable hidden barcode-scanner capture (`GlobalBarcodeScannerCapture` / `useGlobalBarcodeScanner`) — read before adding scan behavior to any screen; screens only pass `onScan`, never reimplement burst detection.
- references/owner-ux-commercial-memory.md: Ahmed's mandatory rules for prefilled searchable comboboxes, supplier-item last price/discount memory, exact box/batch cost, returns, profit visibility, and hiding complexity from employees.
- references/verticals/reports-analytics.md: approved reporting UX and implementation contract.
- Other vertical references are conditional domain context; read them only for an approved task and never treat their example workflow as implemented requirements.

## Final report

Report the user-visible result, module/API contracts used, files changed, tests and exact statuses, real API/E2E environment, and remaining product decisions. Do not claim a polished UI proves backend correctness.

## Sales/POS implementation rules (permanent)

- Treat `units_per_reference_unit` as the number of units at a level inside one level-1 reference unit; conversion is `quantity × toFactor ÷ fromFactor`. Keep `EXACT_RATIONAL` results as numerator/denominator evidence and never use a conversion preview to authorize stock posting.
- Keep quantities, prices, totals, allocations, and returned quantities as decimal strings across React state and API DTOs. Browser estimates must use exact string arithmetic or display backend values; never use `Number`, `parseFloat`, `toFixed`, or silent rounding for authoritative pharmacy values.
- A POS line is not complete until the user has explicitly selected an unambiguous approved price/unit and a store-scoped stock identity. Missing opening balance, unresolved unit, unknown/expired batch, or blocked store context is an honest blocked state.
- A new packaging draft never replaces the approved version. History selection and approval concurrency tokens belong to the selected version; Inventory, Sales, and Purchases consume the shared approved snapshot/converter contract and never duplicate conversion logic.
- Scanner input must retain the value until asynchronous resolution succeeds. Failed search/checkout preserves recovery context and the same idempotency key; a successful deliberate retry returns focus to the scanner.
- Scanner Enter intent is explicit: an exact normalized barcode/identifier wins over a stale highlighted search result; a highlighted result is selectable only after deliberate Arrow-key navigation; an unmatched scanner token is resolved by the server and remains visible on failure. Rapid/out-of-order search responses must not replace the current input or add an ineligible item.
- Sales, Inventory, and Purchases consume shared backend contracts for packaging and stock effects. Frontend tests cover exact examples, ambiguous identifiers, repeated scans, failed scans, server pagination, forbidden/blocked states, idempotent checkout, and print retry without a second post.
- Measure catalog search and checkout boundaries before adding client caches or speculative prefetch. Use server pagination and bounded results for large catalogues; do not load the full product table into the browser.
- POS Checkout State Machine & Recovery: Separate `EditableCart`, `CheckoutInProgress`, `ConfirmedSuccess`, `KnownRejection`, `UnknownNetworkResult`, and `RecoveryInProgress`. Store in-flight checkout requests with stable idempotency keys in `sessionStorage` so network drops or accidental refreshes can be recovered idempotently without duplicate charges or lost carts.
- POS recovery status is authoritative API state. `PROCESSING`/`ESCALATION_REQUIRED` keep the cart locked; `NOT_OBSERVED` is never treated as a rejection; only the backend-authorized `sales.recovery.resolve` action can clear an aged unresolved attempt. The UI must preserve the key across refresh and show the evidence state without inventing a second checkout.
- Tender Allocation Safety: Cashier tender allocations for `CashDrawer` must pass `accountId: null` (cash always maps to store default cash drawer). Digital allocations (`InstaPay`, `Wallet`) must strictly filter accounts by `account.type === allocation.method`. Positive exact decimal arithmetic: guard quantity decrements from negative numbers and fractional transitions.
- Multi-Store Workstation Context: When multiple active stores exist, POS presents a clear workstation store selection card, storing choice in workstation storage (`localStorage['pharmacore_pos_store_id']`) and passing `?storeLocationId=...` to enter `READY`.

## LegacyImport permanent rules

- Make the normal `/legacy-import` owner journey one primary action: select/upload one backup, run one unified refresh, and view durable per-stage progress/results. Poll only while the execution is running; expose resume for failed work and preserve the existing advanced module controls only as maintenance tools. Show source backup date, last successful refresh, stage states, counts, and safe failure codes. Respect the backend `PreCutover`/`PostCutover` mode and explain when legacy writes are blocked.

- The `/legacy-import` screen is an Arabic RTL staging console, not a product or stock administration screen. Use the shared `Combobox`, `DataTable`, `Pagination`, `EmptyState`, `ErrorState`, `Badge`, and `FormActions`; never use raw tables, ad-hoc selects, or direct `fetch` from the page.
- Keep the daily flow on one screen: `اختيار/رفع النسخة → فحص وتحديث البيانات → عرض النتائج`. The file picker uploads a `.bak` through the typed API service; it never exposes a server path, SQL credential, or general file-management UI. Preserve the existing server-folder selection as a useful alternative.
- Gate the page with `legacy.staging.view` and the refresh action with `legacy.import.initiate`, while keeping the backend authoritative. The copy must clearly say `دليل مرحلي فقط` and never imply that a refresh created products, prices, balances, invoices, payments, or finance effects.
- Show backup filename, source lineage/database, immutable snapshot fingerprint, run status, counts for `جديد`/`متغير`/`بدون تغيير`/`يحتاج مراجعة`/`غير موجود في آخر نسخة`, and server-paged source changes. Request the selected page from the API; do not paginate only the browser's current array.
- Show the selected backup FILE position and distinguish `الأحدث حسب وقت المصدر` from `نسخة تاريخية لا تغيّر الأحدث`; do not label the latest imported file as the latest source state when its source timestamp is older or unknown.
- Render duplicate identifiers/barcodes, invalid quantities, missing names, and unavailable mappings as explicit review states. Do not silently select a mapping, normalize legacy values, or treat a staged observation as an approved domain record.
- LegacyImport preserves source keys, fingerprints, raw decimal text, and dates. The approved product and opening-stock actions call domain-owned import services; never calculate authoritative pharmacy quantities with JavaScript floating point, `toFixed`, or `Number()`.
- The business-import card shows customer, supplier, product-supplier, Companys, deferred-financial, historical purchase/return, line, temporary-document, and exception counts. Supplier codes may display deterministic `LEG-{source ID}` internal codes while retaining the original source value. Preserve missing-name suppliers as blocked and show source-ID exceptions. Customer lifecycle follows evidence, not a blanket inactive rule; active-only pickers keep their default API filter.
- Purchases separates operational documents from a historical archive. Historical rows are labeled unposted and read-only; provide server-side supplier, date, document-kind, and identifier search filters. Show source header/line details as raw evidence, distinguish unresolved units and return links, and never imply that historical purchases changed stock or supplier balances.
- Sales separates operational invoices/returns from a historical archive. Use Arabic pharmacy terms, server-side pagination/search/date/customer filters, clearly labeled source timestamps and missing invoice metadata, and navigation through the verified composite original-sale-line relationship. Translate only known field labels; never expose raw JSON or imply historical stock, collection, refund, or account effects. Employee attribution is display evidence only, never an account or permission.
- Supplier detail screens distinguish legacy buy/tax/sell/discount source evidence from current `LastBuyPrice`; never present unverified legacy commercial text as an approved price. Customer/supplier directory cards show preserved contact and source identity without promoting raw source lifecycle flags to active status.
- Frontend tests cover permission denial, empty backup directory, refresh loading/error/success, repeated fingerprint response, review badges, server pagination, RTL keyboard flow, and the honest no-operational-mutation message. A mocked browser interaction is not real import E2E; real Chromium must run against the API and PostgreSQL when that gate is claimed.

## CashFinancial legacy history

- Present legacy finance as read-only historical evidence with server-side search, date/party filters, pagination, source-field details, and relationship status. Label source insertion timestamps as such.
- Keep unknown accounting direction and balance meaning visible. Do not format an ambiguous source amount as a posted balance or imply that a linked document was settled.
- Keep modern account movements and customer statements separate from legacy history; use exact backend-provided money strings.
- The `cash.reconcile` review action can record a reasoned deferral in a focused dialog. Clearly state that deferral does not post or approve an opening balance; require a useful reason and refresh the evidence list/detail after saving.

## Delivery ownership

For explicitly authorized feature work, resolve routine implementation and environment issues autonomously, follow the backend contract, and verify the actual user flow with proportionate checks. Do not use fake business data in ordinary databases; test fixtures belong in verified disposable test environments. Preserve unresolved migration semantics as visible review states and never present them as approved operational values.

## Pharmacy business calendar

- Use the platform `usePharmacyTime()` contract (`/api/platform/business-time`) for pharmacy business date and configured zone. Do not derive report defaults, expiry eligibility, or financial operation dates from `new Date()`, UTC date strings, or the workstation timezone.
- Treat the server's ISO business-date string as a calendar date, not an instant. Keep exact money/quantity values as strings and leave authoritative timezone conversion and date-range filtering to the backend. Cover business-date differences at the Cairo UTC boundary in the real API/browser journey when these screens change.
- Route-level pages should use the shared `LazyRoutePage` React.lazy/Suspense helper so the initial bundle stays bounded. Keep POS-critical paths responsive and verify actual chunk sizes from the production build after route changes.
- The clean reproducible frontend release install is `npm ci` from the staged `frontend/` tree, followed by typecheck, lint, unit tests, audit, and production build. Do not run a destructive clean/install in a workspace whose dev server is using its native modules.
- Opening-cost review uses Inventory's typed preview-first CSV contract. Keep money and concurrency tokens as strings/numbers exactly as returned, display row-level validation errors, and send only valid rows through the existing approval mutation in batches of 100 or fewer. Keep review evidence, empty states, permissions, loading, and conflict states visible. Never approve or invent costs in the browser.
- The inventory-loss report belongs in the shared `ReportWorkspace`. Use the shared business-date filters, compact store/reason filters, saved-view/column controls where supported, `ReportOutputMenu`, and `ReportPrintDocument`. CSV/XLSX/print use the same full-filter authorized backend scope and preserve exact rational quantities and unknown-cost labels.
- Inventory valuation renders current or tracked historical cost-layer snapshots from the Inventory API, with known, partial, unknown, and verified-zero states kept distinct. Show exact quantity strings and API as-of status. For current rows, show API-provided sellability and its reason. For historical rows, hide current sellability and label it unavailable; never infer past eligibility from today's stock status. Never infer historical value from current balances, treat unknown cost as zero, or label known partial coverage as total inventory value. Use the shared reporting workspace, authorized full-filter exports, and bounded print output.

## R2 financial workflow UI

- Keep expense and other-income entry as classified documents, and show draft/posted/reversed state. Posted records are immutable; corrections use a reasoned reversal. Do not expose direct account balance edits.
- Keep owner capital and withdrawals visibly separate from operating income/expenses. Show payment fee bearer and accepted customer fee before checkout confirmation, and use the persisted fee snapshot on receipts/history.
- Display discounts from backend-calculated snapshots only. Keep original price, override reason/permission, line discount, invoice allocation and final amount distinguishable; returns use the original sale's net values.
- Cashier shift counts and discrepancies are observations. Review must clearly say it does not adjust the drawer. Keep handover, review, open and close actions permission-aware and show the server-calculated expected amount.
- Financial reports use exact backend money strings and the same date/filter scope for rows and totals. Distinguish account inflow/outflow from operating results; never label cash movement as sales or profit.
- The financial category report uses the shared ReportWorkspace and exposes original, reversed, and net amounts by expense/other-income category. Keep drafts out of the results and do not present the grouped totals as a complete income statement.
- Financial account statements keep date, search, and movement filters consistent with server rows and period totals. Offer audited backend CSV/XLSX exports only when the export permission is present; use compact mobile movement cards so source references, actor, amount, description, and reversal status remain accessible without page-level horizontal overflow.
- Printed financial statements are built from the authorized full filtered statement response, use the shared isolated print-document utility, escape every dynamic value, and repeat table headers across A4 pages. CSV/XLSX/print stay hidden without export permission; browser money formatting must not alter exact source values.
- Financial-entry dialogs that use `IPharmacyCalendar` must synchronize their controlled date state when opened after the business-time query resolves. A fallback date shown in an input must also be the value submitted by the form.
- Cashier shift reporting uses `ReportWorkspace`, server-side filters/pagination/full-filter totals, and shared print/export components. On mobile render compact shift cards with opening, expected close, actual count, variance, reason/review note, and cashier visible; ensure the whole document fits the viewport width. A discrepancy is a review signal, not a cash posting.
- Financial activity may show daily inflow/outflow and operating expense/income only for rows with a verified business date. Display undated movement count and amounts separately, retain exact API money strings, and never infer the day from the browser clock or UTC timestamp.
- Owner capital reporting uses a permission-gated preset of the shared financial activity workspace. Keep contribution and withdrawal rows, actors, account, reasons, and reversal evidence visible, and label both as outside operating income and expense.
- Payment-fee reports show the saved fee policy and fee amounts from each payment allocation, separate customer-paid fees from pharmacy-borne costs, and retain account, invoice, override reason, and actor. Do not calculate historic fees from the current account configuration.
- Cost-of-sales may display the signed override delta supplied by Sales, based on original versus accepted price and exact quantity. Label it as a price delta, separate from recorded discounts, and render only the API string without browser floating-point calculation.
- The sales discounts/price overrides report is permission-aware actor aggregation over posted lines. Label affected invoice/line counts precisely; show recorded discount separately from the signed price delta, preserve `غير محدد` actor evidence, use shared filters and exact money strings, and keep CSV/XLSX/print on the same authorized full-filter scope.
- Financial dashboard cash position includes nonzero inactive accounts because their historic balances remain part of book position. Label the total as net account balances and disclose inactive accounts with residual balance; do not count only active drawers.
- Present expenses and other income through category-backed financial documents. Direct cash movement controls should expose deposits, withdrawals, owner capital and internal transfers, and should not suggest that an unclassified movement is a posted expense or income document.
- Real browser specs must create their own isolated domain fixtures and assert returned source IDs/results; do not depend on module-level variables or rows created by an earlier test/spec. Keep `describe.serial` only for steps inside one deliberate workflow, not as a hidden fixture setup mechanism. Set timeout from measured workflow steps, and serialize independent forced-password logins before testing the business concurrency itself.
- Configure the Playwright API process to `LegacyImport:Mode=PreCutover` only for a run whose connected database has passed the disposable `pharmacore_test_*` preflight. A copied source backup stays outside the repository and must be byte/hash verified; never alter the original backup or normal application PostCutover behavior.
- For report browser tests, seed through domain APIs, scope responses by the test's own stable store/product/document IDs, and compare report rows to the posted domain records. Do not require historical evidence where the fixture contains none; explicitly assert the empty historical state so modern activity is never reclassified as legacy history.
- Real-stack Playwright runs must start from a production frontend build served by the stable local static/API test host, not the HMR development server. Keep `/api` same-origin through the proxy and verify its health URL before tests; reporting concurrency cases should not terminate the frontend process.
- Each browser spec owns its data fixtures, using test-created store/product/document IDs; do not require another spec to run first. Retain one serial workflow only when later steps intentionally verify the prior step's posted result. Make real fixture selection deterministic, including same-store financial transfer targets.
- Payment-mode selection must reach checkout with the latest tender state when a cashier immediately uses F9. Keep exact monetary snapshots and existing discount/fee/return rules unchanged while testing this keyboard path.
- Employee salary screens keep salary data behind `employees.salary.view` and distinguish the current agreed amount from month-specific obligation snapshots and actual CashFinancial payouts. Keep money as exact backend text, unknown salary visibly unknown, and show payment date/history plus remaining amount. Salary retry keys may persist in session storage only to recover the same in-flight request; clear them after confirmed success, never store credentials, and never create a fresh key for a retry with identical payment details.

## R5 shortages and replenishment UI

- Keep `النواقص` as the central Inventory workflow. Show automatic low-stock suggestions separately from manual requested quantities. Never show an unresolved balance as zero or create automatic rows for products without minimum settings. Preserve backend exact quantity strings; no frontend unit conversion.
- Minimum settings are permission-gated (`inventory.minimum-stock.manage`) and select only approved sellable packaging units. Cashier POS may record an unavailable product as a shortage without creating a sale or mutating stock; ask for a quantity, retain the POS source, and show a clear success/error result.
- Purchase preparation starts from an explicit shortage action, carries source identity and requested quantity into the existing purchase form, and leaves supplier and unit price for the operator. Keep purchase price blank until entered. Link only the resulting saved draft line through Inventory's public contract; draft creation does not imply receipt, payment, or debt.
- Expiry screens use server-side business-date filters for expired, 30/60/90-day and unresolved expiry evidence. Slow-moving views use modern posted sales facts only and visibly distinguish no verified sales history from prior sales with no movement during the selected window. Never recommend a substitution or write off stock from a report.

## R4 operating result UI

- The monthly operating result uses the shared Reports workspace and API exact money strings. Show sales, recorded discounts, commercial returns, net sales, net COGS, gross profit/margin, classified expenses, monthly salary obligation, pharmacy-borne fees, posted loss cost, other operating income and final operating result as distinct lines.
- Label salary paid/unpaid as reconciliation values only; do not subtract payouts as an extra expense. Show incomplete-cost, unresolved-return, unknown-salary, unprepared-obligation and unknown-loss reasons, and never present an incomplete result as zero/profit. Keep owner capital, transfers, collections, supplier settlements, opening balances and historical evidence outside the operating result.
- Permission-check the report route, source-document drill-down, CSV/XLSX and print data. For browser acceptance, compare test-owned sales/expenses/reversals to the API, inspect mobile overflow and generate a real Chromium PDF from the shared print document.

## Windows deployment UI rules

- Production serves the built SPA and API from one loopback origin. Do not add a Node/Vite runtime dependency, public listener, or default LAN binding to the workstation package.
- Installer and operator scripts keep connection secrets out of console output, shell arguments, manifests and logs. Use user-protected local secret storage and read-only `PostCutover` defaults; owner bootstrap is one-time with forced password change.
- Release publishing excludes ignored workstation `appsettings.Development.json`. Automation may pass credentials as in-process `SecureString` values; disposable backup/update rehearsal is allowed only through an explicit test switch, a locally verified `pharmacore_test_*` database, and a separate temporary scheduled-task name. The default operational path continues to reject development, test and restore databases.
- A package update must preserve versioned prior binaries and business data, create a verified pre-update backup, and use only forward migration artifacts. Never automatically delete data on uninstall or restore over the operational database.
- Test desktop, direct route refresh, static lazy chunks, authentication, CSRF and health against the published artifact, not the Vite dev server.

- Release acceptance covers the packaged frontend with deployed PowerShell scripts. Keep shared PostgreSQL connection parsing compatible across Windows PowerShell and PowerShell 7; verify the .NET property setter instead of ambiguous PowerShell member/indexer assignment.
