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
                "FAILURE",
                ResourceType: "http_endpoint",
                ResourceId: context.Request.Path,
                Reason: context.Response.StatusCode.ToString()), context.RequestAborted);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to record denied request audit event for {Path}.", context.Request.Path);
        }
    }
}
