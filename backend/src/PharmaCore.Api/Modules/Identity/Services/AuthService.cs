using System.Data;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Authentication;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Authentication;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Errors;
using PharmaCore.Api.Modules.Identity.Interfaces;

using SessionSecurityOptions = PharmaCore.Api.Common.Authentication.SessionOptions;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class AuthService(
    PharmaCoreDbContext dbContext,
    IPasswordHasher<UserAccount> passwordHasher,
    IPermissionService permissionService,
    IAuditService auditService,
    IOptions<SessionSecurityOptions> sessionOptions,
    IOptions<LoginSecurityOptions> loginOptions,
    IClock clock) : IAuthService
{
    private static readonly UserAccount DummyAccount = new()
    {
        Id = Guid.Empty,
        Username = "dummy",
        NormalizedUsername = "DUMMY",
        DisplayName = "dummy"
    };

    private readonly string _dummyHash = passwordHasher.HashPassword(DummyAccount, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

    public async Task<LoginResult> LoginAsync(LoginRequest request, HttpContext httpContext, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeUsername(request.Username);
        var now = clock.UtcNow;
        var account = await dbContext.UserAccounts.Include(item => item.Credential).SingleOrDefaultAsync(item => item.NormalizedUsername == normalized, cancellationToken);

        if (account is null)
        {
            passwordHasher.VerifyHashedPassword(DummyAccount, _dummyHash, request.Password);
            await RecordLoginFailureAsync(null, "UNKNOWN_ACCOUNT", cancellationToken);
            throw new ApplicationUnauthorizedException(IdentityErrors.InvalidCredentials);
        }

        var verification = account.Credential is null
            ? PasswordVerificationResult.Failed
            : passwordHasher.VerifyHashedPassword(account, account.Credential.PasswordHash, request.Password);
        var locked = account.LockedUntilUtc.HasValue && account.LockedUntilUtc > now;
        if (account.Status != AccountStatus.Active || locked || verification == PasswordVerificationResult.Failed)
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var current = await dbContext.UserAccounts.Include(item => item.Credential).SingleAsync(item => item.Id == account.Id, cancellationToken);
            current.FailedLoginCount = Math.Min(current.FailedLoginCount + 1, int.MaxValue);
            var lockApplied = current.Status == AccountStatus.Active && current.FailedLoginCount >= loginOptions.Value.MaxFailedAttempts;
            if (lockApplied)
            {
                current.LockedUntilUtc = now.AddMinutes(loginOptions.Value.LockoutMinutes);
            }

            auditService.Record(new AuditEventData("LOGIN_FAILED", "identity", "login", "FAILURE", TargetUserId: current.Id, Reason: lockApplied ? "LOCKOUT_APPLIED" : "INVALID_CREDENTIALS"));
            if (lockApplied)
            {
                auditService.Record(new AuditEventData("LOCKOUT_APPLIED", "identity", "lockout", "SUCCESS", TargetUserId: current.Id, Reason: "FAILED_LOGIN_THRESHOLD"));
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            throw new ApplicationUnauthorizedException(IdentityErrors.InvalidCredentials);
        }

        await using var successTransaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        account.FailedLoginCount = 0;
        account.LockedUntilUtc = null;
        account.LastAuthenticatedAtUtc = now;
        account.UpdatedAtUtc = now;
        if (account.Credential is not null && verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            account.Credential.PasswordHash = passwordHasher.HashPassword(account, request.Password);
            account.Credential.LastChangedAtUtc = now;
        }

        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            UserAccountId = account.Id,
            SessionTokenHash = SessionAuthenticationHandler.HashToken(rawToken),
            WorkstationName = httpContext.Request.Headers["X-Workstation-Name"].ToString() is { Length: > 0 } workstation ? workstation[..Math.Min(100, workstation.Length)] : null,
            IpAddress = httpContext.Connection.RemoteIpAddress?.ToString(),
            CreatedAtUtc = now,
            LastSeenAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(sessionOptions.Value.IdleTimeoutMinutes)
        };
        dbContext.UserSessions.Add(session);
        var permissions = await permissionService.ResolveEffectivePermissionsAsync(account.Id, cancellationToken: cancellationToken);
        auditService.Record(new AuditEventData("LOGIN_SUCCESS", "identity", "login", "SUCCESS", ActorUserId: account.Id, SessionId: session.Id));
        await dbContext.SaveChangesAsync(cancellationToken);
        await successTransaction.CommitAsync(cancellationToken);

        return new LoginResult(
            new LoginResponse(account.Id, account.Username, account.DisplayName, account.Status.ToString(), account.Credential?.MustChangeOnNextLogin == true, permissions.OrderBy(item => item).ToArray(), session.ExpiresAtUtc, FormatLimit(account.MaxSalesDiscountPercent), FormatLimit(account.MaxSalesDiscountAmount)),
            rawToken);
    }

    public async Task LogoutAsync(Guid userId, Guid sessionId, HttpContext httpContext, CancellationToken cancellationToken = default)
    {
        var session = await dbContext.UserSessions.SingleOrDefaultAsync(item => item.Id == sessionId && item.UserAccountId == userId, cancellationToken);
        if (session is null || session.RevokedAtUtc.HasValue)
        {
            return;
        }

        session.RevokedAtUtc = clock.UtcNow;
        session.RevocationReason = "LOGOUT";
        auditService.Record(new AuditEventData("LOGOUT", "identity", "logout", "SUCCESS", ActorUserId: userId, SessionId: sessionId));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<MeResponse> GetCurrentUserAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        var account = await dbContext.UserAccounts.AsNoTracking().Include(item => item.Credential).Include(item => item.Sessions).SingleOrDefaultAsync(item => item.Id == userId, cancellationToken)
            ?? throw new ApplicationUnauthorizedException(IdentityErrors.InvalidCredentials);
        var roles = await dbContext.UserRoles.AsNoTracking().Where(item => item.UserAccountId == userId).Join(dbContext.Roles.AsNoTracking(), item => item.RoleId, role => role.Id, (_, role) => new { role.Id, role.Code, role.NameAr, role.NameEn }).OrderBy(item => item.Code).Select(item => new RoleSummaryResponse(item.Id, item.Code, item.NameAr, item.NameEn)).ToListAsync(cancellationToken);
        var permissions = await permissionService.ResolveEffectivePermissionsAsync(userId, cancellationToken: cancellationToken);
        return new MeResponse(account.Id, account.Username, account.DisplayName, account.Status.ToString(), account.Credential?.MustChangeOnNextLogin == true, permissions.OrderBy(item => item).ToArray(), roles, FormatLimit(account.MaxSalesDiscountPercent), FormatLimit(account.MaxSalesDiscountAmount));
    }

    public async Task<MeResponse> ChangePasswordAsync(Guid userId, Guid sessionId, ChangePasswordRequest request, HttpContext httpContext, CancellationToken cancellationToken = default)
    {
        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
        {
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["confirmPassword"] = [IdentityErrors.PasswordMismatch] });
        }
        if (!IsPasswordStrong(request.NewPassword))
        {
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["newPassword"] = [IdentityErrors.PasswordPolicy] });
        }

        var account = await dbContext.UserAccounts.Include(item => item.Credential).SingleOrDefaultAsync(item => item.Id == userId, cancellationToken)
            ?? throw new ApplicationUnauthorizedException(IdentityErrors.InvalidCredentials);
        if (account.Credential is null || passwordHasher.VerifyHashedPassword(account, account.Credential.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            await auditService.RecordAndSaveAsync(new AuditEventData("PASSWORD_CHANGE_FAILED", "identity", "password_change", "FAILURE", ActorUserId: userId, SessionId: sessionId, Reason: "CURRENT_PASSWORD_INVALID"), cancellationToken);
            throw new ApplicationUnauthorizedException(IdentityErrors.PasswordMismatch);
        }

        var now = clock.UtcNow;
        account.Credential.PasswordHash = passwordHasher.HashPassword(account, request.NewPassword);
        account.Credential.Algorithm = "aspnet_password_hasher_identity_v3";
        account.Credential.LastChangedAtUtc = now;
        account.Credential.MustChangeOnNextLogin = false;
        account.UpdatedAtUtc = now;
        auditService.Record(new AuditEventData("PASSWORD_CHANGED", "identity", "password_change", "SUCCESS", ActorUserId: userId, SessionId: sessionId));
        await dbContext.SaveChangesAsync(cancellationToken);
        return await GetCurrentUserAsync(userId, sessionId, cancellationToken);
    }

    public async Task<IReadOnlyList<SessionResponse>> GetSessionsAsync(Guid actorUserId, Guid? requestedUserId, Guid? currentSessionId, CancellationToken cancellationToken = default)
    {
        var targetUserId = requestedUserId ?? actorUserId;
        if (targetUserId != actorUserId && !await HasPermissionAsync(actorUserId, "identity.sessions.view", cancellationToken))
        {
            throw new ApplicationForbiddenException(IdentityErrors.PermissionDenied);
        }

        return await dbContext.UserSessions.AsNoTracking().Where(item => item.UserAccountId == targetUserId).OrderByDescending(item => item.LastSeenAtUtc).Take(100).Select(item => new SessionResponse(item.Id, item.WorkstationName, item.IpAddress, item.CreatedAtUtc, item.LastSeenAtUtc, item.ExpiresAtUtc, item.Id == currentSessionId, item.RevokedAtUtc.HasValue)).ToListAsync(cancellationToken);
    }

    public async Task RevokeSessionAsync(Guid actorUserId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        var session = await dbContext.UserSessions.SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken) ?? throw new ApplicationNotFoundException("الجلسة غير موجودة.");
        if (session.UserAccountId != actorUserId && !await HasPermissionAsync(actorUserId, "identity.sessions.revoke", cancellationToken))
        {
            throw new ApplicationForbiddenException(IdentityErrors.PermissionDenied);
        }

        session.RevokedAtUtc = clock.UtcNow;
        session.RevocationReason = "ADMINISTRATIVE_REVOCATION";
        auditService.Record(new AuditEventData("SESSION_REVOKED", "identity", "session_revoke", "SUCCESS", ActorUserId: actorUserId, TargetUserId: session.UserAccountId, SessionId: session.Id));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAllSessionsAsync(Guid actorUserId, Guid targetUserId, CancellationToken cancellationToken = default)
    {
        if (targetUserId != actorUserId && !await HasPermissionAsync(actorUserId, "identity.sessions.revoke", cancellationToken))
        {
            throw new ApplicationForbiddenException(IdentityErrors.PermissionDenied);
        }

        var now = clock.UtcNow;
        var sessions = await dbContext.UserSessions.Where(item => item.UserAccountId == targetUserId && item.RevokedAtUtc == null).ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.RevokedAtUtc = now;
            session.RevocationReason = "ALL_SESSIONS_REVOKED";
        }
        auditService.Record(new AuditEventData("SESSION_REVOKED", "identity", "all_sessions_revoke", "SUCCESS", ActorUserId: actorUserId, TargetUserId: targetUserId, Reason: "ALL_SESSIONS_REVOKED"));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task RecordLoginFailureAsync(Guid? targetUserId, string reason, CancellationToken cancellationToken)
    {
        await auditService.RecordAndSaveAsync(new AuditEventData("LOGIN_FAILED", "identity", "login", "FAILURE", TargetUserId: targetUserId, Reason: reason), cancellationToken);
    }

    private async Task<bool> HasPermissionAsync(Guid userId, string permission, CancellationToken cancellationToken)
        => (await permissionService.ResolveEffectivePermissionsAsync(userId, cancellationToken: cancellationToken)).Contains(permission);

    public static string NormalizeUsername(string username) => username.Trim().ToUpperInvariant();

    public static bool IsPasswordStrong(string password) => password.Length >= 8 && password.Any(char.IsLetter) && password.Any(char.IsDigit);
    private static string? FormatLimit(decimal? value) => value?.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);

}
