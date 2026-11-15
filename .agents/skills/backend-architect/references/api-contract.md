# PharmaCore API contract

This repository's current API contract takes precedence over generic REST templates.

## Routes and success bodies

Use the existing /api/<module> convention. Do not add URL versioning, action naming conventions, or an envelope without an approved contract decision.

Successful responses are direct JSON DTO/object bodies. The Platform endpoint currently returns PlatformStatusResponse directly. For future lists, use the shared PageRequest, PagedResult<T>, and database-level pagination already in Common/Pagination/. Do not wrap existing responses in { data, meta }.

Use explicit DTOs; never return EF entities. Forward CancellationToken into I/O.

## Status codes

Use conventional codes consistently:

- 200 for successful reads/updates/actions.
- 201 with a location for an approved create endpoint.
- 204 when there is no response body.
- 400 for malformed input or model validation.
- 401 when credentials are missing or invalid.
- 403 when an authenticated caller lacks access.
- 404 when the resource is not available to the caller.
- 409 for a state or concurrency conflict.
- 422 only for an approved business rule that is valid but cannot be performed.
- 503 for a known unavailable dependency or application data-integrity/availability condition.
- 500 for unexpected failures with a generic body.

## Errors

Use ASP.NET Core ProblemDetails and the centralized GlobalExceptionHandler. The current contract includes status, title, detail, and instance; a traceId extension; an errors extension for the existing validation exception path; and X-Correlation-ID as the request correlation response header.

Do not require a stable error code, timestamp, details object, or RFC envelope extension unless the product contract approves and implements it. Never expose stack traces, SQL, table names, credentials, or internal exception messages in 5xx responses.

## Pagination

PageRequest currently defaults to page 1 and size 25, bounds page size to 100, and clamps invalid values to safe bounds. Preserve that behavior unless a deliberate contract change is requested. New list endpoints must paginate in SQL, apply a stable OrderBy before Skip/Take, and use explicit filter/sort allowlists when user input is involved.

## Formats

Use camelCase JSON as produced by the existing ASP.NET Core configuration. Serialize UTC instants consistently. Use decimal for backend money and explicit precision; never duplicate authoritative totals or stock calculations in a client. Preserve date-only or month/year semantics when the approved pharmacy domain defines them.

## Frontend coordination

The frontend calls the one shared API client in frontend/src/common/api/, reads direct DTOs, and maps ProblemDetails to ApiError. If a backend contract changes, update the DTO/service, tests, and relevant E2E flow together.

