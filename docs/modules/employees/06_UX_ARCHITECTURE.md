# 06 — Employees UX Architecture

**Status:** REVIEWED DESIGN — OWNER APPROVAL REQUIRED

The Employees experience is Arabic-first, natural Egyptian pharmacy terminology, RTL, keyboard accessible, and responsive. Use the shared design system and `BidiText` for employee codes, legacy IDs, dates, and numbers. Do not create module-private table/form primitives.

## Screens

- Employee list: بحث الموظفين، الكود، الوظيفة، الحالة، حالة ربط الحساب، pagination, and permission-aware columns.
- Employee detail drawer: بيانات الموظف، الوظيفة، حالة الخدمة، ربط الحساب، مصدر البيانات، and audit history.
- Add/edit form: الاسم بالعربي، الاسم بالإنجليزي (اختياري)، الكود، الوظيفة، الهاتف only when supplied, and status with clear confirmation.
- Migration review: legacy ID, source status, mapping result, unresolved reason, and reconciliation evidence; never show a password.

Required states are loading, empty, error, forbidden, stale/conflict, duplicate-code, unresolved-job, and successful/failed mutation. Sensitive fields are absent unless authorized. Account actions route to Identity and do not expose technical permission IDs or raw legacy flags to ordinary staff.
