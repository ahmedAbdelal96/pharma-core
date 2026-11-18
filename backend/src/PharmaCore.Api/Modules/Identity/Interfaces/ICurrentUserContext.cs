namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface ICurrentUserContext
{
    Guid? UserId { get; }
    string? Username { get; }
    string? DisplayName { get; }
    Guid? SessionId { get; }
    bool MustChangePassword { get; }
    bool IsAuthenticated { get; }
    bool HasPermission(string permissionCode, long? storeId = null);
    bool HasAnyPermission(params string[] permissionCodes);
}
