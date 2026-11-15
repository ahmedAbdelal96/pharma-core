# Errors, logging, and audit in PharmaCore

## Current error path

The application registers AddProblemDetails and GlobalExceptionHandler. Validation exceptions become 400 responses; known application availability/data-integrity failures can become safe 503 responses; unexpected failures become generic 500 responses. The handler logs server-side details and does not send internals to the client.

Use the existing ProblemDetails pipeline. Do not add controller try/catch blocks, response envelopes, or a second exception mapper. Add a new exception type only when its status and safe client detail are meaningful; cover it with a regression test.

## Correlation and logs

CorrelationIdMiddleware creates or echoes X-Correlation-ID and exposes it on the response. Preserve that exact header contract. Logging uses structured JSON console output. Never log passwords, tokens, connection strings, pharmacy customer data, or full request bodies by default.

A correlation ID is diagnostics, not an authorization mechanism. Keep authentication and permission decisions in ASP.NET Core authorization.

## Audit

There is no speculative audit subsystem in the current foundation. When an approved business workflow needs auditability, define the actor, action, entity, before/after or reason, retention, and transaction boundary first. Do not add an audit table or generic audit abstraction merely because this reference mentions it.

