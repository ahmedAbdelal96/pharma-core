# PharmaCore — Roles & Scope

> **Document status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED
> **Version:** 1.0.0
> **Scope:** Platform-wide — Identity & Access module
> **Maintainer:** Identity & Access module owner
> **Last updated:** 2026-11-18

---

## 1. Purpose

This document defines:

- The role model and how it relates to permission enforcement
- All system (pre-seeded) roles and their permission sets
- Role assignment rules and privilege-escalation constraints
- The critical distinction between **employment job** and **security role**
- Object-level and store scope, current and future

For the full enumerated permission catalog (codes, labels, sensitivity), see [`03_AUTHORIZATION_AND_PERMISSION_CATALOG.md`](./03_AUTHORIZATION_AND_PERMISSION_CATALOG.md).

---

## 2. Role Model Fundamentals

> [!IMPORTANT]
> **Roles are permission templates, not enforcement units.**
> Authorization is always evaluated on the user's **effective individual permission set** — never on role membership alone. The enforcement layer does not ask "is the user an OWNER?" — it asks "does the user have `identity.permissions.assign`?"

### 2.1 Core Properties

| Property | Specification |
|----------|--------------|
| **Template semantics** | A role is a named, reusable bundle of permissions. Assigning a role expands the user's effective permission set. |
| **Multi-role** | A user may hold multiple roles simultaneously. Permissions are unioned across all assigned roles. |
| **Direct override** | A user may have one direct grant or deny per permission. Direct deny wins; a direct grant can add a capability only when no direct deny exists and the assigning actor is authorized. |
| **Role name** | A display label for humans. It is **not** an authorization code and is **never** used in `if role == "MANAGER"` checks. |
| **Role code** | A stable uppercase identifier used in seed data and APIs (e.g., `OWNER`, `CASHIER`). Codes are never renamed. |
| **System roles** | Pre-seeded at first migration. Cannot be deleted or renamed. Can be customized by granting/revoking individual permissions from users who hold them. |
| **Custom roles** | Future feature — not in Phase 1. The data model supports them (a role is just a row in the `roles` table). |

### 2.2 Effective Permission Resolution (Reminder)

```
Direct DENY on user     →  DENIED  (wins everything)
Direct GRANT on user    →  GRANTED (wins roles)
Role GRANT (any role)   →  GRANTED
No entry                →  DENIED  (default-deny)
```

---

## 3. System Roles

Eight system roles are pre-seeded. Each is described below with:
- **Role code** and **Arabic display name**
- **Intent**: what this role is for
- **Permission set**: explicit list (all permissions are from [`03_AUTHORIZATION_AND_PERMISSION_CATALOG.md`](./03_AUTHORIZATION_AND_PERMISSION_CATALOG.md))

---

### 3.1 `OWNER` — مالك الصيدلية

**Intent:** The pharmacy owner. Holds the approved operational and administrative role permissions. This role does **not** include `legacy.cutover.authorize`; final cutover uses the run-bound, expiring approval artifact defined in the authorization catalog, not a permanent direct grant.

**Permission set:** The reviewed catalog currently contains 132 permissions. OWNER is not automatically entitled to the irreversible `legacy.cutover.authorize` capability and cannot add it through role editing.

| Excluded Permission | Reason |
|---------------------|--------|
| `legacy.cutover.authorize` | Satisfied only by a run-bound, audited, expiring approval artifact — never a permanent role/direct grant |

**Notes:**
- An OWNER may assign any permission they hold (all except `legacy.cutover.authorize`); artifact creation and final execution remain separate operations.
- There must always be at least one active OWNER user account; the system enforces this.
- The OWNER role cannot be assigned by a MANAGER (escalation rule — MANAGER does not hold all OWNER permissions).

---

### 3.2 `MANAGER` — مدير الصيدلية

**Intent:** Day-to-day pharmacy manager with full operational authority but no system configuration or permission assignment capability.

**Permission set:**

All permissions from the catalog **except**:

| Excluded Permission | Reason |
|---------------------|--------|
| `identity.permissions.assign` | Cannot directly grant/deny permissions — only OWNER can |
| `settings.admin.manage` | System configuration is OWNER-only |
| `legacy.import.initiate` | Legacy import is a one-time, owner-supervised process |
| `legacy.mappings.approve` | Mapping approval requires owner sign-off |
| `legacy.cutover.authorize` | Must be explicit direct grant |
| `reports.export.sensitive` | Sensitive export requires OWNER elevation |
| `duplicates.merge` | Duplicate merge execution is owner-only; MANAGER may review candidates/preview |
| `reports.owner-alerts.view` | Owner alert center is owner-only |
| `platform.acceptance.manage` | Field-acceptance attestation and Go/No-Go sign-off are owner-only |
| `sales.return.others` | Returns for another employee are owner-only by default |

**Notes:**
- `products.barcode.manage` is also granted to PHARMACIST, PURCHASING, and INVENTORY_CTRL for the price-label queue; it does not grant price editing.
- MANAGER can assign roles (holds `identity.roles.assign`) but only roles whose total permission set is a subset of MANAGER's own permissions (escalation rule).
- MANAGER can create users, disable, unlock, reset passwords, and view audit logs.

---

### 3.3 `PHARMACIST` — صيدلاني

**Intent:** Licensed pharmacist operating at the dispensing counter. Can view and sell; cannot touch financials, inventory adjustments, or user management.

**Permission set:**

| Permission | Label |
|------------|-------|
| `products.catalog.view` | عرض الأصناف |
| `inventory.stock.view` | عرض المخزون |
| `inventory.history.view` | عرض تاريخ المخزون |
| `sales.pos.access` | الوصول لنقطة البيع |
| `sales.create` | إنشاء فاتورة بيع |
| `sales.confirm` | تأكيد وإتمام البيع |
| `sales.discount.standard` | خصم ضمن الحد المسموح |
| `sales.receipt.reprint` | إعادة طباعة فاتورة |
| `customers.view` | عرض العملاء |
| `reports.operational.view` | تقارير تشغيلية |
| `platform.status.view` | عرض حالة النظام |
| `employees.list.view` | عرض قائمة الموظفين |

**Notes:**
- No financial adjustments (`cash.*` write, `sales.price.override`, `sales.discount.privileged`).
- No inventory modification (`inventory.stock.adjust`, `inventory.count.perform`, `inventory.reconcile`).

---

### 3.4 `CASHIER` — كاشيير

**Intent:** Cashier at the POS. Minimal footprint — sell, collect, reprint. No inventory, no reports, no financials.

**Permission set:**

| Permission | Label |
|------------|-------|
| `sales.pos.access` | الوصول لنقطة البيع |
| `sales.create` | إنشاء فاتورة بيع |
| `sales.confirm` | تأكيد وإتمام البيع |
| `sales.discount.standard` | خصم ضمن الحد المسموح |
| `sales.receipt.reprint` | إعادة طباعة فاتورة |
| `customers.view` | عرض العملاء |
| `platform.status.view` | عرض حالة النظام |

**Notes:**
- Cannot cancel invoices, process returns, or view product prices.
- Cannot access any financial, inventory, or reporting screens.

---

### 3.5 `PURCHASING` — مسؤول المشتريات

**Intent:** Purchasing officer. Full access to the purchasing workflow and supplier information. View-only access to products and stock.

**Permission set:**

| Permission | Label |
|------------|-------|
| `purchases.view` | عرض المشتريات |
| `purchases.create` | إنشاء فاتورة شراء |
| `purchases.edit` | تعديل فاتورة شراء |
| `purchases.post` | ترحيل فاتورة شراء |
| `purchases.return` | مرتجع مشتريات |
| `purchases.financial.view` | عرض البيانات المالية للمورد |
| `products.catalog.view` | عرض الأصناف |
| `inventory.stock.view` | عرض المخزون |
| `reports.operational.view` | تقارير تشغيلية |
| `platform.status.view` | عرض حالة النظام |

> [!NOTE]
> Supplier viewing uses the existing `purchases.view` capability. A supplier-specific capability requires a new catalog review and approval; it is not implied by this role.

---

### 3.6 `INVENTORY_CTRL` — مراقب المخزون

**Intent:** Inventory controller. Full inventory management including counting, reconciliation, and stock adjustment. View-only product catalog.

**Permission set:**

| Permission | Label |
|------------|-------|
| `inventory.stock.view` | عرض المخزون |
| `inventory.stock.adjust` | تعديل الكميات |
| `inventory.count.view` | عرض جرد المخزون |
| `inventory.count.perform` | تنفيذ جرد |
| `inventory.transfer.create` | تحويل بين المخازن |
| `inventory.history.view` | عرض تاريخ المخزون |
| `inventory.reconcile` | مراجعة وتسوية المخزون |
| `products.catalog.view` | عرض الأصناف |
| `reports.operational.view` | تقارير تشغيلية |
| `platform.status.view` | عرض حالة النظام |

---

### 3.7 `FINANCE` — محاسب

**Intent:** Finance and accounting staff. Full cash/financial operations and standard financial reporting. No operational write access (no sales creation, no inventory).

**Permission set:**

| Permission | Label |
|------------|-------|
| `cash.summary.view` | عرض ملخص مالي |
| `cash.payment.record` | تسجيل دفعة |
| `cash.payment.confirm` | تأكيد دفعة |
| `cash.refund` | استرداد مبلغ |
| `cash.movement.record` | تسجيل حركة نقدية |
| `cash.adjustment.approve` | اعتماد تسوية مالية |
| `cash.balances.view` | عرض أرصدة العملاء والموردين |
| `cash.reconcile` | مراجعة المطابقة المالية |
| `cash.shift.close` | تقفيل الوردية |
| `reports.financial.view` | تقارير مالية |
| `reports.export.standard` | تصدير تقارير |
| `customers.financial.view` | عرض الرصيد والمعاملات المالية |
| `purchases.financial.view` | عرض البيانات المالية للمورد |
| `platform.status.view` | عرض حالة النظام |

---

### 3.8 `AUDITOR` — مراجع حسابات

**Intent:** Internal or external auditor. Can see everything that matters for an audit: financials, reports, security log, inventory history. **Cannot write, create, delete, or modify anything.**

**Permission set (all VIEW and VIEW-equivalent only):**

| Permission | Label |
|------------|-------|
| `platform.status.view` | عرض حالة النظام |
| `settings.profile.view` | عرض بيانات الصيدلية |
| `identity.users.view` | عرض قائمة المستخدمين |
| `identity.roles.view` | عرض الأدوار |
| `identity.permissions.view` | عرض الصلاحيات |
| `identity.sessions.view` | عرض الجلسات النشطة |
| `identity.audit.view` | عرض سجل الأمان |
| `employees.list.view` | عرض قائمة الموظفين |
| `employees.detail.view` | عرض بيانات موظف |
| `employees.sensitive.view` | عرض البيانات الحساسة |
| `products.catalog.view` | عرض الأصناف |
| `inventory.stock.view` | عرض المخزون |
| `inventory.count.view` | عرض جرد المخزون |
| `inventory.history.view` | عرض تاريخ المخزون |
| `purchases.view` | عرض المشتريات |
| `purchases.financial.view` | عرض البيانات المالية للمورد |
| `sales.receipt.reprint` | إعادة طباعة فاتورة |
| `customers.view` | عرض العملاء |
| `customers.contact.view` | عرض بيانات التواصل الخاصة |
| `customers.financial.view` | عرض الرصيد والمعاملات المالية |
| `cash.summary.view` | عرض ملخص مالي |
| `cash.balances.view` | عرض أرصدة العملاء والموردين |
| `reports.operational.view` | تقارير تشغيلية |
| `reports.financial.view` | تقارير مالية |
| `reports.employee.view` | تقارير نشاط الموظفين |
| `reports.export.standard` | تصدير تقارير |
| `reports.migration.view` | عرض تقارير الاستيراد |
| `legacy.staging.view` | عرض بيانات الاستيراد المرحلي |
| `legacy.rejects.review` | مراجعة السجلات المرفوضة |

**Notes:**
- AUDITOR holds **zero write permissions**. Any attempt to create, edit, delete, approve, or initiate any action is blocked at the service layer.
- `reports.export.sensitive` is intentionally excluded — if needed, it must be a direct grant approved by the OWNER.

---

## 4. System Role Summary Matrix

| Role Code | Arabic Name | Perm Count | Key Exclusions |
|-----------|-------------|-----------|----------------|
| `OWNER` | مالك الصيدلية | Proposed catalog grants, excluding `legacy.cutover.authorize` | `legacy.cutover.authorize` (must be direct grant) |
| `MANAGER` | مدير الصيدلية | Proposed subset of the catalog | Critical identity/import/sensitive-export capabilities require explicit review |
| `PHARMACIST` | صيدلاني | Proposed operational subset | All financial, inventory write, user management |
| `CASHIER` | كاشيير | Proposed operational subset | Everything except POS operations |
| `PURCHASING` | مسؤول المشتريات | Proposed operational subset | All financial write, inventory write, all identity |
| `INVENTORY_CTRL` | مراقب المخزون | Proposed operational subset | All financial, sales, purchasing, identity |
| `FINANCE` | محاسب | Proposed operational subset | All inventory write, sales write, identity |
| `AUDITOR` | مراجع حسابات | Proposed read/reconciliation subset | No write authority by default; sensitive export requires separate approval |

**Total system roles: 8**

---

## 5. Role Assignment Rules

### 5.1 Who May Assign Roles

Only a user holding `identity.roles.assign` may assign or remove a role from another user.

In practice:
- **OWNER** can assign any role.
- **MANAGER** can assign roles whose permission set is a subset of the MANAGER's own effective permissions (escalation rule — MANAGER cannot assign OWNER).
- No other system role includes `identity.roles.assign`.

### 5.2 Privilege Escalation Prevention — Role Assignment

> [!CAUTION]
> You cannot assign a role that would grant permissions you do not yourself possess.

Before completing a role assignment, the service computes:

```
target_new_permissions = all permissions that role would add to the target user
assigning_user_permissions = effective permission set of the assigning user

if target_new_permissions ⊄ assigning_user_permissions:
    REJECT with 403 — log at CRITICAL
```

### 5.3 Effect Timing

Role changes take effect **on the target user's next request**. The session permission cache (if any) is invalidated immediately upon role change. There is no need for the target user to log out and back in — the next API call will re-read the effective permission set.

### 5.4 Audit Logging

Every role assignment and removal is logged to the security audit log with:
- Actor (who made the change)
- Target user
- Role code
- Action (ASSIGNED / REMOVED)
- Timestamp (UTC)
- IP / session ID of the actor

---

## 6. Employment Job vs Security Role — Critical Distinction

> [!IMPORTANT]
> **A person's employment job title does NOT automatically grant any security role.**

### 6.1 Two Independent Concepts

| Concept | Location | Purpose | Example |
|---------|----------|---------|---------|
| **Job** | `Employees` module — `Employee.job_id → Jobs.job_id` | HR / organizational classification | `صيدلاني`, `كاشيير`, `محاسب` |
| **Role** | `Identity` module — `user_roles` junction table | Security access template | `PHARMACIST`, `CASHIER`, `FINANCE` |

### 6.2 Why They Are Separate

The pharmacy may employ two people both with job title "صيدلاني" but give them different access:
- Senior pharmacist: `PHARMACIST` role + direct grant of `inventory.stock.adjust`
- Trainee pharmacist: `PHARMACIST` role + direct denial of `sales.discount.standard`

Their jobs are identical. Their security access is different. The Job record carries no authorization semantics.

### 6.3 Explicit Assignment Required

An employee whose job is "كاشيير" does **not** receive the `CASHIER` role automatically at any point in the user creation workflow. An authorized admin must explicitly:

1. Create a user account linked to that employee (`identity.users.create`)
2. Assign the appropriate role (`identity.roles.assign`)

Both steps are audited separately.

### 6.4 Legacy Warning

The legacy `EMP_CONTROL` table contained per-employee capability flags that blended job capability and system access into a single flat structure. PharmaCore explicitly separates these concerns. No legacy EMP_CONTROL flag is treated as evidence that a user held a particular role or permission.

---

## 7. Store Scope (Multi-Branch)

### 7.1 Safe initial store-scope strategy

The legacy restore contains two `Stores` rows, so global authorization for stock, financial, sales, purchase, or report data is not safe to approve from the current evidence. The target contracts must carry an explicit authorized store scope from the beginning. If the owner confirms that only one store is operational initially, the user may receive exactly that store assignment; this is an operational decision, not a reason to remove scope from the model.

Object-level authorization must apply the intersection of actor permission and requested object/store scope. Missing scope is deny-by-default for store-bound records. Cross-store reports and exports require a separate approved capability and audit evidence.

### 7.3 Privileged Action Approval Workflow — DEFERRED

Certain HIGH-sensitivity permissions may eventually require a secondary supervisor approval:
- `sales.discount.privileged`
- `cash.adjustment.approve`
- `sales.price.override`

A supervisor approval flow is **documented as DEFERRED** to a future phase. In Phase 1, holding the permission is sufficient — no second approval is required at runtime.

---

## 8. Data Model Sketch

The following is the logical schema for roles and permissions. Detailed physical DDL is in the Identity module's migration files.

```sql
-- System permission catalog (seeded from 03_AUTHORIZATION_AND_PERMISSION_CATALOG.md)
CREATE TABLE permissions (
    id          UUID          PRIMARY KEY,
    code        VARCHAR(100)  UNIQUE NOT NULL,   -- e.g. 'sales.pos.access'
    label_ar    VARCHAR(200)  NOT NULL,
    description TEXT          NOT NULL,
    module      VARCHAR(50)   NOT NULL,
    sensitivity VARCHAR(10)   NOT NULL CHECK (sensitivity IN ('LOW','MEDIUM','HIGH','CRITICAL')),
    is_active   BOOLEAN       NOT NULL DEFAULT TRUE,
    created_at  TIMESTAMPTZ   NOT NULL DEFAULT NOW()
);

-- Role registry
CREATE TABLE roles (
    id          UUID          PRIMARY KEY,
    code        VARCHAR(50)   UNIQUE NOT NULL,  -- 'OWNER', 'CASHIER', …
    name_ar     VARCHAR(100)  NOT NULL,
    is_system   BOOLEAN       NOT NULL DEFAULT FALSE,  -- system roles cannot be deleted
    created_at  TIMESTAMPTZ   NOT NULL DEFAULT NOW()
);

-- Role → permission mapping
CREATE TABLE role_permissions (
    role_id         UUID          NOT NULL REFERENCES roles(id) ON DELETE RESTRICT,
    permission_id   UUID          NOT NULL REFERENCES permissions(id) ON DELETE RESTRICT,
    PRIMARY KEY (role_id, permission_id)
);

-- User → role assignment (audited)
CREATE TABLE user_roles (
    user_id      UUID         NOT NULL REFERENCES user_accounts(id) ON DELETE RESTRICT,
    role_id      UUID         NOT NULL REFERENCES roles(id) ON DELETE RESTRICT,
    assigned_by  UUID         NULL REFERENCES user_accounts(id) ON DELETE SET NULL,
    assigned_at  TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    removed_at   TIMESTAMPTZ  NULL,
    PRIMARY KEY (user_id, role_id)
);

-- Direct user → permission override (grant or deny)
CREATE TABLE user_permission_overrides (
    id              UUID         PRIMARY KEY,
    user_id         UUID         NOT NULL REFERENCES user_accounts(id) ON DELETE RESTRICT,
    permission_id   UUID         NOT NULL REFERENCES permissions(id) ON DELETE RESTRICT,
    effect          VARCHAR(5)   NOT NULL CHECK (effect IN ('GRANT','DENY')),
    scope_store_id  BIGINT       NULL,  -- optional explicit store scope; NULL is not an implicit all-store grant
    granted_by      UUID         NOT NULL REFERENCES user_accounts(id) ON DELETE RESTRICT,
    granted_at      TIMESTAMPTZ  NOT NULL DEFAULT NOW(),
    revoked_at      TIMESTAMPTZ  NULL,
    note            TEXT         NULL,
    CONSTRAINT uq_user_permission_override UNIQUE (user_id, permission_id)
);
```

---

## 9. Key Design Decisions

| Decision | Choice | Rationale |
|----------|--------|-----------|
| Roles as templates | Yes — roles expand permissions, never enforce alone | Avoids role-based `if` checks in code; keeps authorization uniform |
| Multi-role per user | Yes | Real pharmacies have staff with multiple functions |
| Direct override | GRANT and DENY both supported | Enables fine-grained exception without creating a new role |
| Default-deny | Yes — no entry = denied | Secure-by-default; every permission must be explicitly granted |
| Privilege escalation | Cannot grant what you don't have | Prevents lateral escalation through role assignment |
| Job ≠ Role | Strictly enforced | HR data and security data have different lifecycles and owners |
| `legacy.cutover.authorize` | Never in any role, only direct grant | One-time, irreversible action needs an audit trail of deliberate intent |
| Session invalidation | On role change, next request re-reads | Balances security and performance without forced logout |
| Store scope | Reserved but not active | Avoids schema migration cost when multi-branch is introduced |
| Supervisor approval | DEFERRED | Phase 1 simplicity; architecture supports adding it later |
