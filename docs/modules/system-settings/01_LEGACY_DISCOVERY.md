# System Settings — Legacy Discovery

**Investigation date:** 2026-11-17  
**Source:** Isolated, read-only SQL Server restore `PharmaCoreLegacyAnalysis_20261115b` from `docs/old_database/stock_backup_2026_11_14_160000.bak`.  
**Safety:** No real pharmacy records, passwords, or images are reproduced in this document.  
Cross-reference: `docs/database/legacy-schema-inventory.md`, `docs/database/legacy-data-quality.md`, `docs/database/sqlserver-to-postgresql-mapping.md`.

---

## 1. Tables Examined for Settings Evidence

| Table | Row count | Relevance |
|---|---|---|
| `co_inf` | 1 | **Primary settings source** — pharmacy identity, receipt printing config, barcode label config, operational flags |
| `barcode_temp` | 2 | Barcode print-job staging: 42 columns storing up to 6 print items per row (product name, barcode value, expiry, sell price, pharmacy name, phone) |
| `Branches` | 0 | Schema has barcode label overrides (`barcode_name`, `barcode_tel`) and synchronization watermarks; no rows exist in this backup |
| `Products` | 33,551 | Two settings-related columns: `product_print_barcode` (int, NOT NULL) and `no_print_name` (char(1), nullable, default `0`) |
| `Stores` | 2 | Simple store catalog — no printing or settings columns beyond identity and audit timestamps |
| `Sites` | 1 | Single row; schema: `site_id`, `site_name_ar`, `site_name_en`. No printing or settings columns. |
| `versions` | 16 | Application version history records; no settings columns |
| `Run_Backup` | 1 | Backup tracking; no settings columns |

---

## 2. `co_inf` — Complete Column Analysis

`co_inf` has **exactly one row** and **42 columns**. The analysis below classifies every column.

### 2.1 Pharmacy Identity Fields

| Column | SQL Type | Nullable | Default | Classification | Evidence & Notes |
|---|---|---|---|---|---|
| `id` | decimal(10,0) IDENTITY | NOT NULL | auto | VERIFIED — PK | Synthetic identity; no migration value |
| `com_name_ar` | varchar(50) | NULL | none | **VERIFIED** — Arabic pharmacy name | Maps to `pharmacy_profiles.name_ar`; backup has a value |
| `com_name_en` | varchar(50) | NULL | none | **VERIFIED** — English pharmacy name | Maps to `pharmacy_profiles.name_en`; nullable in both source and target |
| `idl` | varchar(50) | NULL | none | **INFERRED** — Arabic license/registration number | "idl" likely stands for "id local/license". Owner confirmation required. Maps to new `pharmacy_profiles.license_number_local` |
| `ide` | varchar(50) | NULL | none | **INFERRED** — English/international license/registration | "ide" = "id English". Owner confirmation required. Maps to new `pharmacy_profiles.license_number_en` |
| `owner` | varchar(50) | NULL | none | **VERIFIED** — Pharmacy owner name | Distinct from `manager`. Should migrate to `pharmacy_profiles.owner_name`. |
| `manegar` | varchar(50) | NULL | none | **VERIFIED** — Pharmacy manager/pharmacist-in-charge name | Spelling error in legacy ("manegar" = manager). Maps to `pharmacy_profiles.manager_name`. |
| `tel` | varchar(20) | NULL | none | **VERIFIED** — Primary telephone number | Maps to `pharmacy_profiles.phone`. Backup value present but not shown. |
| `fax` | varchar(20) | NULL | none | **INFERRED** — Fax number | Rarely used in modern systems. Owner decision: migrate or discard. |
| `address` | varchar(100) | NULL | none | **VERIFIED** — Pharmacy address | Maps to `pharmacy_profiles.address`. Backup has a value. |
| `logo` | image | NULL | none | **INFERRED** — Pharmacy logo binary | SQL Server `image` type (deprecated). Owner must approve format and storage location; do NOT copy binary into Git or PostgreSQL without an approved file-storage contract. |
| `main_eg1` | image | NULL | none | **UNKNOWN** — Possibly an additional logo or stamp image | Column name suggests "main Egypt image 1". Purpose unclear without executable. |
| `main_eg2` | image | NULL | none | **UNKNOWN** — Possibly an additional logo or stamp image | Same as above. Owner confirmation required. |

### 2.2 Receipt and Invoice Printing Settings

| Column | SQL Type | Nullable | Default | Classification | Evidence & Notes |
|---|---|---|---|---|---|
| `s_print_type` | char(1) | NULL | `'0'` | **INFERRED** — Receipt printer type or format selector | `'0'` default. Possible values: `'0'` = small/thermal, `'1'` = A4 or similar. UNKNOWN exact mapping. |
| `s_intro` | varchar(100) | NULL | none | **INFERRED** — Receipt introductory header text | "s_" prefix = "sale/slip". Text shown at top of receipt. |
| `s_co_name` | varchar(50) | NULL | none | **INFERRED** — Pharmacy name as it appears on the receipt | May differ from `com_name_ar` for display formatting purposes. |
| `s_co_tel` | varchar(50) | NULL | none | **INFERRED** — Phone number on receipt | May differ from `tel`; may include formatted/extended contact info. |
| `s_finish` | varchar(100) | NULL | none | **INFERRED** — Receipt footer/closing text | Thank-you message or promotional text at the bottom. |
| `s_idl` | varchar(50) | NULL | none | **INFERRED** — License number on receipt (Arabic) | Printed on receipt for official identification. |
| `s_ide` | varchar(50) | NULL | none | **INFERRED** — License number on receipt (English) | Printed on receipt for official identification. |
| `s_cust` | char(1) | NULL | `'1'` | **INFERRED** — Whether to print customer name on receipt | Default `'1'` suggests "yes print". UNKNOWN exact semantics. |
| `s_emp` | char(1) | NULL | `'1'` | **INFERRED** — Whether to print employee/cashier name on receipt | Default `'1'` suggests "yes print". UNKNOWN exact semantics. |
| `num_of_copy` | int | NULL | `1` | **VERIFIED** — Number of receipt copies to print | Default 1; can be 2 or more for carbon-copy workflows. |

### 2.3 Barcode Label Settings

| Column | SQL Type | Nullable | Default | Classification | Evidence & Notes |
|---|---|---|---|---|---|
| `bar_name` | varchar(50) | NULL | none | **INFERRED** — Pharmacy name printed on barcode label | May be a shorter/alternative version of `com_name_ar` for labels. |
| `bar_tel` | varchar(50) | NULL | none | **INFERRED** — Phone number printed on barcode label | May differ from `tel`. |
| `p_bar_name` | char(1) | NULL | `'1'` | **INFERRED** — Whether to print pharmacy name on barcode label | Default `'1'` = yes. Exact semantics UNKNOWN without executable. |
| `p_bar_tel` | char(1) | NULL | `'1'` | **INFERRED** — Whether to print phone number on barcode label | Default `'1'` = yes. |
| `bar_type` | char(1) | NULL | `'0'` | **UNKNOWN** — Barcode symbology or paper type selector | `'0'` default. Cannot safely decode values without executable or business confirmation. Do not map to Code128/EAN13 without evidence. |
| `bar_size` | char(1) | NULL | `'0'` | **UNKNOWN** — Barcode label size selector | `'0'` default. Cannot safely decode label dimensions from column name alone. |

### 2.4 Operational and Business Configuration

| Column | SQL Type | Nullable | Default | Classification | Evidence & Notes |
|---|---|---|---|---|---|
| `mini_money` | money | NULL | `0` | **INFERRED** — Minimum transaction amount / change threshold | "mini_money" may represent the smallest monetary unit or a minimum sale floor. UNKNOWN exact enforcement. |
| `no_decimal` | char(1) | NULL | `0` | **INFERRED** — Whether to suppress decimal places in prices | Default `0` likely = "show decimals". If `'1'` = integer prices only. |
| `no_exp` | char(1) | NULL | `0` | **INFERRED** — Whether to suppress/ignore expiry date display or entry | Default `0` likely = "show expiry". If `'1'` = hide expiry. |
| `auto_unsaved` | char(1) | NULL | *(NULL in one row)* | **UNKNOWN** — Possibly auto-save or auto-recover toggle | The one row has NULL for this field (data quality: `co_inf` profile shows `auto_unsaved=1` nullable). Purpose entirely UNKNOWN without executable. |
| `syndicate_id` | decimal(18,0) | NULL | `1` | **UNKNOWN** — Possibly pharmacy syndicate/guild identifier | Could be a FK to a lookup of pharmacy syndicates or a license type. No matching table found in backup. |

### 2.5 Branch and Synchronization Metadata

| Column | SQL Type | Nullable | Default | Classification | Evidence & Notes |
|---|---|---|---|---|---|
| `branch_id` | int | NULL | `0` | **INFERRED** — This installation's branch identifier | `0` = head/main office. Used in multi-branch synchronization. |
| `master_branch_id` | int | NULL | `0` | **INFERRED** — Master/hub branch identifier for sync | In single-pharmacy installs, likely `0` = self. |
| `uid` | varchar(9) | NULL | none | **INFERRED** — Last user who updated this record | Standard audit column pattern seen elsewhere in schema. |
| `up_date` | datetime | NULL | `getdate()` | **INFERRED** — Last update timestamp | Standard audit timestamp. |

### 2.6 Online Synchronization Watermarks

| Column | SQL Type | Nullable | Default | Classification | Evidence & Notes |
|---|---|---|---|---|---|
| `online_product_id` | decimal(18,0) | NULL | none | **INFERRED** — High-water mark for online product sync | Tracks last synchronized product ID in a cloud/online variant. UNKNOWN scope. |
| `product_price_update_id` | decimal(18,0) | NULL | none | **INFERRED** — High-water mark for price sync | Same pattern as `online_product_id`. |
| `product_update_id` | decimal(18,0) | NULL | none | **INFERRED** — High-water mark for general product update sync | Same pattern. |
| `trans_id` | decimal(18,0) | NULL | none | **UNKNOWN** — Possibly transaction high-water mark | Purpose and sync scope UNKNOWN without executable. |

---

## 3. `barcode_temp` — Print-Job Staging Analysis

**Schema pattern:** 42 columns storing 6 "slots" (1–6), each with 7 fields:
- `co_telN` — Pharmacy phone for slot N
- `co_nameN` — Pharmacy name for slot N
- `barcodeN` — Barcode value for slot N (the scannable code)
- `nameN` — Product name for slot N
- `codeN` — Product internal code for slot N
- `expN` — Expiry date string for slot N
- `sellN` — Sell price for slot N

**Classification:** This table is a **temporary print-job staging buffer**, not a persistent settings table. The structure (denormalized multi-slot) implies the legacy app populated these slots before sending to the barcode printer, then cleared them. 2 rows exist in the backup — these are likely residual staging rows from a previous print operation, not configuration data.

**Decision:** `barcode_temp` does NOT migrate to PharmaCore. PharmaCore's barcode label printing will use a proper print request model (see `05_DATABASE_AND_MIGRATION_DESIGN.md`).

---

## 4. `Branches` — Settings-Related Column Analysis

The `Branches` table has **0 rows** in this backup (single-pharmacy installation). Schema analysis only.

| Column | Classification | Notes |
|---|---|---|
| `barcode_name` | **INFERRED** — Branch-level override for pharmacy name on barcode labels | Overrides `co_inf.bar_name` for specific branch. Zero rows = no data to migrate. |
| `barcode_tel` | **INFERRED** — Branch-level override for phone on barcode labels | Overrides `co_inf.bar_tel`. |
| `branch_ip1`, `branch_ip2` | **INFERRED** — Network IP addresses for this branch's workstations or printers | Cannot be safely interpreted as printer IP without evidence. Could be LAN connection config for synchronization. |
| `is_server` | **INFERRED** — Whether this branch acts as the synchronization server | `'0'` = client, `'1'` = server. Single-pharmacy setup = irrelevant. |
| `rep_last_*_id`, `rep_*_date` (many columns) | **INFERRED** — Replication/synchronization watermarks | These are NOT settings; they are operational sync state tracking. PharmaCore will not replicate this multi-branch sync architecture. |

---

## 5. `Products` — Settings-Related Columns

| Column | Type | Default | Classification | Notes |
|---|---|---|---|---|
| `product_print_barcode` | int | NOT NULL (no default) | **INFERRED** — Barcode print quantity for this product | An integer suggesting the number of barcode labels to print when receiving/stocking this product. 33,549 of 33,551 rows have duplicate values (data quality finding); many may be `0` or `1`. Owner decision required: does this belong in Products module as a stocking preference? |
| `no_print_name` | char(1) | `0` | **INFERRED** — Whether to suppress product name on barcode label | `0` = print name, `'1'` = hide name. Product-level override of global setting. |

---

## 6. `Stores` — Settings Assessment

8-column table (store_id, store_code, store_name_ar, store_name_en, active, insert_date, insert_uid, start_update_date). **No printing, barcode, or configuration columns.** Stores is a business domain entity, not a settings source.

---

## 7. Summary of Settings Categories by Evidence Strength

### A. Confirmed Migration Candidates (VERIFIED evidence, owner approval still needed for values)

1. Pharmacy Arabic name (`com_name_ar`)
2. Pharmacy English name (`com_name_en`)
3. Owner name (`owner`)
4. Manager name (`manegar`)
5. Primary telephone (`tel`)
6. Address (`address`)
7. Number of receipt copies (`num_of_copy`)
8. Pharmacy name on barcode label (`bar_name`)
9. Phone on barcode label (`bar_tel`)
10. Print pharmacy name on label flag (`p_bar_name`)
11. Print phone on label flag (`p_bar_tel`)

### B. INFERRED — Require Owner Confirmation Before Mapping

1. License numbers (`idl`, `ide`, `s_idl`, `s_ide`)
2. Receipt type/format selector (`s_print_type`)
3. Receipt intro/header text (`s_intro`, `s_co_name`, `s_co_tel`)
4. Receipt footer text (`s_finish`)
5. Print customer name on receipt (`s_cust`)
6. Print employee name on receipt (`s_emp`)
7. Minimum money / rounding (`mini_money`)
8. No decimal display (`no_decimal`)
9. No expiry display (`no_exp`)
10. Fax number (`fax`)
11. Branch/installation IDs (`branch_id`, `master_branch_id`)
12. Logo and image fields (storage strategy required)

### C. UNKNOWN — Cannot Be Safely Mapped Without Executable or Owner Confirmation

1. `bar_type` — barcode symbology enum values unknown
2. `bar_size` — label size enum values unknown
3. `auto_unsaved` — purpose entirely unclear; NULL in only row
4. `syndicate_id` — no reference table found; meaning unclear
5. `online_product_id`, `product_price_update_id`, `product_update_id`, `trans_id` — synchronization watermarks with no PharmaCore equivalent
6. `main_eg1`, `main_eg2` — image purpose unknown

### D. NOT Migrating

1. `barcode_temp` — temporary print job buffer, not settings
2. `Branches.*` — zero rows; multi-branch sync architecture not in PharmaCore Phase 1 scope
3. `id` (co_inf PK) — synthetic identity, no migration value
4. `up_date`, `uid` — will be replaced by PharmaCore audit columns
5. All synchronization watermarks (`online_*`, `trans_id`, `rep_*`)

---

## 8. Data Quality Notes for `co_inf`

- **One row confirmed.** The table was designed as a singleton configuration store.
- `auto_unsaved` is the only NULL column in the one existing row.
- Phone (`tel`) and address (`address`) have values in the backup but their format and completeness require owner validation before migration.
- `logo`, `main_eg1`, `main_eg2` are SQL Server `image` type (deprecated BLOB). Whether the pharmacy has an actual logo stored depends on application version; the schema supports it but the backup's presence/absence cannot be reported without reading binary data, which is prohibited.
- No foreign key constraints anywhere in the database, so `syndicate_id` has no provable referent.
