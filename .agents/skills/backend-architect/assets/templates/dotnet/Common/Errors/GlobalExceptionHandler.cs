using System.Data.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace __RootNamespace__.Common.Errors;

/// <summary>
/// The ONLY place that decides what an error looks like on the wire.
/// Expected errors (AppException) keep their code/message; database errors map to stable safe codes;
/// anything unknown becomes a generic 500 whose details are logged with the traceId, never returned.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problems, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private sealed record Mapped(int Status, string Code, string Detail, IReadOnlyList<FieldError>? Errors = null, IReadOnlyDictionary<string, object?>? Details = null);

    /// <summary>PostgreSQL SQLSTATE codes translated to safe client-facing problems.</summary>
    private static readonly Dictionary<string, Mapped> DatabaseErrors = new()
    {
        ["23505"] = new(409, "DUPLICATE_VALUE", "A record with the same unique value already exists"),
        ["23503"] = new(409, "REFERENCE_VIOLATION", "The operation conflicts with related records"),
        ["23514"] = new(422, ErrorCodes.BusinessRuleViolation, "The data violates a business constraint"),
        ["22P02"] = new(400, ErrorCodes.ValidationFailed, "A value has an invalid format"),
        ["22003"] = new(400, ErrorCodes.ValidationFailed, "A numeric value is out of range"),
        ["22001"] = new(400, ErrorCodes.ValidationFailed, "A value is too long"),
        ["40001"] = new(409, "CONCURRENT_UPDATE", "The request conflicted with another one. Please retry"),
        ["40P01"] = new(409, "CONCURRENT_UPDATE", "The request conflicted with another one. Please retry"),
        ["55P03"] = new(409, "RESOURCE_LOCKED", "The resource is being modified. Please retry"),
        ["57014"] = new(503, ErrorCodes.ServiceUnavailable, "The request took too long. Please retry"),
    };

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        // The client went away: nothing to answer, and it is not an error worth logging.
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested) return true;

        var mapped = Map(exception);

        if (mapped.Status >= 500)
            logger.LogError(exception, "Unhandled error {Code} (trace {TraceId})", mapped.Code, context.TraceIdentifier);
        else
            logger.LogWarning("Request failed {Status} {Code} (trace {TraceId})", mapped.Status, mapped.Code, context.TraceIdentifier);

        context.Response.StatusCode = mapped.Status;
        var detail = mapped.Status >= 500
            ? $"Unexpected error. Quote this reference when reporting: {context.TraceIdentifier}"
            : mapped.Detail;

        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = ProblemFactory.Create(context, mapped.Status, mapped.Code, detail, mapped.Errors, mapped.Details),
        });
    }

    private static Mapped Map(Exception exception)
    {
        if (exception is AppException app)
            return new(app.StatusCode, app.Code, app.Message, app.Errors, app.Details);

        if (exception is BadHttpRequestException bad)
            return new(bad.StatusCode, ErrorCodes.ForStatus(bad.StatusCode), "The request could not be read");

        // EF Core wraps driver errors (DbUpdateException -> PostgresException), so walk the chain.
        for (var inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is DbException { SqlState: { } state } && DatabaseErrors.TryGetValue(state, out var known))
                return known;
        }

        return new(StatusCodes.Status500InternalServerError, ErrorCodes.InternalError, "Unexpected error");
    }
}
