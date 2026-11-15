# PharmaCore performance guidance

Start with correct, measurable behavior in the single ASP.NET Core/PostgreSQL deployment.

- Use async cancellation-aware EF Core calls.
- Paginate every approved list endpoint at the database level.
- Project read-only queries and use AsNoTracking where appropriate.
- Add stable ordering before Skip/Take.
- Avoid N+1 queries, uncontrolled includes, full-table client filtering, and unbounded exports.
- Add indexes based on real filters/joins and inspect EXPLAIN for measured hot queries.
- Use timeouts and bounded retries only for idempotent, justified work.
- Add caching, queues, background workers, or distributed infrastructure only after a measured requirement and approved design.
- Keep transactions short and do not call remote services inside them.

Do not claim scale, latency, or capacity from a build or a small local test. Record the dataset and measurement when performance is part of the task.

