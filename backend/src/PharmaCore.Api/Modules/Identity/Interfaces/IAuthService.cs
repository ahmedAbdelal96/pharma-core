using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface IAuthService
{
    Task<LoginResult> LoginAsync(LoginRequest request, HttpContext httpContext, CancellationToken cancellationToken = default);

    Task LogoutAsync(Guid userId, Guid sessionId, HttpContext httpContext, CancellationToken cancellationToken = default);

    Task<MeResponse> GetCurrentUserAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);

    Task<MeResponse> ChangePasswordAsync(Guid userId, Guid sessionId, ChangePasswordRequest request, HttpContext httpContext, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SessionResponse>> GetSessionsAsync(Guid actorUserId, Guid? requestedUserId, Guid? currentSessionId, CancellationToken cancellationToken = default);

    Task RevokeSessionAsync(Guid actorUserId, Guid sessionId, CancellationToken cancellationToken = default);

    Task RevokeAllSessionsAsync(Guid actorUserId, Guid targetUserId, CancellationToken cancellationToken = default);
}
