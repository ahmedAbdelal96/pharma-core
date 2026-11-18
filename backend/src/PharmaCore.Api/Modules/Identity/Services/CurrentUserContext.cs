using System.Security.Claims;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class CurrentUserContext(IHttpContextAccessor httpContextAccessor) : ICurrentUserContext
{
    private ClaimsPrincipal User => httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal();

    public Guid? UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id) ? id : null;

    public string? Username => User.FindFirstValue(ClaimTypes.Name);

    public string? DisplayName => User.FindFirstValue("display_name");

    public Guid? SessionId => Guid.TryParse(User.FindFirstValue("session_id"), out var id) ? id : null;

    public bool MustChangePassword => string.Equals(User.FindFirstValue("must_change_password"), "true", StringComparison.OrdinalIgnoreCase);

    public bool IsAuthenticated => User.Identity?.IsAuthenticated == true && UserId.HasValue;

    public bool HasPermission(string permissionCode, long? storeId = null)
    {
        if (!IsAuthenticated || string.IsNullOrWhiteSpace(permissionCode) || storeId.HasValue)
        {
            return false;
        }

        return User.FindAll("permission").Any(claim => string.Equals(claim.Value, permissionCode, StringComparison.Ordinal));
    }

    public bool HasAnyPermission(params string[] permissionCodes) => permissionCodes.Any(code => HasPermission(code));
}
