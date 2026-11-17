# SQL Server to PostgreSQL Mapping Matrix

This is a mandatory compatibility and import-readiness matrix, not an import execution record. No legacy rows were copied into PharmaCore PostgreSQL. No target table may be treated as migration-safe without an explicit mapping decision for every relevant source field, identifier, relationship, and history record.

| Legacy source | Evidence | PostgreSQL target | Status | Transformation / decision |
|---|---|---|---|---|
| `co_inf` | One row; pharmacy/company names, contact fields, opaque flags, image columns | `pharmacy_profiles` | Proposed source mapping; target table implemented empty | Preserve source states exactly: `tel`/`address` are non-null blank, while `com_name_en`/`owner`/`manegar` are missing in the isolated backup. Do not map opaque flags or images by name alone. |
| `Employee.emp_id`, `emp_code`, `emp_name_ar`, `emp_name_en`, phone, hire/work dates, active/deleted flags | Five rows; `emp_id` joins control/session tables; active/deleted semantics require review | `employees` | Target implemented and corrected for compatibility; import not run | Preserve `emp_id` in `employees.legacy_employee_id`; retain Arabic and English names separately; code is nullable/unique in the target because the source does not enforce non-null uniqueness; map status only after semantic approval; do not map salary, permission flags, or password |
| `Employee.username` | Five non-empty usernames; legacy password values present | `user_accounts` | Proposed only | Username can be reviewed as an identity candidate; never copy `pass`; new credentials require a new approved authentication workflow |
| `user_login` | 2,065 session/history rows, five distinct user ids | No target in foundation | Deferred | Historical session data is not an account catalog; retain only if a security/audit requirement and retention policy are approved |
| `EMP_CONTROL` | Five exact joins to employee ids; opaque A/B flags | `permissions` / role assignments | Deferred | Do not translate opaque flags into permissions without application-code and owner confirmation |
| `Jobs` | Eight rows; `Employee.job_id` joins with no orphan rows | No target in foundation | Proposed | Define job/position ownership and privacy before adding a catalog |
| `Companys` | 1,221 supplier/company-like rows | Future suppliers/companies | Deferred | Requires product-domain approval, duplicate rules, and relationship clarification |
| `Products`, `Product_Amount`, `Product_Vendor`, units, groups, descriptions | Product and stock structures with 33,551 products and verified key joins | Future Products/Inventory | Deferred | Never mirror source tables blindly; design batches, units, barcodes, price semantics, and reconciliation first |
| `Vendor`, `Purchase_header`, `Purchase_details` | Verified purchase/vendor/store/product joins | Future Purchases | Deferred | Preserve source identifiers only through an approved import adapter and financial reconciliation |
| `Sales_header`, `Sales_details`, returns | Verified sales/detail/product/store/employee joins; sentinel customer values and missing dates exist | Future Sales | Deferred | Define posting, returns, payments, and historical-date policies before mapping |
| `Customer`, `Gedo_Financial`, `Account_Tree`, cash/financial tables | Financial/customer history with legacy sentinel and mixed numeric semantics | Future Customers/Finance | Deferred | Requires separate business and reconciliation scope; no financial table is part of this migration |

## Common transformations

- SQL Server `money` and `float` are not copied as-is; future PostgreSQL financial values use explicit `numeric` precision and scale after domain decisions.
- SQL Server `datetime`/`smalldatetime` fields become either UTC instants or PostgreSQL `date` according to verified semantics; no blanket conversion is safe.
- SQL Server integer/decimal identifiers are not reused as new primary keys. Preserve source identifiers in a future import map with source-system and source-table context.
- `char(1)` flags require a documented value mapping; `0/1`, blank, and other values must not be assumed equivalent to boolean.
- Null, zero, and sentinel values are distinct input states. Mapping rules must classify them explicitly and report rejects.

## Identity and employee field-level mapping

The following decisions are based on the restored legacy schema and safe aggregates. They are deliberately explicit so that the cleaner PostgreSQL model remains connected to the source system.

| Legacy field | PostgreSQL target | Decision / reconciliation rule |
|---|---|---|
| `Employee.emp_id` (`decimal(18,0)`) | `employees.legacy_employee_id` (`bigint`, nullable, unique when present) | `VERIFIED` source key: exact joins exist from `user_login` and `EMP_CONTROL`. Reject overflow, duplicate source ids, or ambiguous source-system/table scope; retain the key for reconciliation. |
| `Employee.emp_code` (`varchar(20)`) | `employees.employee_code` (`varchar(50)`, nullable, unique) | `VERIFIED` source field; the source permits null/duplicate values even though this backup has five populated values. Do not synthesize a code. Resolve duplicate non-null values before import. |
| `Employee.emp_name_ar` | `employees.name_ar` | `VERIFIED` and required for the current target. Preserve the Arabic value; reject blank values rather than substituting another field. |
| `Employee.emp_name_en` | `employees.name_en` | `VERIFIED` and preserved as nullable. It must not be collapsed into the Arabic name or discarded. |
| `Employee.hire_date` | `employees.hired_on` | `VERIFIED` date candidate; map as a date-only value after confirming the source's business meaning. No timezone conversion. |
| `Employee.work_date` | No current target | `UNKNOWN`: do not assume it means hire date. Requires owner decision and a field-level migration rule. |
| `Employee.birth_date` | No current target | `DEFERRED` pending privacy/HR scope; preserve in staging or an approved mapping record if import scope requires it. |
| `Employee.mobile`, `home_tel`, `address`, `card_id`, `card_date`, `card_place` | No current target | `DEFERRED`, not silently dropped. Requires privacy and employee-profile decisions. `phone_number` is not populated by default until the source field precedence is approved. |
| `Employee.active`, `Employee.deleted` | `employees.is_active` only after approval | `VERIFIED` source columns but `UNKNOWN` business semantics; the analyzed backup has all values `0`. Never use the PostgreSQL default `true` as an import value. |
| `Employee.username` | `user_accounts.username`, linked through the employee mapping | `VERIFIED` candidate identity source for five employees. Normalize deterministically and reconcile collisions; no account is created solely from a login-history row. |
| `Employee.pass` | No target | `FORBIDDEN`: legacy password values are unverified and must never be copied or reused. New credentials require a separate secure authentication workflow. |
| `Employee.job_id` | No current target | `VERIFIED` relationship to eight `Jobs` rows; defer until a job/position catalog and ownership are approved. Do not store an invented label. |
| Employee permission columns and `EMP_CONTROL` flags | No direct target mapping | `VERIFIED` opaque flags, `UNKNOWN` meaning. Do not translate them to `permissions`, roles, or assignments without application-code review and owner approval. |
| Salary, commission, cash, custody, and other HR/accounting fields | No current target | `DEFERRED` to approved payroll/HR/accounting scope; no silent loss or defaulting. |

## User, role, permission, and login-history compatibility

The legacy source does not expose normalized user, role, permission, or assignment tables. `Employee` is the current account identity candidate, `user_login` is historical login/session data (2,065 rows and five distinct user ids), and `EMP_CONTROL` contains opaque employee-linked flags. Therefore:

- `user_accounts`, `roles`, `permissions`, `user_roles`, and `role_permissions` are clean target foundations, not proof that legacy authorization has been imported.
- No default role or permission assignment may be invented for migrated employees.
- `user_login` retention/import needs a security and audit decision; it is not silently mapped to `last_authenticated_at_utc`.
- A future identity migration must reconcile employee ids, usernames, duplicate normalization, account lifecycle semantics, and credential reset/invitation flow without transferring `pass` values.
