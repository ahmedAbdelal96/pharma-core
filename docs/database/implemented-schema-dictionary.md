# Implemented PostgreSQL Schema Dictionary

This dictionary describes only tables implemented by the database foundation migration. It contains no legacy records.

## Existing Platform table

### `platform_installations`

Preserved from the existing migration. It stores technical product/environment identity and remains owned by `Platform`.

| Column | Type | Rules |
|---|---|---|
| `id` | `uuid` | Primary key; existing mapping preserved |
| `product_name` | `varchar(100)` | Required |
| `environment_name` | `varchar(50)` | Required |
| `created_at_utc` | `timestamptz` | Required |

## System Settings

### `pharmacy_profiles`

One optional profile per installation. It is intentionally not a general settings bag.

| Column | Type | Rules |
|---|---|---|
| `id` | `uuid` | Primary key |
| `platform_installation_id` | `uuid` | Required, unique FK to `platform_installations`, restrict delete |
| `name_ar` | `varchar(200)` | Required, non-empty check |
| `name_en` | `varchar(200)` | Optional |
| `phone` | `varchar(50)` | Optional |
| `address` | `varchar(500)` | Optional |
| `created_at_utc` | `timestamptz` | Required |
| `updated_at_utc` | `timestamptz` | Required |

## Identity

### `user_accounts`

Account identity and lifecycle metadata only. No password or token column exists.

| Column | Type | Rules |
|---|---|---|
| `id` | `uuid` | Primary key |
| `username` | `varchar(100)` | Required |
| `normalized_username` | `varchar(100)` | Required, unique, non-empty; case-insensitive identity is handled by normalization |
| `display_name` | `varchar(200)` | Required, non-empty |
| `is_active` | `boolean` | Required, default true |
| `created_at_utc` | `timestamptz` | Required |
| `updated_at_utc` | `timestamptz` | Required |
| `last_authenticated_at_utc` | `timestamptz` | Optional metadata; not a login implementation |

### `roles`

Named role definitions with lifecycle flags. No default role catalog is seeded.

### `permissions`

Named permission definitions with lifecycle flags. Permission codes remain product decisions and are not imported from opaque legacy flags.

### `user_roles` and `role_permissions`

Explicit many-to-many assignment tables with composite primary keys, required timestamps, and restricted deletes.

## Employees

### `employees`

Employment identity and lifecycle only. It does not model payroll, attendance, salaries, contracts, or permissions.

| Column | Type | Rules |
|---|---|---|
| `id` | `uuid` | Primary key |
| `legacy_employee_id` | `bigint` | Optional source `Employee.emp_id`, unique when present; retained for migration reconciliation |
| `employee_code` | `varchar(50)` | Optional, unique when present, non-empty when present; source permits null/duplicates |
| `name_ar` | `varchar(200)` | Required, non-empty; preserves legacy `emp_name_ar` |
| `name_en` | `varchar(200)` | Optional, non-empty when present; preserves legacy `emp_name_en` |
| `phone_number` | `varchar(50)` | Optional |
| `hired_on` | `date` | Optional; date semantics, not an instant |
| `is_active` | `boolean` | Required, default true |
| `user_account_id` | `uuid` | Optional unique FK to `user_accounts`, set null on delete |
| `created_at_utc` | `timestamptz` | Required |
| `updated_at_utc` | `timestamptz` | Required |

## Seeding

Only the existing Platform installation seed remains. No real legacy users, employees, roles, permissions, pharmacy profile, password material, or business records are seeded.
