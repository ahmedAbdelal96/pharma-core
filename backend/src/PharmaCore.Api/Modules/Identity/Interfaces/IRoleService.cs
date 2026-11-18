using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface IRoleService
{
    Task<IReadOnlyList<RoleResponse>> GetRolesAsync(Guid actorUserId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionResponse>> GetPermissionsAsync(Guid actorUserId, CancellationToken cancellationToken = default);
}
