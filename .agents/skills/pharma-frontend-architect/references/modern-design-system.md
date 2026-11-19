# PharmaCore Modern High-Contrast Design System Specification

**Status:** Authoritative Frontend Design System
**Audience:** Every AI Agent & Frontend Engineer building PharmaCore screens
**Philosophy:** Premium, Modern, High-Contrast Healthcare ERP (Arabic RTL-First)

---

## 1. Visual Foundation & Design Tokens

PharmaCore screens must NEVER look like naked, flat, washed-out prototypes or generic 2005 software. They must follow a modern enterprise SaaS aesthetic: crisp contrast, structured surfaces, rich dark header accents, clear typography, and intentional spacing.

### Color Hierarchy
* **Page Canvas Background:** Subtle cool slate `bg-slate-50/80` or `oklch(0.98 0.005 240)` — never pure blinding white across the whole viewport.
* **Surface Cards:** Crisp pure white `bg-white` with a defined perimeter border `border-slate-200` (`#e2e8f0`) and subtle elevation shadow `shadow-xs hover:shadow-sm`.
* **Primary Brand (Healthcare Emerald):**
  - Base: `bg-emerald-600` / `text-emerald-600` (`#059669` / `oklch(0.48 0.12 185)`)
  - Hover: `bg-emerald-700` (`#047857`)
  - Light Surface / Muted: `bg-emerald-50 text-emerald-700 border-emerald-200`
  - Focus Ring: `ring-2 ring-emerald-500/20 border-emerald-500`
* **Deep Navy Accent (Header & Sidebar Anchor):**
  - Dark Slate / Navy: `text-slate-900` (`#0f172a`), Dark surfaces `bg-slate-900`
* **Semantic Status Badges:**
  - Success: `bg-emerald-50 text-emerald-700 border border-emerald-200`
  - Warning: `bg-amber-50 text-amber-800 border border-amber-200`
  - Destructive: `bg-rose-50 text-rose-700 border border-rose-200`
  - Info / Neutral: `bg-slate-100 text-slate-700 border border-slate-200`

---

## 2. Five Mandatory Screen Archetypes (قوالب الشاشات الإلزامية)

Every screen built in PharmaCore must follow one of these 5 proven modern archetypes. **Never improvise a bare floating box.**

---

### Archetype 1: Modern Split-Screen Auth & Onboarding (`/login`, `/setup`)

**Strict Rule:** Never float a lonely, small card in the middle of a massive empty desktop screen.

**Layout Structure:** Two-column split layout on `lg` screens (60% Branded Showcase / 40% Action Card):
1. **Branded Visual Panel (Right side in RTL):**
   - Deep emerald/navy gradient background (`bg-gradient-to-br from-emerald-800 via-emerald-900 to-slate-950`).
   - Clean medical/pharmacy branding, system logo, and value proposition.
   - Glassmorphism badge or live operational feature pills (e.g. "أمان عالي الجلسات", "ربط الكاشير والمخازن", "نظام تشغيل صيدليات احترافي").
   - Subtle geometric/mesh grid overlay for modern tech aesthetic.
2. **Action Card Panel (Left side in RTL):**
   - Clean, focused white card container.
   - Header: Brand icon badge, bold welcome title (`text-2xl font-bold tracking-tight text-slate-900`), and descriptive subtitle.
   - Inputs: Icon-adorned input fields (user icon, lock icon), sleek focus rings, clear RTL labels.
   - Submit Button: Full-width high-contrast button with arrow icon and loading spinner.
   - Fast Dev Switcher: Elegant compact segmented box (in dev mode only).

---

### Archetype 2: High-Density Modern ERP Data Grid (List Pages)

**Strict Rule:** No raw HTML `<table>` or plain unstyled borders. High data density is a mandatory requirement.

**Row Height & Density Principle (مبدأ الجداول عالية الكثافة):**
* **Compact Row Height (34px - 38px max):** Never let table rows expand to 50px-70px. Pharmacists and accountants must view 20-25 rows on screen without excessive vertical scrolling.
* **Cell Padding:** Must strictly be `px-3.5 py-1.5` or `py-2` (never `p-4` or `py-4`).
* **Single-Line Data Composition:** Dates, timestamps, codes, and badges should be composed compactly on single lines or with tight `leading-none` rather than stacked multiline paragraphs with large margins.

**Layout Structure:**
1. **Sticky Top Filter & Control Bar:**
   - Search input with search icon, clear button, and `Ctrl+K` hotkey badge.
   - Segmented filter chips (e.g. "الكل", "نشط", "منتهي", "نواقص") with counts.
   - Primary action button (`+ إضافة صنف جديد`) pinned prominently at the top start.
2. **The Table Surface (`<DataTable>`):**
   - Header: Subtly tinted background `bg-slate-50/75`, uppercase bold text `text-xs font-semibold text-slate-600`, crisp border-b, compact height `h-9`.
   - Rows: Alternating subtle zebra or clean white with smooth hover highlight `hover:bg-emerald-50/30 transition-colors`, compact height `h-9.5`.
   - Cells: Strong typography hierarchy (primary bold title, secondary muted code/batch below).
   - Status: Always rendered using compact pill badges with a pulsing/solid indicator dot (`<span className="size-1.5 rounded-full bg-emerald-500" />`).
   - Action Menu: Right-aligned kebab icon `⋮` or explicit compact action buttons (`عرض`, `تعديل`).
3. **Integrated Pagination Bar:**
   - Showing item count range, page size selector, and discrete numbered pagination buttons.

---

### Archetype 3: Modern Executive Dashboard & KPI Cards

**Layout Structure:**
* 3 or 4-column responsive grid (`grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4`).
* **Card Architecture:**
  - Dual-layer shadow with top accent border (e.g. `border-t-2 border-t-emerald-500`).
  - Icon Pill: Squircle container with tinted background (e.g. `bg-emerald-50 text-emerald-600 p-2.5 rounded-xl`).
  - Metric Value: Large high-contrast figure (`text-2xl font-extrabold text-slate-900 font-mono tracking-tight`).
  - Subtitle & Delta: Comparison badge (e.g. `+12% عن الأسبوع الماضي` in green/red).

---

### Archetype 4: Grouped Multi-Section Forms (Create / Edit Pages)

**Strict Rule:** Do not dump 15 vertical fields in one continuous plain card.

**Layout Structure:**
1. **Header Breadcrumb & Actions:** Sticky top bar with Back button, Page Title, and primary `[حفظ [F9]]` + `[إلغاء]` buttons.
2. **Logical Form Sections (`<FormSection>`):**
   - Each section is an independent clean card with an icon, title, and descriptive subtitle (e.g. "بيانات الصنف الأساسية", "الأسعار والتسعير الجبري", "الشركات الموردة").
   - Responsive multi-column layout (`grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5`).
   - Fields: Mandatory asterisk `*` in red, input hint below, clean error states.
3. **Form Actions Footer:** Clean, elevated bottom bar with keyboard shortcut indicators.

---

### Archetype 5: Centered Reusable Modal Dialog (`<Dialog>`)

**Strict Rule:** Side drawers (`DetailDrawer` / slide-overs) are **STRICTLY RETIRED & PROHIBITED**. The user explicitly mandated the centered modal (`<Dialog>`) in the middle of the screen as the single, authoritative overlay standard for all modal interactions.

**Layout & Architecture Standards:**
* **Screen Placement:** Perfectly centered in the viewport (`fixed inset-0 flex items-center justify-center p-4 sm:p-6`) with backdrop blur (`backdrop-blur-xs bg-slate-950/60`).
* **Sizing System (`size` prop):**
  - `sm` (`max-w-sm`): Small confirmation / single choice.
  - `md` (`max-w-md`): Focused forms (e.g. Create User, Reset Password, status change).
  - `lg` (`max-w-lg`): Default standard for structured inspection / multi-field dialogs.
  - `xl` (`max-w-xl`): Rich inspection (e.g. User details with role assignment chips and permissions toggle).
  - `2xl` (`max-w-2xl`): Broad comparisons or multi-column dialogs.
* **Header Bar (`<DialogHeader>`):** Subtle background `bg-slate-50/70`, crisp bottom border `border-b border-slate-100`, title with icon/badge, and accessible close button `X` with focus ring.
* **Content Container (`<DialogContent>`):** Structured padding (`px-6 py-5`), clear section spacing, scrollable with `max-h-[75vh] overflow-y-auto`.
* **Footer Action Bar (`<DialogFooter>`):** Subtle background `bg-slate-50/70`, top border `border-t border-slate-100`, right-aligned buttons (Primary Save/Confirm on left in RTL, Cancel on right).

---

## 3. Mandatory Detail View & Routing Laws (قواعد تفاصيل السجلات: صفحة مستقلة vs نافذة منبثقة)

Whenever the user needs to inspect or view details of a record from a `<DataTable>`, the agent **MUST** follow this strict architectural rule based on data complexity:

### Law A: Simple Data / Lightweight Event / Quick Action -> Centered Modal Dialog (`<Dialog>`)
* **When to use:** The record contains only lightweight metadata, a few read-only fields, an event JSON audit payload, a transient confirmation, a quick single-step action, or focused creation forms.
* **Side Drawers (`DetailDrawer`) are FORBIDDEN:** Always use the centered `<Dialog>`.
* **Examples:**
  - تفاصيل جلسة دخول نشطة (Workstation, IP, Browser, Active status).
  - سجل حدث تدقيق محدد (Timestamp, User, Action, Diff payload).
  - نافذة تأكيد إلغاء أو حذف أو إيقاف مؤقت (`<ConfirmDialog>`).
  - نافذة عرض كلمة المرور المؤقتة لمرة واحدة.
  - نافذة إنشاء مستخدم جديد أو تعديل حقول محددة.
* **Component:** `<Dialog size="...">` with clean header, structured key-value grid, and clear action buttons.

### Law B: Rich Domain Entity -> Dedicated Full-Page Screen (`/route/:id`)
* **When to use:** The entity has deep operational context, sub-records, financial ledger lines, permission matrices, batch inventories, stock movements, linked accounts, or audit history tabs.
* **CRITICAL INVARIANT:** **It is strictly FORBIDDEN to cram rich business entities into modal dialogs or side drawers!**
* **Examples:**
  - **ملف الموظف الكامل (`/employees/:id`):** السجل الوظيفي، حساب الدخول، صلاحيات العمل، سجل الحركات، الأقسام.
  - **ملف المستخدم وصلاحياته (`/identity/users/:id`):** الأدوار، مصفوفة الصلاحيات المباشرة، سجل تسجيل الدخول، سجل التدقيق.
  - **بطاقة الصنف الدوائي (`/products/:id`):** بيانات الصنف، الشركات الموردة، رصيد التشغيلات والتواريخ، كروت حركة المخزن، الأسعار وتغيراتها.
  - **فاتورة مبيعات أو مشتريات (`/sales/:id` / `/purchases/:id`):** بنود الفاتورة، المدفوعات، الضريبة والخصومات، المرتجعات، سجل التعديل والطباعة.
  - **كشف حساب عميل أو مورد:** حركات الحساب، المديونيات، الشيكات، سجل السداد.
* **Architecture:** Full page route with back navigation breadcrumb, sticky action bar, summary KPI header, and tabbed sub-sections (Overview, Sub-Records, Audit History).
* **Examples:**
  - **ملف الموظف الكامل (`/employees/:id`):** السجل الوظيفي، حساب الدخول، صلاحيات العمل، سجل الحركات، الأقسام.
  - **ملف المستخدم وصلاحياته (`/identity/users/:id`):** الأدوار، مصفوفة الصلاحيات المباشرة، سجل تسجيل الدخول، سجل التدقيق.
  - **بطاقة الصنف الدوائي (`/products/:id`):** بيانات الصنف، الشركات الموردة، رصيد التشغيلات والتواريخ، كروت حركة المخزن، الأسعار وتغيراتها.
  - **فاتورة مبيعات أو مشتريات (`/sales/:id` / `/purchases/:id`):** بنود الفاتورة، المدفوعات، الضريبة والخصومات، المرتجعات، سجل التعديل والطباعة.
  - **كشف حساب عميل أو مورد:** حركات الحساب، المديونيات، الشيكات، سجل السداد.
* **Architecture:** Full page route with back navigation breadcrumb, sticky action bar, summary KPI header, and tabbed sub-sections (Overview, Sub-Records, Audit History).

---

## 4. Multi-Record Presentation Law (قاعدة إلزامية لعرض قوائم السجلات)

* **STRICT LAW:** Any screen displaying collections of operational records (sessions, logs, users, employees, items, batches, movements, transactions) **MUST ALWAYS be presented as a high-density, searchable `<DataTable>`.**
* **NEVER** render unstyled vertical card lists (stacked boxes) for multi-record data.
* Every list screen must support:
  1. Instant Search with auto-focus.
  2. Compact row density (max 34px–38px per row) with minimal vertical scroll.
  3. Action buttons (عرض / تعديل) in the last column.
  4. Proper pagination showing record counts.

---

## 5. Strict Anti-Ugly UI Rules (قواعد حظر التصاميم الرديئة)

1. **NO "GHOST SCREENS":** Any card placed on a background must have clear separation: a solid crisp border (`border-slate-200`) and subtle shadow (`shadow-xs` or `shadow-sm`). White cards blending into white backgrounds without borders are strictly forbidden.
2. **NO VAST EMPTY VOIDS:** If a screen has a single form (like Change Password or Settings), center it in a max-width container (`max-w-2xl mx-auto`), give the page header a distinct accent, and add an informative sidebar/summary card to balance the composition.
3. **NO RAW FORM CONTROLS:** Never render bare HTML `<input>` or `<select>`. Always use `<Input>` and `<Combobox>` with appropriate icons, focus rings, and validation styling.
4. **NO CROWDED OR UNFORMATTED NUMBERS:** Always wrap codes, dates, and Latin drug names in `<BidiText>` to prevent text inversion in RTL. Always format currency with `<MoneyDisplay>`.
5. **KEYBOARD FIRST:** Forms and tables must feel blazing fast. Support `Enter` to submit, `Esc` to close modals/drawers, and `F9` for primary save actions.
