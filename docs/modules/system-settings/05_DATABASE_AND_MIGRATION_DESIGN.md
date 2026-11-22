# System Settings — Database and Migration Design

**Status:** Proposed — not yet implemented. No EF Core migrations in this document.  
**Preceding documents:** `01_LEGACY_DISCOVERY.md`, `02_PRODUCT_REQUIREMENTS.md`  
**Reference:** `docs/database/postgresql-architecture-and-erd.md`, existing `pharmacy_profiles` entity.

**Implementation note:** The bounded implementation adds only the additive pharmacy profile owner/manager fields plus `receipt_print_configs` and `barcode_label_configs`. The proposed operational table and uncertain license/fax/logo/format fields remain deferred; no inactive configuration table is created for opaque legacy flags.

---

## 1. Review of Existing `pharmacy_profiles` Table

The current foundation implements `pharmacy_profiles` with the following columns:

```
pharmacy_profiles
├── id                       uuid PK
├── platform_installation_id uuid FK → platform_installations (UK, one-to-one)
├── name_ar                  varchar NOT NULL
├── name_en                  varchar nullable
├── phone                    varchar nullable
├── address                  varchar nullable
├── created_at_utc           timestamptz
└── updated_at_utc           timestamptz
```

**Assessment:** This schema is a valid technical subset of the legacy `co_inf` identity fields, but migration compatibility is not yet proven. The isolated backup has a populated Arabic name, missing English/owner/manager values, and non-null blank phone/address values. The target must preserve those source states and must not rely on UI defaults to fill them. The schema is also missing:
- `owner_name` (from `co_inf.owner`) — VERIFIED
- `manager_name` (from `co_inf.manegar`) — VERIFIED
- `fax` — INFERRED, owner decision required
- `license_number_local` / `license_number_en` — INFERRED, owner decision required
- Concurrency token for optimistic locking (required before writes are enabled)

The existing schema must be **extended** (additive migration), not replaced.

---

## 2. Proposed Tables

### 2.1 Extend `pharmacy_profiles` (Additive Migration)

Add columns to the existing table. No breaking changes to existing code.

| New Column | PostgreSQL Type | Nullable | Default | Legacy Source | Classification |
|---|---|---|---|---|---|
| `owner_name` | `varchar(100)` | nullable | null | `co_inf.owner` | VERIFIED |
| `manager_name` | `varchar(100)` | nullable | null | `co_inf.manegar` | VERIFIED |
| `fax` | `varchar(20)` | nullable | null | `co_inf.fax` | INFERRED — add only after owner confirms |
| `license_number_local` | `varchar(50)` | nullable | null | `co_inf.idl` | INFERRED — add only after `idl` semantics confirmed |
| `license_number_en` | `varchar(50)` | nullable | null | `co_inf.ide` | INFERRED — add only after `ide` semantics confirmed |
| `logo_storage_key` | `varchar(500)` | nullable | null | `co_inf.logo` (binary → key) | INFERRED — requires approved file storage strategy; do not store binary in PG |
| Provider-backed concurrency token | `uint` property mapped to PostgreSQL system column `xmin` | — | — | none | Required for optimistic concurrency; no user-created `xmin` column |

**EF Core/Npgsql 10.0.2 compatibility:** The installed provider convention maps a `uint` property that is configured as generated-on-add/update and a concurrency token to PostgreSQL's native `xmin` system column. Configure the property with the supported EF Core fluent metadata (for example `.IsRowVersion()` on a `uint` property) and verify the generated migration contains no `AddColumn` for `xmin`; PostgreSQL owns that system column. Do not use the obsolete/absent `UseXminAsConcurrencyToken()` API and do not create a user column named `xmin`.

---

### 2.2 New Table: `receipt_print_configs`

Owns receipt printing configuration for the installation. One row per installation (same relationship as `pharmacy_profiles`).

```sql
CREATE TABLE receipt_print_configs (
    id                       uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    platform_installation_id uuid NOT NULL REFERENCES platform_installations(id) ON DELETE RESTRICT,
    receipt_pharmacy_name    varchar(100),
    receipt_pharmacy_phone   varchar(50),
    receipt_header           varchar(200),
    receipt_footer           varchar(200),
    receipt_license_ar       varchar(50),
    receipt_license_en       varchar(50),
    copies_per_transaction   smallint NOT NULL CHECK (copies_per_transaction BETWEEN 1 AND 5),
    print_customer_name      boolean,
    print_cashier_name       boolean,
    receipt_format           varchar(20),
    created_at_utc           timestamptz NOT NULL,
    updated_at_utc           timestamptz NOT NULL,
    CONSTRAINT uq_receipt_print_config_installation UNIQUE (platform_installation_id)
);
```

**receipt_format** is an application-controlled enum string, but no named legacy translation is authorized until `s_print_type` is mapped. Keep the raw legacy value in migration evidence rather than defaulting it to `thermal_80mm`/`thermal_58mm`/`a4`.

**Legacy source:** `co_inf` columns: `s_print_type`, `s_intro`, `s_co_name`, `s_co_tel`, `s_finish`, `s_idl`, `s_ide`, `s_cust`, `s_emp`, `num_of_copy`.

---

### 2.3 New Table: `barcode_label_configs`

Owns barcode label configuration for the installation. One row per installation.

```sql
CREATE TABLE barcode_label_configs (
    id                       uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    platform_installation_id uuid NOT NULL REFERENCES platform_installations(id) ON DELETE RESTRICT,
    label_pharmacy_name      varchar(50),
    label_pharmacy_phone     varchar(50),
    show_pharmacy_name       boolean,
    show_pharmacy_phone      boolean,
    show_product_name        boolean,
    show_expiry              boolean,
    show_price               boolean,
    label_size               varchar(20),
    barcode_symbology        varchar(20),
    created_at_utc           timestamptz NOT NULL,
    updated_at_utc           timestamptz NOT NULL,
    CONSTRAINT uq_barcode_label_config_installation UNIQUE (platform_installation_id)
);
```

**label_size** and **barcode_symbology** are target concepts, not decoded legacy values. Do not create a user-facing `'unknown'` choice that pretends to be a configured format; keep the raw legacy fields in a staging/reconciliation record until a target value is approved.

**Legacy source:** `co_inf` columns: `bar_name`, `bar_tel`, `p_bar_name`, `p_bar_tel`, `bar_type`, `bar_size`.

---

### 2.4 New Table: `installation_operational_configs`

Owns operational display settings that affect all transaction modules.

```sql
CREATE TABLE installation_operational_configs (
    id                       uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    platform_installation_id uuid NOT NULL REFERENCES platform_installations(id) ON DELETE RESTRICT,
    show_price_decimals      boolean,
    show_expiry_dates        boolean,
    minimum_transaction_amount numeric(10,2),
    created_at_utc           timestamptz NOT NULL,
    updated_at_utc           timestamptz NOT NULL,
    CONSTRAINT uq_operational_config_installation UNIQUE (platform_installation_id)
);
```

**Legacy source:** `co_inf.no_decimal`, `co_inf.no_exp`, `co_inf.mini_money`.  
**Decision required:** `no_decimal`, `no_exp`, and `mini_money` semantics must be verified before these target columns are created or populated. Do not encode the observed `'1'` values as booleans or `9.0000` as a minimum amount.

---

### 2.5 NOT Creating: Workstation Printer Preferences

Printer selection is **workstation-local** (see `04_PRINTING_AND_DEVICE_ARCHITECTURE.md`). Browser-only mode cannot enumerate or silently select printers, so a `localStorage` printer name is not an actionable assignment and must not be presented as one. If a verified companion agent is approved later, its own capability contract may define local persistence.

If a print companion agent is introduced in Phase 2, it will own its own configuration file on the workstation.

---

### 2.6 NOT Creating: `barcode_temp` Migration

`barcode_temp` is a temporary print-job staging buffer (see `01_LEGACY_DISCOVERY.md`). It does NOT migrate. PharmaCore's barcode label printing uses an in-memory model passed from the Products/Inventory module to the barcode rendering component.

---

## 3. Configuration Ownership Summary

| Configuration domain | Owner | Storage | Scope |
|---|---|---|---|
| Pharmacy identity | `SystemSettings` → `pharmacy_profiles` | PostgreSQL | Installation-wide |
| Receipt printing config | `SystemSettings` → `receipt_print_configs` | PostgreSQL | Installation-wide |
| Barcode label config | `SystemSettings` → `barcode_label_configs` | PostgreSQL | Installation-wide |
| Operational display | `SystemSettings` → `installation_operational_configs` | PostgreSQL | Installation-wide |
| Printer selection | Browser print dialog or approved companion capability | No PostgreSQL persistence by default | Workstation-local |
| Scanner configuration | Hardware | Physical device | Workstation-local |
| Print companion config (future) | Companion agent | Local config file | Workstation-local |

---

## 4. Legacy-to-PostgreSQL Field Mapping

Complete field-level mapping for all `co_inf` columns.

| Legacy column | SQL type | Classification | PostgreSQL target | Transformation | Migration status |
|---|---|---|---|---|---|
| `id` | decimal IDENTITY | VERIFIED — PK | None | Synthetic key; not migrated | NOT MIGRATING |
| `com_name_ar` | varchar(50) | VERIFIED | `pharmacy_profiles.name_ar` | Direct string copy; reject if blank | PENDING OWNER APPROVAL |
| `com_name_en` | varchar(50) | VERIFIED | `pharmacy_profiles.name_en` | Nullable copy | PENDING OWNER APPROVAL |
| `idl` | varchar(50) | INFERRED | `pharmacy_profiles.license_number_local` | Copy if semantics confirmed | BLOCKED — owner approval |
| `ide` | varchar(50) | INFERRED | `pharmacy_profiles.license_number_en` | Copy if semantics confirmed | BLOCKED — owner approval |
| `owner` | varchar(50) | VERIFIED | `pharmacy_profiles.owner_name` | Direct copy | PENDING OWNER APPROVAL |
| `manegar` | varchar(50) | VERIFIED | `pharmacy_profiles.manager_name` | Direct copy (typo-corrected field name) | PENDING OWNER APPROVAL |
| `tel` | varchar(20) | VERIFIED | `pharmacy_profiles.phone` | Direct copy | PENDING OWNER APPROVAL |
| `fax` | varchar(20) | INFERRED | `pharmacy_profiles.fax` | Copy if column added | BLOCKED — owner decision |
| `address` | varchar(100) | VERIFIED | `pharmacy_profiles.address` | Direct copy; truncate to 250 not needed (source ≤ 100) | PENDING OWNER APPROVAL |
| `up_date` | datetime | INFERRED | `pharmacy_profiles.updated_at_utc` | Convert to UTC; use as import timestamp | PENDING |
| `uid` | varchar(9) | INFERRED | (not stored) | Audit context only | NOT MIGRATING |
| `s_print_type` | char(1) | UNKNOWN semantics (`'0'` observed) | Raw legacy mapping evidence only | Preserve raw value; no receipt-format translation | DEFERRED — evidence required |
| `s_intro` | varchar(100) | INFERRED | `receipt_print_configs.receipt_header` | Direct copy | PENDING OWNER APPROVAL |
| `s_co_name` | varchar(50) | INFERRED | `receipt_print_configs.receipt_pharmacy_name` | Direct copy | PENDING OWNER APPROVAL |
| `s_co_tel` | varchar(50) | INFERRED | `receipt_print_configs.receipt_pharmacy_phone` | Direct copy | PENDING OWNER APPROVAL |
| `s_finish` | varchar(100) | INFERRED | `receipt_print_configs.receipt_footer` | Direct copy | PENDING OWNER APPROVAL |
| `s_idl` | varchar(50) | INFERRED | `receipt_print_configs.receipt_license_ar` | Copy if semantics confirmed | BLOCKED — owner approval |
| `s_ide` | varchar(50) | INFERRED | `receipt_print_configs.receipt_license_en` | Copy if semantics confirmed | BLOCKED — owner approval |
| `s_cust` | char(1) `'1'` | UNKNOWN semantics | Raw legacy mapping evidence only | Preserve raw value; do not translate to boolean | DEFERRED — semantic evidence |
| `s_emp` | char(1) `'1'` | UNKNOWN semantics | Raw legacy mapping evidence only | Preserve raw value; do not translate to boolean | DEFERRED — semantic evidence |
| `num_of_copy` | int default 1 | VERIFIED source field | `receipt_print_configs.copies_per_transaction` | Accept only an approved target value in range; reject/defer out-of-range values and record the source value. Never clamp silently. | PENDING MAPPING APPROVAL |
| `bar_name` | varchar(50) | INFERRED | `barcode_label_configs.label_pharmacy_name` | Direct copy | PENDING OWNER APPROVAL |
| `bar_tel` | varchar(50) | INFERRED | `barcode_label_configs.label_pharmacy_phone` | Direct copy | PENDING OWNER APPROVAL |
| `p_bar_name` | char(1) `'1'` | UNKNOWN semantics | Raw legacy mapping evidence only | Preserve raw value; do not translate to boolean | DEFERRED — semantic evidence |
| `p_bar_tel` | char(1) `'1'` | UNKNOWN semantics | Raw legacy mapping evidence only | Preserve raw value; do not translate to boolean | DEFERRED — semantic evidence |
| `bar_type` | char(1) `'1'` observed | UNKNOWN | Raw legacy mapping evidence only | Preserve raw value; no symbology assumption | BLOCKED — evidence required |
| `bar_size` | char(1) `'0'` observed | UNKNOWN | Raw legacy mapping evidence only | Preserve raw value; no physical dimension assumption | BLOCKED — evidence required |
| `mini_money` | money `9.0000` observed | UNKNOWN semantics | Raw legacy mapping evidence only | Do not convert to a target amount until enforcement semantics are verified | DEFERRED — semantic evidence |
| `no_decimal` | char(1) `'1'` observed | UNKNOWN semantics | Raw legacy mapping evidence only | Do not map to `show_price_decimals` | DEFERRED — semantic evidence |
| `no_exp` | char(1) `'1'` observed | UNKNOWN semantics | Raw legacy mapping evidence only | Do not map to `show_expiry_dates` | DEFERRED — semantic evidence |
| `auto_unsaved` | char(1) NULL | UNKNOWN | — | Purpose unknown; NULL in one row | NOT MIGRATING until confirmed |
| `syndicate_id` | decimal `1` | UNKNOWN | — | No reference table found | NOT MIGRATING |
| `logo` | image | INFERRED | `pharmacy_profiles.logo_storage_key` | BLOCKED: requires approved file storage | BLOCKED — storage strategy |
| `main_eg1` | image | UNKNOWN | — | Purpose unknown | NOT MIGRATING |
| `main_eg2` | image | UNKNOWN | — | Purpose unknown | NOT MIGRATING |
| `branch_id` | int `0` | INFERRED | (not stored) | Single-pharmacy; irrelevant | NOT MIGRATING (Phase 1) |
| `master_branch_id` | int `0` | INFERRED | (not stored) | Same as `branch_id` | NOT MIGRATING (Phase 1) |
| `online_product_id` | decimal | INFERRED | — | Synchronization watermark | NOT MIGRATING |
| `product_price_update_id` | decimal | INFERRED | — | Synchronization watermark | NOT MIGRATING |
| `product_update_id` | decimal | INFERRED | — | Synchronization watermark | NOT MIGRATING |
| `trans_id` | decimal | UNKNOWN | — | Purpose unknown | NOT MIGRATING |

---

## 5. Migration and Import Strategy

### 5.1 Pre-Migration Requirements

Before executing any import:
1. All "PENDING OWNER APPROVAL" fields must receive explicit sign-off from the pharmacy owner.
2. All "BLOCKED" fields must have their blocking question resolved.
3. A dry-run import must produce a full reconciliation report without writing any data.
4. The idempotent import command must be safe to run multiple times.

### 5.2 Import Approach

**Tool:** A standalone .NET console application or a dedicated `LegacyImport` admin command (not part of the production API). It connects to both the isolated SQL Server restore (read-only) and PharmaCore's PostgreSQL.

**Algorithm:**
```
1. Read co_inf WHERE id = 1 (the only row).
2. Validate each VERIFIED/INFERRED field:
   - Reject if blank for required fields (name_ar).
   - Validate required fields without collapsing NULL and blank states.
   - Accept `num_of_copy` only when it is in the approved target range; reject/defer otherwise.
   - Preserve opaque char flags and unknown numeric values as raw mapping evidence; do not apply inferred boolean/default conversions.
   - Skip blocked target fields while recording the source value and reason.
3. Write to pharmacy_profiles (upsert by platform_installation_id).
4. Write to receipt_print_configs (upsert by platform_installation_id).
5. Write to barcode_label_configs (upsert by platform_installation_id).
6. Write to installation_operational_configs (upsert by platform_installation_id).
7. Record each field's source value, applied transformation, and outcome in a reconciliation log.
8. Report totals: fields migrated, skipped, rejected.
```

**Idempotency:** Use `ON CONFLICT (platform_installation_id) DO UPDATE` for each table. Running twice must produce the same result.

**Logo migration:** NOT automatic. Requires a separate approved step:
1. Extract binary from SQL Server using a script (read-only, to a temporary file).
2. Upload to the approved file storage system.
3. Store the resulting key in `pharmacy_profiles.logo_storage_key`.
4. Delete the temporary file.

### 5.3 Reconciliation Evidence

After import, the reconciliation log must record:
```
source: co_inf, id=1
  com_name_ar  → name_ar:              "صيدلية النور"  [MIGRATED]
  com_name_en  → name_en:              "Al-Nour Pharmacy"  [MIGRATED]
  owner        → owner_name:           "..."  [MIGRATED]
  manegar      → manager_name:         "..."  [MIGRATED]
  tel          → phone:                "..."  [MIGRATED]
  address      → address:              "..."  [MIGRATED]
  s_intro      → receipt_header:       "..."  [MIGRATED]
  num_of_copy  → copies_per_transaction: 1  [MIGRATED]
  bar_type     → barcode_symbology:    SKIPPED (BLOCKED)
  bar_size     → label_size:           SKIPPED (BLOCKED)
  logo         → logo_storage_key:     SKIPPED (requires separate step)
  ...
```

No real pharmacy data appears in this documentation. The example values are illustrative only.

---

## 6. Schema Changes Summary Table

| Table | Action | Required before | Note |
|---|---|---|---|
| `pharmacy_profiles` | Add `owner_name`, `manager_name`, concurrency token | Phase 1 implementation | Additive migration; non-breaking |
| `pharmacy_profiles` | Add `fax`, `license_number_local`, `license_number_en`, `logo_storage_key` | Owner approval | Conditional on decisions |
| `receipt_print_configs` | Create new table | Phase 1 implementation | New |
| `barcode_label_configs` | Create new table | Phase 1 implementation | New |
| `installation_operational_configs` | Create new table | Phase 1 implementation | New |
| All mutable tables | Map a `uint` concurrency property to PostgreSQL system `xmin` | Phase 1 implementation | Supported Npgsql convention + `.IsRowVersion()`; generated migrations must not create `xmin` |

No migrations are written in this discovery phase. Migrations will be created and reviewed as the first step of implementation.
