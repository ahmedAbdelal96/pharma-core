namespace PharmaCore.Api.Modules.Identity.DTOs;

public sealed record LoginResponse(
    Guid UserId,
    string Username,
    string DisplayName,
    string Status,
    bool MustChangePassword,
    IReadOnlyList<string> Permissions,
    DateTimeOffset ExpiresAtUtc,
    string? MaxSalesDiscountPercent = null,
    string? MaxSalesDiscountAmount = null);

public sealed record MeResponse(
    Guid UserId,
    string Username,
    string DisplayName,
    string Status,
    bool MustChangePassword,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<RoleSummaryResponse> Roles,
    string? MaxSalesDiscountPercent = null,
    string? MaxSalesDiscountAmount = null);

public sealed record RoleSummaryResponse(Guid Id, string Code, string NameAr, string NameEn);

public sealed record RoleResponse(Guid Id, string Code, string NameAr, string NameEn, bool IsSystemRole, IReadOnlyList<string> PermissionCodes);

public sealed record SessionResponse(
    Guid Id,
    string? WorkstationName,
    string? IpAddress,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset LastSeenAtUtc,
    DateTimeOffset ExpiresAtUtc,
    bool IsCurrent,
    bool IsRevoked);

public sealed record UserResponse(
    Guid Id,
    string Username,
    string DisplayName,
    string Status,
    bool IsLocked,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastAuthenticatedAtUtc,
    Guid? EmployeeId,
    IReadOnlyList<RoleSummaryResponse> Roles,
    IReadOnlyList<string> DirectPermissions,
    string? MaxSalesDiscountPercent = null,
    string? MaxSalesDiscountAmount = null);

public sealed record CreateUserResult(UserResponse User, string TemporaryPassword);

public sealed record ResetPasswordResult(Guid UserId, string TemporaryPassword);

public sealed record PermissionResponse(
    Guid Id,
    string Code,
    string NameAr,
    string NameEn,
    string Module,
    string Sensitivity,
    bool IsActive);

public sealed record EffectivePermissionResponse(
    Guid Id,
    string Code,
    string NameAr,
    string NameEn,
    string Module,
    string Sensitivity,
    string InheritedState,
    string DirectState,
    string EffectiveState,
    string Source,
    long? ScopeStoreId,
    string ScopeStatus);

public sealed record PermissionEditorItem(
    Guid PermissionId,
    string Code,
    string NameAr,
    string NameEn,
    string Module,
    string Sensitivity,
    string InheritedState,
    string DirectState,
    string EffectiveState,
    string Source,
    long? ScopeStoreId,
    string ScopeStatus);

public sealed record LoginResult(LoginResponse Response, string SessionToken);
