# Security, Exports, and Permissions

## Permission model

Reports permissions are capability- and scope-based, not “can see the menu” only. Separate at least:

- view operational report;
- view customer-identifying fields;
- view employee performance;
- view financial metrics;
- view migration/reconciliation exceptions;
- export a report;
- export sensitive/customer/financial fields;
- manage saved report definitions, if later approved.

The server enforces store, role, employee, and data-field scope. The frontend only hides unavailable actions; it is not the security boundary.

## Export rules

Exports must preserve the exact filters, date basis, status, scope, metric definitions, as-of time, and reconciliation warnings used on screen. Enforce server-side maximum rows and time ranges, stream bounded output, and audit actor, report ID/version, scope, columns, reason, and outcome. Never export credentials, raw passwords, tokens, secrets, or unapproved source contact/financial data.

An export of blocked or unreconciled metrics must be rejected or explicitly marked with the blocking status; it must not turn a warning into a clean spreadsheet.

## Privacy and audit

Customer names/contacts and employee identifiers are personal or sensitive operational data. Minimize default columns, redact logs, avoid query-string leakage, and use short-lived authorized download tokens if asynchronous export is later approved. Audit viewing/exporting sensitive reports without recording raw source values in application logs.

## Legacy security boundary

Legacy password hashes and opaque permission flags are not report data and must never be reused or displayed. A source actor reference can be shown only after Identity/Employees establishes the target mapping and permission scope. A missing mapping must display `غير محدد في المصدر` or an equivalent approved state—not an invented user.
