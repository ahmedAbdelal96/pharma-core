using System.Diagnostics;
using System.Security.Claims;

namespace PharmaCore.Api.Common.Middleware;

public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await next(context);
        }
        finally
        {
            stopwatch.Stop();
            var statusCode = context.Response.StatusCode;
            var level = statusCode >= 500
                ? LogLevel.Error
                : statusCode >= 400
                    ? LogLevel.Warning
                    : LogLevel.Information;
            var eventId = new EventId(1001, "RequestCompleted");
            logger.Log(level, eventId, "HTTP {Method} {Path} completed with {StatusCode} in {DurationMs} ms ({CorrelationId}, {UserId})", context.Request.Method, context.Request.Path.Value ?? "/", statusCode, stopwatch.Elapsed.TotalMilliseconds, GetCorrelationId(context), GetUserId(context));
        }
    }

    private static string GetCorrelationId(HttpContext context)
        => context.Items["X-Correlation-ID"] as string
            ?? Activity.Current?.TraceId.ToString()
            ?? context.TraceIdentifier;

    private static string GetUserId(HttpContext context)
        => context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
}
