using Microsoft.AspNetCore.Authorization;
using PharmaCore.Api.Common.Auditing;

namespace PharmaCore.Api.Common.Middleware;

public sealed class DeniedAuditMiddleware(RequestDelegate next, ILogger<DeniedAuditMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, IAuditService auditService)
    {
        await next(context);
        if (context.Response.StatusCode is not (StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
            || context.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is null)
        {
            return;
        }

        try
        {
            await auditService.RecordAndSaveAsync(new AuditEventData(
                context.Response.StatusCode == StatusCodes.Status401Unauthorized ? "AUTHENTICATION_DENIED" : "AUTHORIZATION_DENIED",
                "identity",
                "protected_request",
                "DENIED",
                ResourceType: "http_endpoint",
                ResourceId: context.Request.Path,
                Reason: context.Response.StatusCode.ToString(),
                After: AuditEvidence.Fields(("method", context.Request.Method), ("path", context.Request.Path.ToString()))), context.RequestAborted);
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                new EventId(2001, "DeniedAuditUnavailable"),
                "Unable to record denied request audit event for {Path}. {ExceptionType}: {ExceptionMessage}",
                context.Request.Path,
                exception.GetType().Name,
                exception.Message);
        }
    }
}
