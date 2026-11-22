# PharmaCore logging and daily monitoring

## What is recorded

PharmaCore writes one structured JSONL file per local application day under the configured logging directory:

```text
logs/pharmacore-YYYY-MM-DD.jsonl
```

Each completed HTTP request records the method, path, status code, elapsed time, correlation ID, and authenticated user ID when available. Application and framework events retain their category, level, event ID, message, and safe exception summary. Request bodies, headers, cookies, passwords, session tokens, connection strings, and API keys are not recorded.

The console is an operator-friendly single-line view: message text stays white, categories and request paths use blue/cyan, and severity/status values use distinct colors. Daily files remain structured JSONL for searching and machine processing. Full stack traces are not printed by default. File writing is asynchronous and bounded so a slow disk cannot block an API request. If the bounded buffer is full, new file entries may be dropped; the API remains available.

## Platform view

Authorized reviewers open `/platform/logs` to select a day, filter by level, search the message/category/path, inspect summary counts, and open one event in a centered detail dialog. The endpoint uses the existing `identity.audit.view` permission because the view is an operational/security diagnostic surface and intentionally contains only redacted technical metadata.

The screen reads only allowlisted `pharmacore-YYYY-MM-DD.jsonl` files from the configured directory. It never accepts a filesystem path from the browser. Results are paginated and the reader caps the number of entries considered from one day through `Logging:File:MaxEntriesPerDay`.

## Configuration

The defaults are in `backend/src/PharmaCore.Api/appsettings.json`. Local secrets remain in the ignored `appsettings.Development.json` or environment configuration. `RetentionDays` controls cleanup of older daily files; it does not delete files from the current retention window.

The configured time zone is used for file rotation and file names, while every event timestamp remains UTC for deterministic correlation.
