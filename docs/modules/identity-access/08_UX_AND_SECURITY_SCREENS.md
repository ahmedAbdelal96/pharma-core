# 08 — Identity & Access: Security UX Architecture & Screen Specifications

**Implementation status:** The first approved security UX slice is implemented in `frontend/src/modules/identity/` using the shared RTL design system. Login, forced password change, account, sessions, users, roles/permissions, audit, forbidden, loading, empty, error, and retry states are live against the typed Identity APIs. The remaining POS-specific supervisor override workflow is intentionally not implemented.

**Document status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
**Owner:** Senior React/TypeScript Architect & Principal Product Designer
**Date:** 2026-11-18
**Applies to:** PharmaCore Frontend (`frontend/src/modules/identity/`), Layouts (`TopBar`, `Sidebar`), Shared UI Foundation (`@/common/components`)

---

## 1. Scope & Design Philosophy

The user experience for Identity and Access Management in PharmaCore must balance **rigorous security controls** with the **rapid, high-stress reality of daily pharmacy operations**.

Key design tenets:
- **Arabic-First & RTL-Native:** All user-facing microcopy, buttons, status badges, and feedback messages use authentic Egyptian pharmacy terminology. No awkward machine-translated phrasing.
- **Bi-Directional Safety (`<BidiText>`):** Usernames, alphanumeric codes, IP addresses, session hashes, and timestamps are rendered safely in LTR within the RTL layout using the platform's `<BidiText>` component to prevent visual scrambling.
- **Zero Information Leakage:** Authentication failures never disclose whether a username exists or whether a password was wrong.
- **Strict Component Reusability:** Every screen is composed exclusively from `@/common/components` primitives (`<DataTable>`, `<FilterBar>`, `<FormField>`, `<DetailDrawer>`, `<ConfirmDialog>`, `<Badge>`, etc.). No raw HTML tables or custom uncontrolled inputs.
- **Physical Shared Workstation Context:** Pharmacies frequently operate on shared POS terminals. UI must feature clear active-user indicators, rapid shift handovers, and automatic inactivity timeouts.

---

## 2. Navigation Architecture & Route Hierarchy

Identity routes integrate seamlessly into the platform's collapsible sidebar layout under the **"الإعدادات والمنصة"** (Platform & Settings) navigation group:

```
frontend/src/
├── app/
│   ├── layouts/
│   │   ├── TopBar.tsx           # User profile menu, active pharmacy badge, lock screen button
│   │   └── Sidebar.tsx          # Dynamic role-filtered navigation items
│   └── routes/
│       ├── publicRoutes.tsx     # /login, /unauthorized
│       └── protectedRoutes.tsx  # /identity/*
```

### Route Table

| Path | Screen Name (Arabic) | Required Permission | Layout | Purpose |
|---|---|---|---|---|
| `/login` | تسجيل الدخول | Public (anonymous) | Auth Layout | Secure shift login |
| `/identity/me` | ملفي الشخصي | Authenticated | Main Shell | View current user profile and active permissions |
| `/identity/me/password` | تغيير كلمة المرور | Authenticated | Main Shell | Self-service password change |
| `/identity/users` | إدارة المستخدمين | `identity.users.view` | Main Shell | Search, filter, and manage staff accounts |
| `/identity/users/new` | إضافة مستخدم جديد | `identity.users.create` | Main Shell | Provision user account & link to employee |
| `/identity/users/:id` | تفاصيل وتصاريح المستخدم | `identity.users.view` | Main Shell | View account, assign roles, view audit |
| `/identity/roles` | الأدوار والصلاحيات | `identity.roles.view` | Main Shell | Inspect built-in roles & permission catalog |
| `/identity/sessions` | الجلسات والأجهزة النشطة | `identity.sessions.view` | Main Shell | Monitor terminals & force logout remote sessions |
| `/identity/audit` | سجل الأمان والرقابة | `identity.audit.view` | Main Shell | Search security event trail & access logs |

---

## 3. Screen Specifications & Wireframes

### 3.1 Screen: Login Page (`/login`)

```
+-----------------------------------------------------------------------+
|                                                                       |
|                         [ PharmaCore Logo ]                           |
|                    نظام إدارة وتشغيل الصيدليات                        |
|                                                                       |
|   +---------------------------------------------------------------+   |
|   |                       تسجيل الدخول للمنظومة                   |   |
|   |           أدخل بيانات حسابك المعتمد لبدء وردية العمل          |   |
|   |                                                               |   |
|   |   اسم المستخدم *                                              |   |
|   |   [  ahmed.sayed                                      ]       |   |
|   |                                                               |   |
|   |   كلمة المرور *                                               |   |
|   |   [  ••••••••••••••••                               (👁) ]    |   |
|   |                                                               |   |
|   |   [!] تنبيه: كلمة المرور غير صحيحة، تبقى 3 محاولات قبل الحظر  |   |
|   |                                                               |   |
|   |   [             تسجيل الدخول  [Enter]             ]           |   |
|   |                                                               |   |
|   +---------------------------------------------------------------+   |
|                                                                       |
|   للصيانة الفنية والدعم الداخلي، تواصل مع المشغل التقني للصيدلية      |
|                                                                       |
+-----------------------------------------------------------------------+
```

* **Interaction & Safety Rules:**
  - Autofocus on `username` input upon page load.
  - Pressing `Enter` in either field submits the form.
  - Submitting sets button to loading state with `<Spinner>` and disables inputs.
  - If locked, an alert appears: `"تم حظر الحساب مؤقتاً لتكرار المحاولات الخاطئة. يرجى المحاولة بعد [14] دقيقة أو مراجعة إدارة الصيدلية."`
  - No "تذكرني" (Remember Me) checkbox — shared cashier workstations must not retain persistent local authentication.

---

### 3.2 Screen: User Management List (`/identity/users`)

```
+----------------------------------------------------------------------------------------------------------+
|  الرئيسية > المنصة والنظام > إدارة المستخدمين                                                            |
|                                                                                                          |
|  [H1] إدارة المستخدمين وحسابات الوصول                           [+ إضافة مستخدم جديد]                    |
|  متابعة وتعيين صلاحيات وأدوار طاقم العمل بالصيدلية                                                       |
|                                                                                                          |
|  +----------------------------------------------------------------------------------------------------+  |
|  | [🔍 بحث بالاسم أو اسم المستخدم...]   [الحالة: الكل ▼]   [الدور: الكل ▼]   [الموظف المرتبط: الكل ▼]   |  |
|  +----------------------------------------------------------------------------------------------------+  |
|                                                                                                          |
|  +----------------------------------------------------------------------------------------------------+  |
|  | المستخدم              | اسم المستخدم      | الدور الأساسي     | الموظف المرتبط | الحالة   | إجراءات    |  |
|  |-----------------------|-------------------|-------------------|----------------|----------|------------|  |
|  | د. أحمد عبدالعال      | ahmed.abdelal     | [مالك الصيدلية]   | د. أحمد عبدالعال| [نشط]    | [⚙ تفاصيل] |  |
|  | د. مروة محمود         | marwa.m           | [مدير الصيدلية]   | د. مروة محمود  | [نشط]    | [⚙ تفاصيل] |  |
|  | محمد علي حسن          | m.ali             | [كاشير]           | محمد علي حسن   | [نشط]    | [⚙ تفاصيل] |  |
|  | سارة إبراهيم          | sara.ibrahim      | [صيدلي وردية]     | سارة إبراهيم   | [محظور]  | [⚙ تفاصيل] |  |
|  | مصطفى كمال (مؤقت)     | m.kamal           | [مراقب مخزون]     | --             | [معطل]   | [⚙ تفاصيل] |  |
|  +----------------------------------------------------------------------------------------------------+  |
|  عرض 1 إلى 5 من أصل 5 مستخدمين                                                [السابق] [1] [التالي]      |
+----------------------------------------------------------------------------------------------------------+
```

* **Component Mapping:**
  - Search & Filters: `<FilterBar>`, `<SearchField>`, `<Combobox>`.
  - Grid: `<DataTable>` with sorting on `display_name`, `username`, and `last_login`.
  - Badges: `<Badge variant="success">نشط</Badge>`, `<Badge variant="destructive">محظور</Badge>`, `<Badge variant="neutral">معطل</Badge>`.
  - Action Button: Opens `<DetailDrawer>` for the selected user.

---

### 3.3 Screen: User Details Drawer (`/identity/users/:id`)

When clicking `[⚙ تفاصيل]`, a `<DetailDrawer>` slides out from the left (in RTL layout) containing 4 tabs:

```
+-----------------------------------------------------------------------------+
| [X] تفاصيل الحساب: د. مروة محمود (marwa.m)                       [حفظ التعديلات] |
|-----------------------------------------------------------------------------|
| [بيانات الحساب]  |  [الأدوار والصلاحيات]  |  [الجلسات النشطة]  |  [سجل الأمان]  |
|-----------------------------------------------------------------------------|
|                                                                             |
|  الأدوار المخصصة للمستخدم:                                                   |
|  [x] مدير الصيدلية (Pharmacy Manager)                                       |
|  [ ] كاشير (Cashier)                                                        |
|  [ ] مسؤول مشتريات (Purchasing Officer)                                     |
|                                                                             |
|  الصلاحيات المباشرة الاستثنائية (Direct Overrides):                          |
|  +-----------------------------------------------------------------------+  |
|  | الصلاحية                      | النوع       | السبب             | إجراء |  |
|  |-------------------------------|-------------|-------------------|-------|  |
|  | sales.discount.privileged     | [منح إضافي] | تصريح بالخصم الخاص| [حذف] |  |
|  | inventory.reconcile           | [حجب صريح]  | بقرار المالك      | [حذف] |  |
|  +-----------------------------------------------------------------------+  |
|  [+ إضافة استثناء صلاحية]                                                   |
|                                                                             |
|  إجراءات الحساب الحساسة:                                                    |
|  [ إعادة تعيين كلمة المرور ]   [ إنهاء كافة الجلسات ]   [ تعطيل الحساب ]     |
|                                                                             |
+-----------------------------------------------------------------------------+
```

* **Interactive Elements:**
  - Modifying roles triggers the privilege escalation verification rule.
  - Clicking "تعطيل الحساب" triggers `<ConfirmDialog>` with warning: `"سيؤدي هذا إلى إنهاء كافة الجلسات النشطة فوراً ومنع المستخدم من تسجيل الدخول. ستبقى السجلات التاريخية للمبيعات والمشتريات منسوبة للمستخدم."`

---

### 3.4 Screen: User Creation Form (`/identity/users/new`)

A clean multi-section form using `<FormSection>` and `<FormField>`:

```
+----------------------------------------------------------------------------------------------------+
| الرئيسية > إدارة المستخدمين > إضافة مستخدم جديد                                                    |
|                                                                                                    |
| [H1] إنشاء حساب وصول جديد                                                                          |
|                                                                                                    |
| +--- 1. بيانات الحساب والتعريف ------------------------------------------------------------------+ |
| |  الاسم الظاهر باللغة العربية *            اسم المستخدم بالإنجليزية *                            | |
| |  [د. حسام الدين خالد                 ]    [hossam.khaled                       ]                 | |
| |                                                                                                | |
| |  الموظف المرتبط في المنظومة (اختياري)     البريد الإلكتروني للإشعارات (اختياري)                | |
| |  [اختر موظف من السجلات...       ▼]        [hossam@example.com                  ]                 | |
| +------------------------------------------------------------------------------------------------+ |
|                                                                                                    |
| +--- 2. الدور والصلاحيات الأولية ----------------------------------------------------------------+ |
| |  الدور الأساسي *                                                                               | |
| |  (o) صيدلي وردية (Pharmacist)    ( ) كاشير (Cashier)    ( ) مسؤول مشتريات (Purchasing)         | |
| +------------------------------------------------------------------------------------------------+ |
|                                                                                                    |
| +--- 3. كلمة المرور والتسليم --------------------------------------------------------------------+ |
| |  [i] سيتم توليد كلمة مرور مؤقتة عشوائية آمنة. يلتزم المستخدم بتغييرها فور الدخول الأول.       | |
| +------------------------------------------------------------------------------------------------+ |
|                                                                                                    |
| [ إلغاء ]                                                       [ حفظ وإنشاء الحساب ]             |
+----------------------------------------------------------------------------------------------------+
```

* **Post-Creation Dialog:**
  - Upon successful creation, a modal pops up displaying the generated temporary password in a monospaced `<BidiText>` box with a one-click `[نسخ]` button.
  - Message: `"يرجى تسليم كلمة المرور للموظف شخصياً. لن تظهر كلمة المرور مرة أخرى في النظام."`

---

### 3.5 Screen: Active Sessions Dashboard (`/identity/sessions`)

```
+----------------------------------------------------------------------------------------------------+
| [H1] الجلسات والأجهزة النشطة                                     [تحديث القائمة 🔄]                |
| الأجهزة ونقاط البيع المتصلة حالياً بالمنظومة                                                      |
|                                                                                                    |
| +------------------------------------------------------------------------------------------------+ |
| | المستخدم       | جهاز العمل         | عنوان IP      | وقت بدء الجلسة | آخر نشاط      | إجراء     | |
| |----------------|--------------------|---------------|----------------|---------------|-----------| |
| | د. أحمد عبدالعال| POS-TERMINAL-01   | 192.168.1.15  | 08:30 ص        | منذ دقيقة     | [إنهاء]   | |
| | محمد علي حسن   | POS-TERMINAL-02    | 192.168.1.16  | 09:00 ص        | منذ 4 دقائق   | [إنهاء]   | |
| | د. مروة محمود  | OFFICE-DESKTOP     | 192.168.1.20  | أمس 04:15 م    | منذ ساعتين ⚠️ | [إنهاء 🚫]| |
| +------------------------------------------------------------------------------------------------+ |
| [! إنهاء كافة الجلسات النشطة عدا جلستي الحالية ]                                                   |
+----------------------------------------------------------------------------------------------------+
```

---

### 3.6 Screen: Security Audit Trail (`/identity/audit`)

```
+----------------------------------------------------------------------------------------------------+
| [H1] سجل الأمان والرقابة (Security Audit Log)                     [تصدير السجل 📄]                |
| السجل غير القابل للتعديل لكافة أحداث الدخول وتعديلات الصلاحيات                                    |
|                                                                                                    |
| +------------------------------------------------------------------------------------------------+ |
| | [نوع الحدث: الكل ▼]   [المستخدم الفاعل: الكل ▼]   [من تاريخ: 2026-11-01]  [إلى: 2026-11-18]   | |
| +------------------------------------------------------------------------------------------------+ |
|                                                                                                    |
| +------------------------------------------------------------------------------------------------+ |
| | التاريخ والوقت      | نوع الحدث            | المستخدم الفاعل | المستهدف       | تفاصيل الحدث     | |
| |---------------------|----------------------|-----------------|----------------|------------------| |
| | 18/11/2026 13:45:10 | تعديل أدوار          | د. أحمد عبدالعال | محمد علي حسن   | إضافة دور كاشير  | |
| | 18/11/2026 12:10:04 | تسجيل دخول ناجح      | د. مروة محمود   | د. مروة محمود  | جهاز المكتب      | |
| | 18/11/2026 11:32:15 | محاولة فاشلة         | --              | ahmed.sayed    | كلمة مرور خاطئة  | |
| | 18/11/2026 09:15:00 | إعادة تعيين كلمة مرور| د. أحمد عبدالعال | سارة إبراهيم   | كود مؤقت معتمد   | |
| +------------------------------------------------------------------------------------------------+ |
+----------------------------------------------------------------------------------------------------+
```

---

### 3.7 Screen: Supervisor Authorization Dialog (In-Process Override)

Reusable modal invoked in Sales POS or Cashier flows:

```
+---------------------------------------------------------------+
| [🔒] يتطلب هذا الإجراء اعتماد المشرف المسؤول                   |
|---------------------------------------------------------------|
| تم طلب: تطبيق خصم خاص بقيمة 20% على الفاتورة رقم #10492       |
| الحد الأقصى لصلاحيتك الحالية: 5% فقط                           |
|                                                               |
| اسم مستخدم المشرف:                                            |
| [  dr.marwa                                            ]      |
|                                                               |
| كلمة مرور المشرف:                                             |
| [  ••••••••••••••••                                    ]      |
|                                                               |
| [ إلغاء العملية ]                       [ اعتماد وتمرير الخصم ]|
+---------------------------------------------------------------+
```

---

## 4. Security UX & Interaction Patterns

### 4.1 Session Timeout Warning Modal
When an authenticated session is within 2 minutes of expiration, an overlay dialog appears with an audible chime and countdown:
> **"ستنتهي جلستك خلال 01:45 دقيقة لعدم وجود نشاط. هل ترغب في الاستمرار بالعمل؟"**
> `[تسجيل الخروج الآن]` `[تمديد الجلسة والمتابعة]`

Clicking "تمديد الجلسة" issues a keep-alive `POST /api/auth/refresh-session` request to reset `expires_at_utc`.

### 4.2 Handling 401 vs 403 States
* **401 Unauthorized:** Occurs when the session cookie is missing, expired, or revoked. The application silently preserves the user's current route in `sessionStorage.redirectUrl` and navigates immediately to `/login`. Upon successful login, the user is redirected back to where they were.
* **403 Forbidden:** Occurs when an authenticated user attempts to access an endpoint or page without the required permission. The screen renders `<ErrorState>`:
  > **"غير مصرح لك بالوصول (403)"**
  > *"ليس لديك الصلاحية الكافية لعرض هذه الشاشة أو تنفيذ هذا الإجراء (`sales.cancel`). إذا كنت بحاجة لهذا التصريح، تواصل مع مدير الصيدلية."*
  > `[العودة للشاشة السابقة]` `[الذهاب للرئيسية]`

### 4.3 Sensitive Field Masking
In employee listings and customer balances, sensitive fields (e.g., National ID `card_id`, basic salary, telephone numbers) render as `••••••••1234` by default. If the user possesses `employees.sensitive.view` or `customers.contact.view`, an eye icon `(👁)` is displayed allowing on-demand unmasking.

### 4.4 Keyboard Accessibility
All Identity screens support standard pharmacy POS shortcuts:
* `F9` / `Ctrl+Enter`: Save / Submit form.
* `Esc`: Close drawers and dialogs.
* `Tab` / `Shift+Tab`: Logical RTL field tab-navigation.
