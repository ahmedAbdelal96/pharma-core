using Xunit;

// Every integration fixture intentionally uses the same disposable PostgreSQL
// database and truncates its owned tables before seeding. Keep the fixtures
// serial so one module cannot reset another module's live acceptance data.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
