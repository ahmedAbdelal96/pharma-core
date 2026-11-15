using __RootNamespace__.Common.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace __RootNamespace__.Common.Security;

/// <summary>
/// By default a failed authorization answers 401/403 with an EMPTY body, which breaks the unified error contract.
/// This keeps the framework behaviour (status, WWW-Authenticate) and adds the standard problem body.
/// </summary>
public sealed class ProblemAuthorizationResultHandler(IProblemDetailsService problems) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult result)
    {
        if (result.Succeeded)
        {
            await next(context);
            return;
        }

        var challenged = result.Challenged;
        await _default.HandleAsync(next, context, policy, result);
        if (context.Response.HasStarted) return;

        var status = challenged ? StatusCodes.Status401Unauthorized : StatusCodes.Status403Forbidden;
        context.Response.StatusCode = status;
        await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = ProblemFactory.Create(
                context,
                status,
                challenged ? ErrorCodes.Unauthenticated : ErrorCodes.Forbidden,
                challenged ? "Authentication is required" : "You do not have permission to perform this action"),
        });
    }
}
