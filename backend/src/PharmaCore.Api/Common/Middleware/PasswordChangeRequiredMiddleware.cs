using System.Security.Claims;

namespace PharmaCore.Api.Common.Middleware;

public sealed class PasswordChangeRequiredMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var mustChange = string.Equals(context.User.FindFirstValue("must_change_password"), "true", StringComparison.OrdinalIgnoreCase);
        var path = context.Request.Path.Value ?? string.Empty;
        var allowed = path.Equals("/api/auth/change-password", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/api/auth/logout", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/api/auth/me", StringComparison.OrdinalIgnoreCase);
        if (context.User.Identity?.IsAuthenticated == true && mustChange && path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) && !allowed)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { title = "يجب تغيير كلمة المرور قبل استخدام النظام.", status = 403, instance = path });
            return;
        }

        await next(context);
    }
}
