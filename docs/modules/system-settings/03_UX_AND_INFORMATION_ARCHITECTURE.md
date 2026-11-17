# System Settings — UX and Information Architecture

**Status:** Discovery design — not for implementation until owner review.  
**Preceding documents:** `01_LEGACY_DISCOVERY.md`, `02_PRODUCT_REQUIREMENTS.md`  
**Stack:** React 19 + TypeScript strict, RTL Arabic, Tailwind v4, shared `@/common/components/` design system.

---

## 1. Navigation Placement

System Settings is a top-level module in the PharmaCore sidebar, grouped under **الإدارة والنظام** (Administration & System).

```
Sidebar group: الإدارة والنظام
├── إعدادات النظام          → /settings
│   ├── بيانات الصيدلية      → /settings/profile
│   ├── إعدادات الطباعة      → /settings/printing
│   ├── إعدادات الباركود     → /settings/barcode
│   ├── الطابعات والأجهزة    → /settings/devices
│   └── اختبار القارئ        → /settings/scanner
├── المستخدمون والصلاحيات   → /identity  (future module)
└── الموظفون                → /employees (future module)
```

The `/settings` root redirects to `/settings/profile`.

---

## 2. Page Structure and Navigation Pattern

**Decision:** One persistent Settings shell with nested child routes. The URL changes with the active tab, but these are not separate top-level products or disconnected pages.

**Rationale:**
- Settings sections are closely related; a pharmacist should be able to move between profile, printing, and barcode config without navigating away.
- The number of fields per section is moderate (10–15 per tab), which is appropriate for tabs rather than a wizard.
- Settings is not a high-frequency daily screen; it doesn't need to be in the main sidebar at the same level as Cashier or Stock.
- Each tab saves independently; no "save all" operation that would create cross-section coupling.

**Tab structure:**

| Tab Arabic Label | Route Segment | Description |
|---|---|---|
| بيانات الصيدلية | `/settings/profile` | Pharmacy identity, names, contact, license numbers |
| إعدادات الطباعة | `/settings/printing` | Receipt header/footer, copy count, display toggles, test print |
| إعدادات الليبلات | `/settings/barcode` | Barcode label configuration, field toggles, preview |
| الطابعات والأجهزة | `/settings/devices` | Browser print guidance and capability-aware device status |
| اختبار القارئ | `/settings/scanner` | Barcode scanner test interface |

---

## 3. Screen Specifications

### 3.1 بيانات الصيدلية (Pharmacy Profile)

**URL:** `/settings/profile`  
**Goal:** Establish the pharmacy's legal and operational identity.

**Layout:** Single card with `<FormSection>` groupings.

**Fields:**

| Field Arabic Label | Field Name | Type | Required | Validation | Notes |
|---|---|---|---|---|---|
| اسم الصيدلية بالعربي | name_ar | text input | ✓ | 1–100 chars, non-blank | Primary display name |
| اسم الصيدلية بالإنجليزي | name_en | text input | — | max 100 chars | Optional; Latin text |
| اسم المالك | owner_name | text input | — | max 100 chars | — |
| اسم المدير / الصيدلاني المسؤول | manager_name | text input | — | max 100 chars | — |
| رقم التليفون | phone | tel input | — | max 30 chars, format guidance only | — |
| الفاكس | fax | tel input | — | max 20 chars | Conditional: show only if owner confirms migration |
| العنوان | address | textarea | — | max 250 chars | — |
| رقم الترخيص (عربي) | license_number_local | text input | — | max 50 chars | Pending `idl` confirmation |
| رقم الترخيص (إنجليزي) | license_number_en | text input | — | max 50 chars | Pending `ide` confirmation |
| شعار الصيدلية | logo_url | file upload | — | image/png, image/jpeg, max 2MB | Requires approved storage strategy; display only until strategy confirmed |

**Actions:**
- **حفظ البيانات** — primary button; validates all fields, calls `PUT /api/system-settings/profile`, shows success toast.
- Unsaved change indicator: show amber warning badge on tab label when form is dirty.

**States:**
- **Loading:** skeleton form fields using `<Skeleton>`.
- **Success:** green toast "تم حفظ بيانات الصيدلية بنجاح".
- **Validation error:** inline error messages below each invalid field using `<FormField error=...>`.
- **Server error (500):** `<ErrorState>` component with retry button.
- **Conflict (409):** "البيانات تغيرت من جهاز آخر. أعد تحميل الصفحة قبل الحفظ." — do not silently overwrite.
- **Unauthorized (401/403):** redirect to login (future) or show `<ErrorState title="غير مصرح">`.

---

### 3.2 إعدادات الطباعة (Receipt Printing)

**URL:** `/settings/printing`  
**Goal:** Configure what appears on every printed receipt.

**Layout:** Two `<FormSection>` groups — "محتوى الفاتورة" and "خيارات الطباعة".

**Fields:**

| Field Arabic Label | Field Name | Type | Validation | Notes |
|---|---|---|---|---|
| اسم الصيدلية على الفاتورة | receipt_pharmacy_name | text input | max 100 chars | May differ from profile name_ar |
| تليفون الصيدلية على الفاتورة | receipt_pharmacy_phone | text input | max 50 chars | May differ from profile phone |
| رأس الفاتورة (نص الترحيب) | receipt_header | textarea | max 200 chars | e.g. "أهلاً وسهلاً بكم في صيدلية النور" |
| ذيل الفاتورة (نص الختام) | receipt_footer | textarea | max 200 chars | e.g. "شكراً لزيارتكم — نتمنى لكم الشفاء" |
| رقم الترخيص على الفاتورة (عربي) | receipt_license_ar | text input | max 50 chars | Optional |
| رقم الترخيص على الفاتورة (إنجليزي) | receipt_license_en | text input | max 50 chars | Optional |
| عدد نسخ الفاتورة | copies_per_transaction | number select (1–5) | integer 1–5 | Target default must be explicitly approved; never silently derive it from legacy |
| طباعة اسم العميل | print_customer_name | toggle | boolean | Target default requires an explicit product decision |
| طباعة اسم الكاشير | print_cashier_name | toggle | boolean | Target default requires an explicit product decision |

**Actions:**
- **حفظ إعدادات الطباعة** — primary button.
- **معاينة الفاتورة** — secondary button; opens `<Dialog>` showing a rendered receipt preview with current field values and dummy transaction data.
- **طلب طباعة تجريبية** — tertiary button; opens the browser print flow. Browser-only mode cannot confirm device delivery.

**Receipt preview dialog:**
- Shows a print preview using an explicitly selected target format; do not derive a named format from legacy `s_print_type` until its mapping is verified.
- Uses current saved values + placeholder transaction data.
- "طباعة" button in the dialog triggers print.
- Uses `window.print()` with a print-specific CSS class; see `04_PRINTING_AND_DEVICE_ARCHITECTURE.md`.

---

### 3.3 إعدادات الليبلات (Barcode Label Configuration)

**URL:** `/settings/barcode`  
**Goal:** Configure barcode label content and dimensions.

**Layout:** Two-column layout on desktop — settings on the right (RTL primary), live label preview on the left.

**Fields:**

| Field Arabic Label | Field Name | Type | Validation | Notes |
|---|---|---|---|---|
| اسم الصيدلية على الليبل | label_pharmacy_name | text input | max 50 chars | Shorter than receipt name |
| تليفون الصيدلية على الليبل | label_pharmacy_phone | text input | max 50 chars | — |
| عرض اسم الصيدلية على الليبل | show_pharmacy_name_on_label | toggle | boolean | Target default requires an explicit product decision |
| عرض التليفون على الليبل | show_phone_on_label | toggle | boolean | Target default requires an explicit product decision |
| عرض اسم المنتج على الليبل | show_product_name_on_label | toggle | boolean | Target default requires an explicit product decision |
| عرض تاريخ الصلاحية على الليبل | show_expiry_on_label | toggle | boolean | Target default requires an explicit product decision |
| عرض السعر على الليبل | show_price_on_label | toggle | boolean | Target default requires an explicit product decision |
| حجم الليبل | label_size | select/combobox | enum only after evidence | Do not show a fake `UNKNOWN` choice; keep the legacy raw value out of the user-facing selector |
| نوع الباركود | barcode_symbology | select | enum only after evidence | Do not show a fake `UNKNOWN` choice; keep the legacy raw value out of the user-facing selector |

**Live preview:**
- Right side of screen shows a rendered label preview that updates in real time as fields change.
- Uses a rendered `<svg>` or `<canvas>` element with the barcode value rendered using a JS barcode library (JsBarcode or bwip-js).
- Label preview shows placeholder product data: "باراسيتامول 500 مجم", sample barcode "6223001234567", expiry "10/2027", price "15.00 ج.م".

**Actions:**
- **حفظ إعدادات الليبل** — primary button.
- **معاينة/طلب طباعة ليبل** — renders the label and opens the browser print flow when requested. Physical label delivery remains a hardware acceptance gate.

---

### 3.4 الطابعات والأجهزة (Printers & Devices)

**URL:** `/settings/devices`  
**Goal:** Explain workstation print behavior and expose only capabilities the browser or an approved local agent can actually observe.

> [!IMPORTANT]
> Browser-only mode cannot enumerate installed Windows printers, select one silently, or report physical readiness. Do not persist a printer name in `localStorage` and present it as an actionable assignment. Workstation preferences become meaningful only when a verified companion capability owns them.

**Layout:** Two cards side-by-side: "طابعة الفواتير" and "طابعة الليبلات".

**For each printer card:**

| Element | Description |
|---|---|
| Print capability | Explains that the browser dialog lets the operator choose an installed printer |
| Status indicator | Browser-only: "تم فتح مربع الطباعة"; physical status only with a verified agent |
| "طلب طباعة تجريبية" button | Requests the browser print dialog; does not claim successful device output |
| "معلومات الطابعة" | Shown only when a verified companion agent returns it |

**Browser limitation notice:**
Display an informational banner:
> "اختيار الطابعة يتطلب طباعة مرة واحدة عبر مربع حوار الطباعة. يمكنك تثبيت مساعد الطباعة للحصول على تحكم أوسع."

See `04_PRINTING_AND_DEVICE_ARCHITECTURE.md` for the full printing architecture decision.

**States:**
- **Browser-only guidance:** `<EmptyState>`/info state explains how to choose a printer in the OS dialog.
- **Agent unavailable:** amber warning "لا تتوفر إمكانية متابعة حالة الطابعة من داخل المتصفح."

---

### 3.5 اختبار قارئ الباركود (Barcode Scanner Test)

**URL:** `/settings/scanner`  
**Goal:** Verify the raw input contract for a focused text field. This screen does not identify a scanner or certify barcode validity.

**Layout:** Single focused card, centered.

**Interaction:**
1. User clicks "ابدأ اختبار القارئ" button — a large text input field gets focus with a distinctive border.
2. User scans a known product barcode.
3. The scanned value appears in the field.
4. The UI displays the submitted raw text (in LTR `<BidiText>` wrapper), its character count, and whether submission occurred through the currently supported Enter action.
5. User can clear and scan again.

**Component composition:**
- `<BarcodeScanInput>` from `@/common/components/pharmacy/barcode-scan-input.tsx` — already in the design system.
- `<BidiText>` for the scanned value display.
- Results area uses `<Badge>` components with appropriate semantic colors.

**Warning cases displayed:**
- "لم يتم استلام أي إدخال — تأكد من توصيل القارئ وتركيز المؤشر داخل الحقل"
- "تم استلام النص كما أرسله الجهاز؛ لا يتم الحكم على نوع الباركود من هذه الشاشة"
- Do not warn that non-numeric text is malformed; product barcode rules belong to the owning future module.

**No backend call:** This screen is entirely frontend-only. No API is involved.

---

## 4. Shared Component Usage

| Component | Used in |
|---|---|
| `<DataTable>` | Not used in settings |
| `<Pagination>` | Not used in settings |
| `<Combobox>` | Label size and barcode symbology selectors |
| `<FormField>` | All form fields |
| `<FormSection>` | Grouping related fields |
| `<FormActions>` | Save button placement |
| `<Dialog>` | Receipt preview dialog |
| `<ConfirmDialog>` | Before discarding unsaved changes |
| `<Sheet>` | Mobile settings panel (future consideration) |
| `<EmptyState>` | When a required print capability is unavailable or guidance is needed |
| `<ErrorState>` | On API error |
| `<BarcodeScanInput>` | Scanner test screen |
| `<MoneyDisplay>` | Label preview price display |
| `<ExpiryBadge>` | Label preview expiry display |
| `<BidiText>` | Scanner value display, Latin printer names |
| `<Skeleton>` | Loading states |
| `<Badge>` | Scanner result indicators |
| `<KpiCard>` | Not used in settings |

---

## 5. Arabic RTL and Mixed-Direction Text Rules

| Content type | Handling |
|---|---|
| Arabic pharmacy names | Standard RTL text, no special treatment |
| Latin printer names (e.g., "HP LaserJet Pro M404n") | Wrap in `<BidiText>` or `dir="ltr"` |
| Barcode values (numeric/Latin) | `<BidiText>` or `<bdi dir="ltr">` |
| IP addresses | `dir="ltr"` inline |
| File paths | `dir="ltr"` |
| Numeric fields (copies, dimensions) | Standard numeric, no direction issue |
| Receipt/label preview | Rendered in RTL container; Latin text auto-corrects |

---

## 6. Unsaved Change Handling

- Track form dirty state using `react-hook-form`'s `formState.isDirty`.
- If the user navigates away from a dirty tab, show `<ConfirmDialog>` with:
  - Title: "هل تريد تجاهل التعديلات؟"
  - Message: "لديك تعديلات لم تُحفظ على إعدادات [اسم التبويب]. هل تريد المتابعة بدون حفظ؟"
  - Confirm: "تجاهل والمتابعة" (destructive variant)
  - Cancel: "إلغاء"
- Use React Router's `useBlocker` to intercept navigation.

---

## 7. Responsive and Accessibility Requirements

| Requirement | Specification |
|---|---|
| Mobile layout | Single-column stacked form; tabs collapse to a select/dropdown |
| Desktop layout | Two-column form for barcode tab (settings + preview); single column for other tabs |
| Keyboard navigation | All form fields, buttons, and tabs reachable via Tab key |
| Focus management | Tab switch must move focus to first field in the new tab |
| ARIA | Tabs use `role="tablist"`, `role="tab"`, `role="tabpanel"` |
| Screen reader | All `<FormField>` label associations verified; error messages linked via `aria-describedby` |
| Color contrast | All tokens from centralized `index.css` design system; no hardcoded colors |
| Touch targets | Minimum 44×44px for toggle and icon buttons |

---

## 8. Settings Tab Status Indicators

Each tab label shows an indicator:
- **Green dot** — Tab has been saved and configuration is valid.
- **Amber dot** — Tab has unsaved changes.
- **Red dot** — Tab contains a validation error.
- **Gray** — Tab not yet configured (first-run experience).

This provides a quick visual scan of configuration completeness across all tabs.
