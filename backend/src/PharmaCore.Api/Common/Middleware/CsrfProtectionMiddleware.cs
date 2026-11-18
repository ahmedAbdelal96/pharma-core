using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Authentication;
using PharmaCore.Api.Common.Security;
using SessionSecurityOptions = PharmaCore.Api.Common.Authentication.SessionOptions;

namespace PharmaCore.Api.Common.Middleware;

public sealed class CsrfProtectionMiddleware(
    RequestDelegate next,
    IOptions<CsrfOptions> options,
    IOptions<SessionSecurityOptions> sessionOptions,
    ILogger<CsrfProtectionMiddleware> logger)
{
    private static readonly HashSet<string> MutationMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    public async Task InvokeAsync(HttpContext context)
    {
        if (MutationMethods.Contains(context.Request.Method)
            && context.Request.Cookies.ContainsKey(sessionOptions.Value.CookieName)
            && !IsTrustedRequest(context))
        {
            logger.LogWarning("Rejected cookie-authenticated mutation with an untrusted origin. Path: {Path}", context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                title = "تم رفض الطلب لأسباب أمنية.",
                status = StatusCodes.Status403Forbidden,
                instance = context.Request.Path.Value
            });
            return;
        }

        await next(context);
    }

    private bool IsTrustedRequest(HttpContext context)
    {
        var origin = context.Request.Headers.Origin.ToString();
        if (string.IsNullOrWhiteSpace(origin))
        {
            origin = TryGetOriginFromReferer(context.Request.Headers.Referer.ToString());
        }

        if (string.IsNullOrWhiteSpace(origin))
        {
            return false;
        }

        if (options.Value.AllowedOrigins.Any(item => string.Equals(item.TrimEnd('/'), origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var requestOrigin = $"{context.Request.Scheme}://{context.Request.Host}".TrimEnd('/');
        return string.Equals(requestOrigin, origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryGetOriginFromReferer(string referer)
    {
        return Uri.TryCreate(referer, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : null;
    }
}
