using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface IUserManagementService
{
    Task<PagedResult<UserResponse>> QueryAsync(Guid actorUserId, QueryUsersRequest request, CancellationToken cancellationToken = default);
    Task<UserResponse> GetAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default);
    Task<CreateUserResult> CreateAsync(Guid actorUserId, CreateUserRequest request, HttpContext httpContext, CancellationToken cancellationToken = default);
    Task<UserResponse> UpdateAsync(Guid actorUserId, Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default);
    Task DisableAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default);
    Task ReactivateAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default);
    Task<ResetPasswordResult> ResetPasswordAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default);
    Task AssignRoleAsync(Guid actorUserId, Guid userId, Guid roleId, CancellationToken cancellationToken = default);
    Task RemoveRoleAsync(Guid actorUserId, Guid userId, Guid roleId, CancellationToken cancellationToken = default);
    Task SetPermissionOverrideAsync(Guid actorUserId, Guid userId, Guid permissionId, SetPermissionOverrideRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PermissionEditorItem>> GetPermissionEditorAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default);
}
