# Security, Exports, and Permissions

**Status:** ALIGNED WITH CENTRAL IDENTITY PERMISSION CATALOG
**Authority:** [Identity Central Permission Catalog](../identity-access/03_AUTHORIZATION_AND_PERMISSION_CATALOG.md)
**Date:** 2026-11-18

---

## 1. Central Permission Catalog Linkage

Reports permissions are capability- and scope-based, strictly enforced on the server-side via ASP.NET Core authorization policies and `ICurrentUserContext`. They map directly to the authoritative **PharmaCore Central Permission Catalog**:

| Reporting Capability | Authoritative Permission Code | Sensitivity | Description |
|---|---|---|---|
| View operational reports | `reports.operational.view` | MEDIUM | Sales quantities, inventory stock movement, standard purchase receipts |
| View financial reports | `reports.financial.view` | HIGH | Revenue, gross margin, cash summaries, supplier/customer ledgers |
| View employee activity & metrics | `reports.employee.view` | HIGH | Pharmacist and cashier shift productivity, bill counts, sales per staff |
| Export standard operational reports | `reports.export.standard` | MEDIUM | Export operational grids to PDF or Excel |
| Export sensitive / financial reports | `reports.export.sensitive` | CRITICAL | Export financial data, customer PII, debt records, or security audit logs |
| View migration & reconciliation reports | `reports.migration.view` | MEDIUM | Inspect legacy import reconciliation exceptions, rejected rows, and staging counts |

### Sensitive Field Scopes (Data-Field Level Authorization)
Even within an operational report, sensitive fields are masked unless the acting user holds the corresponding domain permission:
* Customer mobile phone & private contacts require: `customers.contact.view`
* Customer financial balance & debt limits require: `customers.financial.view`
* Supplier cost price & payment terms require: `purchases.financial.view`
* Cash register discrepancy & shift totals require: `cash.reconcile`

The server enforces store, role, employee, and data-field scope. The frontend only hides unavailable actions or masks fields (`••••••••`); it is not the security boundary.

---

## 2. Export Rules & Integrity

Exports must preserve the exact filters, date basis, status, scope, metric definitions, as-of time, and reconciliation warnings used on screen.

1. **Server-Side Bounds:** Enforce server-side maximum rows (e.g. 5,000 rows max per synchronous export) and bounded time ranges to protect PostgreSQL performance.
2. **Audit Logging:** Every export action generates an audit entry in `security_audit_log` recording: `actor_user_id`, `permission_used`, `report_name`, `date_range`, `filter_summary`, and `row_count`.
3. **No Leakage:** Never export credentials, raw passwords, session tokens, or unapproved source contact/financial data.
4. **Reconciliation Status Preservation:** An export of blocked or unreconciled metrics must be rejected or prominently watermarked with its blocking status (e.g. `"مسودة تسوية غير معتمدة"`). It must not turn an unverified legacy figure into an apparently clean, certified financial statement.

---

## 3. Privacy, Masking and Audit

Customer names/contacts and employee identifiers are personal or sensitive operational data.
* Minimize default columns returned by API endpoints.
* Redact sensitive parameters from HTTP request logs and error traces.
* Avoid query-string token leakage.
* Audit viewing and exporting of sensitive reports without recording raw source values in application logs.

---

## 4. Legacy Security Boundary

Legacy password hashes (`Employee.pass`) and opaque permission flags (`EMP_CONTROL`) are not report data and must never be displayed or exported.

A source actor reference can be shown only after Identity/Employees establishes the target mapping and permission scope (`v_historical_actor_map`). Any missing or unresolvable legacy mapping must display `غير محدد في المصدر` (Unknown Actor) or an equivalent approved state—never an invented or defaulted administrator identity.
