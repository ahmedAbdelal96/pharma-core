# PharmaCore — Authorization & Permission Catalog

> **Document status:** REVIEWED DESIGN — PROPOSED CATALOG; OWNER APPROVAL REQUIRED
> **Version:** 1.0.0
> **Scope:** Platform-wide — all modules
> **Maintainer:** Identity & Access module owner
> **Last updated:** 2026-11-18

---

## 1. Purpose and Scope

This document is the single source of truth for every permission code recognised by the PharmaCore authorization engine. It defines:

- The machine-readable permission code format and naming convention
- The complete, enumerated permission catalog grouped by module
- Sensitivity classifications and their meaning
- The relationship between roles and direct grants
- Privilege-escalation rules
- Scope dimensions (current and future)
- Extensibility policy

> [!IMPORTANT]
> **No permission is derived from, or implied by, any legacy `EMP_CONTROL` flag.**
> Legacy control flags are archived in `legacy_control_flags JSONB` for reference only. Mapping legacy flags to modern permissions requires explicit written approval from the product owner and architecture lead, one flag at a time. The default for every legacy flag is **NO permission granted**.

---

## 2. Permission Code Format

```
MODULE.RESOURCE.ACTION
MODULE.ACTION
```

| Segment | Rules |
|---------|-------|
| `MODULE` | Lowercase noun — the owning platform module (`sales`, `inventory`, `identity`, …) |
| `RESOURCE` | Lowercase noun — the specific resource or sub-area within the module; it is omitted only for a reviewed module-level capability |
| `ACTION` | Lowercase verb or verb-noun — the operation (`view`, `edit`, `create`, `delete`, `assign`, …) |

Most codes use three segments. A reviewed compact two-segment code is canonical when the module-level resource is unambiguous; compact codes are not aliases. Codes are **case-insensitive in the database** but stored and checked in lowercase. Codes are stable — once published they are never renamed; a new code is added and the old one deprecated with a migration.

**Examples:**
```
sales.pos.access
inventory.stock.adjust
identity.permissions.assign
cash.adjustment.approve
products.create
```

---

## 3. Sensitivity Classifications

| Level | Code | Meaning | Examples |
|-------|------|---------|---------|
| Low | `LOW` | Operational read access with no meaningful risk of harm. Any authenticated staff member can hold this. | View product catalog, access POS |
| Medium | `MEDIUM` | Write or structural access that affects data quality or configuration. Restricted to trained staff. | Edit product data, view employee details |
| High | `HIGH` | Financial impact, personally identifiable data, or reversible but significant operational impact. Requires explicit approval. | Adjust stock, record payment, view salary |
| Critical | `CRITICAL` | System-wide effect or irreversible action. Must be held by the fewest users possible; always audit-logged. | Assign permissions, initiate legacy import, authorize cutover |

---

## 4. Permission Catalog

Each entry:

| Column | Description |
|--------|-------------|
| **Code** | Machine-readable, stable identifier |
| **Arabic Label** | UI display name in Egyptian pharmacy terminology |
| **Description** | English description for developer and audit use |
| **Sensitivity** | LOW / MEDIUM / HIGH / CRITICAL |

---

### 4.1 Platform & System Settings (`PLATFORM` / `SETTINGS`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `platform.status.view` | عرض حالة النظام | View system health, version, and operational status dashboard | LOW |
| `platform.database-identity.view` | عرض هوية قاعدة الاختبار المحلية | View the local development database identity for diagnostics; never exposes production credentials | CRITICAL |
| `settings.profile.view` | عرض بيانات الصيدلية | View pharmacy registration name, license, and contact data | LOW |
| `settings.profile.edit` | تعديل بيانات الصيدلية | Edit pharmacy name, license number, address, and contact info | MEDIUM |
| `settings.printing.edit` | ضبط إعدادات الطباعة | Configure receipt and label printer settings | MEDIUM |
| `settings.barcode.edit` | ضبط إعدادات الباركود | Configure barcode format and scanner behavior | MEDIUM |
| `settings.operational.edit` | ضبط الإعدادات التشغيلية | Edit operational rules: shift hours, discount ceiling, credit limits | MEDIUM |
| `settings.admin.manage` | إدارة الإعداد والتهيئة | Full system configuration management, feature flags, and environment settings | CRITICAL |
| `platform.acceptance.view` | عرض قبول التشغيل الميداني | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `platform.acceptance.manage` | اعتماد قبول التشغيل الميداني | Catalog permission; backend authorization is authoritative and missing permission denies access | CRITICAL |

**Module total: 10**

---

### 4.2 Identity & Access (`IDENTITY`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `identity.users.view` | عرض قائمة المستخدمين | List and search user accounts | MEDIUM |
| `identity.users.create` | إنشاء حساب مستخدم | Create a new user account linked to an employee | HIGH |
| `identity.users.disable` | تعطيل حساب مستخدم | Disable an active user account (soft lock) | HIGH |
| `identity.users.unlock` | رفع الحظر عن حساب | Unlock a user account blocked after failed login attempts | HIGH |
| `identity.roles.view` | عرض الأدوار | View available system and custom roles and their permission sets | MEDIUM |
| `identity.roles.assign` | تعيين دور لمستخدم | Assign or remove a role from a user (subject to escalation rule) | HIGH |
| `identity.permissions.view` | عرض الصلاحيات | View the full permission catalog and effective permissions for any user | MEDIUM |
| `identity.permissions.assign` | تعيين صلاحية مباشرة | Grant or deny a direct permission override to a user | CRITICAL |
| `identity.sessions.view` | عرض الجلسات النشطة | View currently active user sessions | MEDIUM |
| `identity.sessions.revoke` | إنهاء جلسة مستخدم | Forcibly invalidate a user's active session token | HIGH |
| `identity.audit.view` | عرض سجل الأمان | View the security audit log (login events, permission changes) | HIGH |
| `identity.passwords.reset` | إعادة تعيين كلمة مرور | Reset another user's password and force change on next login | HIGH |

**Module total: 12**

---

### 4.3 Employees (`EMPLOYEES`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `employees.list.view` | عرض قائمة الموظفين | View the list of employees (name, job title, status) | LOW |
| `employees.detail.view` | عرض بيانات موظف | View full employee profile excluding sensitive personal/financial fields | MEDIUM |
| `employees.sensitive.view` | عرض البيانات الحساسة (مرتب، هوية) | View salary, national ID, card details, and financial arrangements | HIGH |
| `employees.create` | إضافة موظف جديد | Add a new employee record | MEDIUM |
| `employees.edit` | تعديل بيانات موظف | Edit non-sensitive employee data (name, contact, job) | MEDIUM |
| `employees.retire` | إنهاء خدمة موظف | Mark an employee as terminated and deactivate their user account | HIGH |
| `employees.salary.view` | عرض الرواتب ومستحقاتها | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `employees.salary.manage` | تعديل الراتب الشهري وتجهيز استحقاقاته | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `employees.salary.pay` | صرف راتب موظف | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |

**Module total: 9**

---

### 4.4 Products Catalog (`PRODUCTS`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `products.catalog.view` | عرض الأصناف | Browse and search the product/medicine catalog | LOW |
| `products.create` | إضافة صنف | Add a new product to the catalog | MEDIUM |
| `products.edit` | تعديل بيانات صنف | Edit product name, description, unit, barcode, and category | MEDIUM |
| `products.prices.edit` | تعديل الأسعار | Modify سعر الجمهور (retail) and سعر الشراء (purchase) prices | HIGH |
| `products.delete` | حذف صنف | Delete or archive a product from the catalog | HIGH |
| `products.import` | استيراد الأصناف | Bulk-import products from an external file | HIGH |
| `products.barcode.manage` | إدارة الباركود | Assign, reassign, or generate barcodes for products | MEDIUM |
| `products.packaging.view` | عرض تعريف العبوة | View the explicit unit and packaging definition for a product | LOW |
| `products.packaging.edit` | تعديل تعريف العبوة | Create and edit a draft packaging definition without changing stock | MEDIUM |
| `products.packaging.approve` | اعتماد تعريف العبوة | Approve one versioned packaging definition for operational readers | HIGH |
| `products.packaging.history.view` | عرض تاريخ تعريف العبوة | View packaging definition versions and approval history | MEDIUM |

**Module total: 11**

---

### 4.5 Inventory (`INVENTORY`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `inventory.stock.view` | عرض المخزون | View current stock levels, batch (رقم التشغيلة), and expiry (تاريخ الصلاحية) | LOW |
| `inventory.stock.adjust` | تعديل الكميات | Manually adjust stock quantities with a reason note | HIGH |
| `inventory.purchase.receive` | ترحيل استلام مشتريات معتمد | Post an approved purchase receipt into inventory through the purchases boundary | HIGH |
| `inventory.purchase.return` | ترحيل مرتجع مشتريات معتمد | Post an approved purchase return into inventory through the purchases boundary | HIGH |
| `inventory.count.view` | عرض جرد المخزون | View scheduled and completed stock counts | MEDIUM |
| `inventory.count.perform` | تنفيذ جرد | Perform a physical stock count session | HIGH |
| `inventory.transfer.create` | تحويل بين المخازن | Create inter-store stock transfer (Phase 2) | HIGH |
| `inventory.history.view` | عرض تاريخ المخزون | View stock movement history for a product or batch | MEDIUM |
| `inventory.reconcile` | مراجعة وتسوية المخزون | Review and post inventory reconciliation adjustments | HIGH |
| `inventory.stores.view` | عرض المخازن | View store-location evidence and lifecycle state | LOW |
| `inventory.stores.manage` | إدارة المخازن | Create and manage store-location drafts | MEDIUM |
| `inventory.opening.prepare` | تجهيز رصيد البداية | Prepare an opening-baseline draft without posting stock | HIGH |
| `inventory.opening.approve` | اعتماد رصيد البداية | Request opening-baseline approval; unresolved policy gates still block activation | CRITICAL |
| `inventory.shortage.view` | عرض النواقص | Catalog permission; backend authorization is authoritative and missing permission denies access | LOW |
| `inventory.shortage.create` | تسجيل صنف ناقص | Catalog permission; backend authorization is authoritative and missing permission denies access | LOW |
| `inventory.shortage.manage` | تسوية النواقص | Catalog permission; backend authorization is authoritative and missing permission denies access | MEDIUM |
| `inventory.minimum-stock.manage` | تحديد حدود المخزون | Catalog permission; backend authorization is authoritative and missing permission denies access | MEDIUM |
| `inventory.cost.review` | مراجعة واعتماد تكلفة رصيد البداية | Catalog permission; backend authorization is authoritative and missing permission denies access | CRITICAL |

**Module total: 18**

---

### 4.6 Purchases (`PURCHASES`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `purchases.view` | عرض المشتريات | View purchase invoices and order history | LOW |
| `purchases.create` | إنشاء فاتورة شراء | Create a draft purchase invoice | MEDIUM |
| `purchases.edit` | تعديل فاتورة شراء | Edit a draft purchase invoice before posting | MEDIUM |
| `purchases.cancel` | إلغاء فاتورة شراء قبل الترحيل | Cancel a purchase invoice before it is posted | HIGH |
| `purchases.review` | مراجعة فاتورة شراء | Submit or review a purchase invoice before approval | MEDIUM |
| `purchases.approve` | اعتماد فاتورة شراء | Approve a purchase invoice for receiving | HIGH |
| `purchases.receive` | استلام مشتريات وترحيلها للمخزون | Receive an approved purchase and post its inventory effect | HIGH |
| `purchases.post` | ترحيل فاتورة شراء | Post (commit) a purchase invoice to inventory and financials | HIGH |
| `purchases.return` | مرتجع مشتريات | Create a purchase return (مرتجع مشتريات) | HIGH |
| `purchases.recovery` | إعادة محاولة ترحيل مشتريات متعثرة | Retry a failed purchase-receipt posting after the documented recovery gate | HIGH |
| `purchases.audit.view` | عرض سجل المشتريات | View purchase audit and posting history | HIGH |
| `purchases.financial.view` | عرض البيانات المالية للمورد | View supplier balances, credit terms, and payment history | HIGH |

**Module total: 12**

---

### 4.7 Suppliers (`SUPPLIERS`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `suppliers.view` | عرض الموردين | View distribution companies and supplier records | LOW |
| `suppliers.create` | إضافة مورد | Add a supplier or distribution company record | MEDIUM |
| `suppliers.edit` | تعديل مورد | Edit supplier master data | MEDIUM |
| `suppliers.associations.view` | عرض أصناف المورد | View supplier-product associations | LOW |
| `suppliers.associations.edit` | إدارة أصناف المورد | Create or edit supplier-product associations | MEDIUM |

**Module total: 5**

---

### 4.8 Sales / POS (`SALES`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `sales.pos.access` | الوصول لنقطة البيع | Open and operate the POS terminal | LOW |
| `sales.create` | إنشاء فاتورة بيع | Create a new sale invoice | LOW |
| `sales.confirm` | تأكيد وإتمام البيع | Confirm and complete a sale (commit stock reduction) | LOW |
| `sales.recovery.resolve` | تحرير عملية بيع غير محسومة بعد المراجعة | Resolve an escalated checkout attempt only after the recovery review window | HIGH |
| `sales.discount.standard` | خصم ضمن الحد المسموح | Apply a discount within the configured maximum discount ceiling | LOW |
| `sales.discount.privileged` | خصم استثنائي | Apply a discount exceeding the standard ceiling | HIGH |
| `sales.cancel` | إلغاء فاتورة | Cancel a posted sale invoice | HIGH |
| `sales.return` | مرتجع مبيعات | Process a sales return (مرتجع مبيعات) | HIGH |
| `sales.return.others` | مرتجع مبيعات أي موظف | Process a sales return for another employee sale | HIGH |
| `sales.receipt.reprint` | إعادة طباعة فاتورة | Reprint a past sale receipt | MEDIUM |
| `sales.price.override` | تغيير سعر البيع | Override the standard سعر الجمهور on a line item | HIGH |

**Module total: 11**

---

### 4.9 Customers (`CUSTOMERS`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `customers.view` | عرض العملاء | View the customer list and basic profile | LOW |
| `customers.create` | إضافة عميل | Add a new customer record | MEDIUM |
| `customers.edit` | تعديل بيانات عميل | Edit customer name, address, and category | MEDIUM |
| `customers.contact.view` | عرض بيانات التواصل الخاصة | View customer mobile number and private contact details | HIGH |
| `customers.financial.view` | عرض الرصيد والمعاملات المالية | View customer balance, credit limit, and transaction history | HIGH |
| `customers.duplicates.review` | مراجعة التكرارات | Review and merge duplicate customer records | MEDIUM |

**Module total: 6**

---

### 4.10 Cash & Financial (`CASH`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `cash.summary.view` | عرض ملخص مالي | View daily/periodic financial summary | HIGH |
| `cash.payment.record` | تسجيل دفعة | Record a customer or supplier payment | HIGH |
| `cash.payment.confirm` | تأكيد دفعة | Confirm and post a recorded payment | HIGH |
| `cash.refund` | استرداد مبلغ | Process a cash or credit refund | HIGH |
| `cash.movement.record` | تسجيل حركة نقدية | Record a petty cash movement (income/expense) | HIGH |
| `cash.adjustment.approve` | اعتماد تسوية مالية | Approve a financial adjustment or write-off | CRITICAL |
| `cash.balances.view` | عرض أرصدة العملاء والموردين | View outstanding balances for customers and suppliers | HIGH |
| `cash.reconcile` | مراجعة المطابقة المالية | Perform end-of-day cash reconciliation | HIGH |
| `cash.shift.close` | تقفيل الوردية | Close the current shift (تقفيل الوردية) and lock its records | HIGH |
| `cash.owner-capital.manage` | تسجيل رأس مال المالك وسحوباته | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.account.manage` | إدارة الحسابات المالية | Catalog permission; backend authorization is authoritative and missing permission denies access | CRITICAL |
| `cash.payment-fee.manage` | إدارة رسوم الدفع | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.payment-fee.override` | تجاوز رسوم الدفع | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.shift.open` | فتح وردية خزنة | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.shift.review` | مراجعة فرق الوردية | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.expense.category.manage` | إدارة تصنيفات المصروفات | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.expense.record` | تسجيل مصروف | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.expense.post` | ترحيل مصروف | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.expense.reverse` | عكس مصروف مرحل | Catalog permission; backend authorization is authoritative and missing permission denies access | CRITICAL |
| `cash.income.record` | تسجيل إيراد آخر | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.income.post` | ترحيل إيراد آخر | Catalog permission; backend authorization is authoritative and missing permission denies access | HIGH |
| `cash.income.reverse` | عكس إيراد آخر | Catalog permission; backend authorization is authoritative and missing permission denies access | CRITICAL |
| `cash.recurring.manage` | إدارة تذكيرات المصروفات الدورية | Catalog permission; backend authorization is authoritative and missing permission denies access | MEDIUM |

**Module total: 23**

---

### 4.11 Reports (`REPORTS`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `reports.operational.view` | تقارير تشغيلية | View operational reports: sales, inventory movement, purchase orders | MEDIUM |
| `reports.financial.view` | تقارير مالية | View financial reports: revenue, profit, supplier/customer balances | HIGH |
| `reports.employee.view` | تقارير نشاط الموظفين | View employee activity and performance reports | HIGH |
| `reports.export.standard` | تصدير تقارير | Export standard operational reports to PDF or Excel | MEDIUM |
| `reports.export.sensitive` | تصدير بيانات حساسة | Export reports containing financial, salary, or PII data | CRITICAL |
| `reports.migration.view` | عرض تقارير الاستيراد | View legacy data import and reconciliation reports | MEDIUM |
| `reports.cost.view` | عرض تكلفة المخزون والربحية التشغيلية | Catalog permission; backend authorization is authoritative and missing permission denies access | CRITICAL |
| `reports.owner-alerts.view` | عرض تنبيهات مالك الصيدلية | Catalog permission; backend authorization is authoritative and missing permission denies access | CRITICAL |

**Module total: 8**

---

### 4.12 Legacy Import (`LEGACY`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `legacy.staging.view` | عرض بيانات الاستيراد المرحلي | View staged records in the legacy import staging tables | MEDIUM |
| `legacy.import.initiate` | بدء استيراد معتمد | Initiate an approved legacy data import batch | CRITICAL |
| `legacy.rejects.review` | مراجعة السجلات المرفوضة | Review and annotate records rejected during import validation | MEDIUM |
| `legacy.mappings.approve` | اعتماد تعيينات الاستيراد | Approve field and category mapping decisions before import | CRITICAL |
| `legacy.cutover.authorize` | تخويل التحويل النهائي | Authorize the final cutover from legacy system (irreversible) | CRITICAL |

**Module total: 5**

---

### 4.13 Duplicate Cleanup (`DUPLICATES`)

| Code | Arabic Label | Description | Sensitivity |
|------|-------------|-------------|-------------|
| `duplicates.review` | مراجعة الأصناف والعملاء والموردين المكررين | Owner-reviewed duplicate cleanup; no automatic merge | HIGH |
| `duplicates.merge` | دمج السجلات المكررة | Owner-reviewed duplicate cleanup; no automatic merge | CRITICAL |

**Module total: 2**

---

## 5. Permission Count Summary

| Module | Count |
|--------|-------|
| Platform & Settings | 10 |
| Identity & Access | 12 |
| Employees | 9 |
| Products Catalog | 11 |
| Inventory | 18 |
| Purchases | 12 |
| Suppliers | 5 |
| Sales / POS | 11 |
| Customers | 6 |
| Cash & Financial | 23 |
| Reports | 8 |
| Legacy Import | 5 |
| Duplicate Cleanup | 2 |
| **TOTAL** | **132** |

### 5.1 Reconciliation result — 2026-11-18

The canonical table contains **132 rows and 132 unique codes**. The earlier count of 58 was a validation defect: the old parser counted only three-segment codes and omitted legitimate reviewed compact module-level codes. Packaging history uses an explicit four-segment permission code. Inventory foundation, purchase workflow, supplier management, and local database diagnostics are cataloged explicitly. There are no duplicate canonical rows.

The derived module totals are maintained by `scripts/check-permission-catalog.ps1` against `IdentityCatalog.cs`; the summary combined Platform & Settings total includes both prefixes.

Catalog membership is not role approval. The role documents currently reference 54 unique catalog capabilities across 90 table assignment rows (43 unique three-segment capabilities across 74 three-segment rows, plus 11 compact capabilities across 16 compact rows). The remaining catalog capabilities remain proposed, deferred, direct-only, or owner-gated according to their descriptions and the role review. `legacy.cutover.authorize` is cataloged but never included in a built-in role. No permission is created for an alias merely because it appears in a historical document.

---

## 6. Authorization Model

### 6.1 Effective Permission Resolution

A user's effective permission set is computed as follows (in precedence order):

```
1. Direct DENY on user    → permission is denied (highest precedence)
2. Direct GRANT on user   → permission is granted, unless a direct DENY exists
3. Role GRANT on any role → permission is granted
4. No entry               → permission is denied (default-deny)
```

This means:
- **Role permissions** are templates that expand the user's base set.
- The canonical `role_permissions` join contains grants only; role-level DENY is not a supported second mechanism.
- A direct GRANT never overrides a direct DENY. There is no role-level DENY for it to override. This keeps default-deny and privilege escalation deterministic.
- The effective set is computed at **request time** (or cached at session start with a short TTL).

### 6.2 Privilege Escalation Prevention

> [!CAUTION]
> **An administrator cannot grant a permission they do not themselves possess.**

This rule applies to both role assignment and direct permission assignment:

- When assigning a **role** to a user, the assigning user must already hold every permission that the target role would grant.
- When assigning a **direct permission** to a user, the assigning user must already hold that permission.
- This is enforced at the service layer in `IdentityService`, not just the UI.
- Violations are logged at CRITICAL severity in the audit log.

### 6.3 Role-Permission vs Direct-Permission

| Mechanism | Source | Override? | Use Case |
|-----------|--------|-----------|----------|
| Role grant | User's assigned role(s) | No (baseline) | Standard access template |
| Direct grant | Explicit grant on user | Yes — overrides role | Temporary elevation, special case |
| Direct deny | Explicit deny on user | Yes — overrides role | Restrict a specific permission a role would grant |

### 6.4 Scope Dimensions

| Phase | Scope | Description |
|-------|-------|-------------|
| Discovery baseline | **Explicit store scope in contracts** | The legacy restore contains two Stores rows. Store-bound read/write operations must carry an authorized store scope; no global permission may silently expose every store. |
| Initial operation | **Owner decision required** | If only one store is operational, it may be the only assigned scope, but the authorization model must remain compatible with a second store from day one. |

---

## 7. Extensibility Policy

Adding a new permission requires:

1. **Catalog update** — add the entry to this document with code, label, description, and sensitivity.
2. **Database migration** — insert the permission record into the `permissions` seed table.
3. **Code reference** — reference the code as a constant in `PharmaCore.Api/Modules/Identity/Permissions/PermissionCodes.cs`.
4. **Role review** — explicitly decide which system roles (if any) receive the new permission, and document here.
5. **Audit trail** — the migration script is the audit of when the permission was introduced.

> [!WARNING]
> Permissions are never renamed or deleted after they are in production. If a permission is superseded, mark the old code as DEPRECATED in this document and add a migration to remove all grants; then add the new code through the standard extensibility process.

---

## 8. Legacy Flag Isolation Reminder

The legacy `EMP_CONTROL` table contains 196 non-key columns: 194 `char(1)` columns plus the `char(10)` outliers `f26` and `f27`. These are **archived only** in `legacy_control_flags JSONB` on the `legacy_identity_evidence` staging table.

No mapping from any EMP_CONTROL flag to any permission code in this catalog is performed without:
- A documented investigation of what the flag controls
- Written approval from the product owner
- A specific migration script with reconciliation evidence

**Default position: EMP_CONTROL = no modern permission.**

## 9. Run-bound cutover authorization (proposed security contract)

`legacy.cutover.authorize` remains a CRITICAL catalog capability and is intentionally excluded from every built-in role. It is not granted permanently through OWNER role editing or a direct override. For the first release, the capability is satisfied only by a short-lived, single-use approval artifact created by the verified initial OWNER under the separate `legacy.mappings.approve` approval boundary and consumed by a distinct operator holding `legacy.import.initiate`.

The artifact is bound to one migration run, source lineage, source snapshot, final watermark, mapping version, manifest digest, target environment, expiry, and allowed operation. Identity and LegacyImport recheck those values inside the activation transaction/lock. The artifact can be revoked before use, expires automatically, cannot be edited or replayed, and becomes immutable audit evidence after use. The owner and execution operator are distinct accounts in the first release. Account suspension, role removal, manifest changes, or a new source watermark invalidate future use.

This is a proposed owner/security contract, not an approval of the permission. It prevents the circular rule “an actor must already hold the cutover permission to grant the cutover permission” without creating an administrator bypass or anonymous endpoint.
