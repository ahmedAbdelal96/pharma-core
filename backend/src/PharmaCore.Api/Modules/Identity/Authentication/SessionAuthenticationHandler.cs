using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Authentication;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Identity.Entities;

using SessionSecurityOptions = PharmaCore.Api.Common.Authentication.SessionOptions;

#pragma warning disable CS0618

namespace PharmaCore.Api.Modules.Identity.Authentication;

public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ISystemClock clock,
    PharmaCoreDbContext dbContext,
    IPermissionService permissionService,
    IOptions<SessionSecurityOptions> sessionOptions,
    IHostEnvironment hostEnvironment,
    IClock applicationClock) : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, logger, encoder, clock)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var rawToken = Request.Cookies[sessionOptions.Value.CookieName];
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return AuthenticateResult.NoResult();
        }

        var tokenHash = HashToken(rawToken);
        var now = applicationClock.UtcNow;
        var session = await dbContext.UserSessions
            .AsNoTracking()
            .Where(item => item.SessionTokenHash == tokenHash && item.RevokedAtUtc == null && item.ExpiresAtUtc > now)
            .Select(item => new
            {
                item.Id,
                item.UserAccountId,
                item.LastSeenAtUtc,
                item.ExpiresAtUtc,
                Username = item.UserAccount.Username,
                DisplayName = item.UserAccount.DisplayName,
                Status = item.UserAccount.Status,
                MustChangePassword = item.UserAccount.Credential != null && item.UserAccount.Credential.MustChangeOnNextLogin
            })
            .SingleOrDefaultAsync(Context.RequestAborted);

        if (session is null || session.Status != AccountStatus.Active)
        {
            return AuthenticateResult.NoResult();
        }

        var permissions = await permissionService.ResolveEffectivePermissionsAsync(session.UserAccountId, cancellationToken: Context.RequestAborted);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, session.UserAccountId.ToString()),
            new(ClaimTypes.Name, session.Username),
            new("display_name", session.DisplayName),
            new("session_id", session.Id.ToString()),
            new("must_change_password", session.MustChangePassword ? "true" : "false")
        };
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));

        if (SessionActivity.IsQualifying(Request))
        {
            await RenewIfDueAsync(session.Id, session.LastSeenAtUtc, now, rawToken);
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    private async Task RenewIfDueAsync(Guid sessionId, DateTimeOffset lastSeenAtUtc, DateTimeOffset now, string rawToken)
    {
        var cutoff = now.AddMinutes(-sessionOptions.Value.RenewalMinIntervalMinutes);
        if (lastSeenAtUtc > cutoff)
        {
            return;
        }

        var expiresAt = now.AddMinutes(sessionOptions.Value.IdleTimeoutMinutes);
        var updated = await dbContext.UserSessions
            .Where(item => item.Id == sessionId && item.RevokedAtUtc == null && item.LastSeenAtUtc <= cutoff)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.LastSeenAtUtc, now)
                .SetProperty(item => item.ExpiresAtUtc, expiresAt), Context.RequestAborted);

        if (updated != 1)
        {
            return;
        }

        Response.Cookies.Append(sessionOptions.Value.CookieName, rawToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = !hostEnvironment.IsDevelopment(),
            SameSite = SameSiteMode.Strict,
            Path = "/api",
            Expires = expiresAt,
            IsEssential = true
        });
    }

    public static string HashToken(string rawToken)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
    }
}

#pragma warning restore CS0618
