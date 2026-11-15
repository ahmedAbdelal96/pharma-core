# PharmaCore Database Business Ownership Analysis

Status: database-phase design and mandatory legacy-compatibility record. This document separates implemented foundation ownership from future proposals. Legacy conclusions are based on the isolated SQL Server restore described in the legacy inventory and relationship documents; they are requirements evidence, not optional future context.

## Implemented now

| Boundary | Owner | Implemented PostgreSQL responsibility | Evidence / decision |
|---|---|---|---|
| Platform | `Platform` | Installation identity and existing `platform_installations` table | Existing approved migration; preserved unchanged |
| System Settings | `SystemSettings` | Pharmacy profile attached one-to-one to an installation | `co_inf` has one row and identity/contact/configuration columns, but opaque operational flags remain unmapped |
| Users and permissions | `Identity` | User identity, roles, permissions, user-role and role-permission assignments | Legacy `Employee.username` and `user_login` prove historical account/session concepts; legacy password values are not reused |
| Employees | `Employees` | Employee identity, lifecycle status, and optional link to a user account | `Employee` has five records and a strong `emp_id` relationship to control/session data; salary/HR fields are excluded |

## Not implemented

- Operational settings catalog/value storage: no universal key-value table is created while setting categories, owners, validation, and audit semantics are undecided.
- Authentication workflows: no passwords, password hashes, tokens, login endpoints, reset flows, lockout rules, or authorization APIs.
- Employee payroll, attendance, salary, contracts, commission, custody, or HR workflows.
- Products, inventory, batches, barcodes, suppliers, purchasing, sales, returns, payments, reporting, branches, or legacy import tables.
- Multi-tenancy, SaaS subscriptions, RLS, multi-branch accounting, distributed infrastructure, queues, caches, or EAV.

## Legacy evidence

- `co_inf`: one row; likely pharmacy/company profile and operational configuration. This is INFERRED, not a complete settings contract.
- `Employee`: five rows; all have a legacy password-field value, so no value may be copied into the new system.
- `user_login`: 2,065 historical login/session rows and five distinct user ids; this is session history, not a safe user-account source by itself.
- `EMP_CONTROL`: five rows join exactly to `Employee.emp_id`, but its opaque flags cannot define the new permission catalog without application-code review.
- `Companys`, `Vendor`, `Customer`, product, transaction, and financial tables contain meaningful operational history but are outside this phase's implemented schema.

## Ownership rules for future modules

- Settings own configuration intent and validation; domain modules own business data and calculations.
- Identity owns account, role, and permission definitions; feature modules request a small public authorization contract rather than reading identity tables directly.
- Employees own employment identity and lifecycle. A user account is optional; an employee is not automatically an account, and an account is not automatically an employee.
- PostgreSQL is authoritative for runtime records after migration/import, while the legacy system remains the required compatibility source during design. Legacy identifiers and history must be preserved or explicitly rejected through an approved mapping and reconciliation record before target tables are relied on.
