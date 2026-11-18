# 06 — Security, Privacy, and Historical Attribution

**Status:** REVIEWED SECURITY BOUNDARY — OWNER APPROVAL REQUIRED

## Non-negotiable protections

- Never connect runtime/development application code to the live legacy database.
- Use only the dated isolated LocalDB restore and aggregate-only SQL unless a separately approved sanitized rehearsal permits controlled records.
- Never select, export, log, commit, or display legacy `Employee.pass`; do not reuse or verify it as a credential.
- Never promote `EMP_CONTROL` or Employee inline flags to modern permissions without per-field owner approval. Default is zero legacy-derived permissions.
- Treat Employee, Customer, Vendor, contact, national-ID, salary/commission, financial, login-history, workstation, and transaction data as restricted according to field sensitivity.
- Do not put raw records, passwords, tokens, session secrets, production connection strings, or backups in Git.

## Historical actors

The stable historical actor is the source employee identity and source actor value, not the current account alone. Preserve source table/key and raw actor reference. Resolve to a current Employee and account only when the mapping is reviewed. If the employee has no account, retain an `EmployeeOnly`/historical state; if the source actor is unknown, retain `UnresolvedActor`. Never map it to the new OWNER, a service account, or a sentinel user.

`user_login` is historical session evidence. A null `end_time` is not a current PharmaCore session. New sessions are created only by Identity after new credential enrollment. Rehire or account replacement never rewrites old transaction authorship.

## Access and audit

LegacyImport operations require explicit catalog capabilities, including `legacy.staging.view`, `legacy.rejects.review`, `legacy.mappings.approve`, `legacy.import.initiate`, and the separately audited `legacy.cutover.authorize`. Store scope is explicit; missing scope denies access. Every mapping, exception decision, approval, retry, rejection, and cutover action is audited without storing secrets.

The import operator can inspect evidence but cannot bypass domain acceptance. A domain owner can accept business meaning only within their owned contract. No single operator action both changes mappings and silently authorizes final cutover.
