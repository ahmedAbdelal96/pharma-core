using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Authentication;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

using SessionSecurityOptions = PharmaCore.Api.Common.Authentication.SessionOptions;

namespace PharmaCore.Api.Modules.Identity.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService, ICurrentUserContext currentUser, IOptions<SessionSecurityOptions> sessionOptions, IHostEnvironment hostEnvironment) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, HttpContext, cancellationToken);
        Response.Cookies.Append(sessionOptions.Value.CookieName, result.SessionToken, new CookieOptions { HttpOnly = true, Secure = !hostEnvironment.IsDevelopment(), SameSite = SameSiteMode.Strict, Path = "/api", Expires = result.Response.ExpiresAtUtc, IsEssential = true });
        return Ok(result.Response);
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (currentUser.UserId.HasValue && currentUser.SessionId.HasValue)
        {
            await authService.LogoutAsync(currentUser.UserId.Value, currentUser.SessionId.Value, HttpContext, cancellationToken);
        }
        Response.Cookies.Delete(sessionOptions.Value.CookieName, new CookieOptions { Path = "/api", Secure = !hostEnvironment.IsDevelopment(), SameSite = SameSiteMode.Strict, HttpOnly = true });
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<MeResponse>> Me(CancellationToken cancellationToken)
    {
        return Ok(await authService.GetCurrentUserAsync(currentUser.UserId!.Value, currentUser.SessionId!.Value, cancellationToken));
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<ActionResult<MeResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        return Ok(await authService.ChangePasswordAsync(currentUser.UserId!.Value, currentUser.SessionId!.Value, request, HttpContext, cancellationToken));
    }

    [Authorize]
    [HttpGet("sessions")]
    public async Task<ActionResult<IReadOnlyList<SessionResponse>>> Sessions([FromQuery] Guid? userId, CancellationToken cancellationToken)
    {
        return Ok(await authService.GetSessionsAsync(currentUser.UserId!.Value, userId, currentUser.SessionId, cancellationToken));
    }

    [Authorize]
    [HttpPost("sessions/{sessionId:guid}/revoke")]
    public async Task<IActionResult> RevokeSession(Guid sessionId, CancellationToken cancellationToken)
    {
        await authService.RevokeSessionAsync(currentUser.UserId!.Value, sessionId, cancellationToken);
        return NoContent();
    }

    [Authorize]
    [HttpPost("users/{userId:guid}/sessions/revoke-all")]
    public async Task<IActionResult> RevokeAllSessions(Guid userId, CancellationToken cancellationToken)
    {
        await authService.RevokeAllSessionsAsync(currentUser.UserId!.Value, userId, cancellationToken);
        return NoContent();
    }
}
