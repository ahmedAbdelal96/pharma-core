# Errors, logging, and audit in PharmaCore

## Current error path

The application registers AddProblemDetails and GlobalExceptionHandler. Validation exceptions become 400 responses; known application availability/data-integrity failures can become safe 503 responses; unexpected failures become generic 500 responses. The handler logs server-side details and does not send internals to the client.

Use the existing ProblemDetails pipeline. Do not add controller try/catch blocks, response envelopes, or a second exception mapper. Add a new exception type only when its status and safe client detail are meaningful; cover it with a regression test.

## Correlation and logs

CorrelationIdMiddleware creates or echoes X-Correlation-ID and exposes it on the response. Preserve that exact header contract. Logging uses structured JSON console output. Never log passwords, tokens, connection strings, pharmacy customer data, or full request bodies by default.

A correlation ID is diagnostics, not an authorization mechanism. Keep authentication and permission decisions in ASP.NET Core authorization.

## Audit

The Identity foundation has one shared `IAuditService` boundary. The owning service records the event inside the same EF Core unit of work as the successful mutation so the audit row cannot commit independently. Every event has a stable module/action/result/context contract; before/after payloads must be constructed through `AuditEvidence.Fields(...)`, which is an allowlist boundary and never receives passwords, password hashes, session tokens, or secrets.

Denied and failed requests are recorded separately from successful mutations. The database migration `20261119003000_IdentityFinalHardening` installs an append-only PostgreSQL trigger on `security_audit_log`; the normal application role cannot UPDATE or DELETE audit rows. Any maintenance exception must use an explicitly controlled database maintenance role and an approved operational record. Future modules must document their event vocabulary, actor/source identifiers, before/after fields, correlation ID, and transaction boundary before writing audit events.

