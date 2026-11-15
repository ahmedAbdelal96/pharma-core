using System.Text.RegularExpressions;

namespace __RootNamespace__.Common.Http;

/// <summary>
/// First middleware in the pipeline. Reuses a well-formed inbound X-Request-Id (so traces span the gateway and
/// this service) or creates one, exposes it as HttpContext.TraceIdentifier, echoes it back and adds it to every
/// log line written during the request.
/// </summary>
public sealed partial class RequestIdMiddleware(RequestDelegate next, ILogger<RequestIdMiddleware> logger)
{
    public const string HeaderName = "X-Request-Id";

    [GeneratedRegex("^[A-Za-z0-9._-]{8,64}$")]
    private static partial Regex SafeId();

    public async Task InvokeAsync(HttpContext context)
    {
        var inbound = context.Request.Headers[HeaderName].FirstOrDefault();
        var requestId = inbound is not null && SafeId().IsMatch(inbound) ? inbound : Guid.NewGuid().ToString("D");

        context.TraceIdentifier = requestId;
        context.Response.Headers[HeaderName] = requestId;

        using (logger.BeginScope(new Dictionary<string, object> { ["RequestId"] = requestId }))
        {
            await next(context);
        }
    }
}
