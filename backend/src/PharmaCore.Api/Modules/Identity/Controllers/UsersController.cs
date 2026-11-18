using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(IUserManagementService service, ICurrentUserContext currentUser) : ControllerBase
{
    [HttpGet]
    [RequirePermission("identity.users.view")]
    public async Task<ActionResult<PagedResult<UserResponse>>> Query([FromQuery] QueryUsersRequest request, CancellationToken cancellationToken) => Ok(await service.QueryAsync(currentUser.UserId!.Value, request, cancellationToken));

    [HttpGet("{userId:guid}")]
    [RequirePermission("identity.users.view")]
    public async Task<ActionResult<UserResponse>> Get(Guid userId, CancellationToken cancellationToken) => Ok(await service.GetAsync(currentUser.UserId!.Value, userId, cancellationToken));

    [HttpPost]
    [RequirePermission("identity.users.create")]
    public async Task<ActionResult<CreateUserResult>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var result = await service.CreateAsync(currentUser.UserId!.Value, request, HttpContext, cancellationToken);
        return CreatedAtAction(nameof(Get), new { userId = result.User.Id }, result);
    }

    [HttpPut("{userId:guid}")]
    [RequirePermission("identity.users.create")]
    public async Task<ActionResult<UserResponse>> Update(Guid userId, UpdateUserRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateAsync(currentUser.UserId!.Value, userId, request, cancellationToken));

    [HttpPost("{userId:guid}/disable")]
    [RequirePermission("identity.users.disable")]
    public async Task<IActionResult> Disable(Guid userId, CancellationToken cancellationToken) { await service.DisableAsync(currentUser.UserId!.Value, userId, cancellationToken); return NoContent(); }

    [HttpPost("{userId:guid}/reactivate")]
    [RequirePermission("identity.users.disable")]
    public async Task<IActionResult> Reactivate(Guid userId, CancellationToken cancellationToken) { await service.ReactivateAsync(currentUser.UserId!.Value, userId, cancellationToken); return NoContent(); }

    [HttpPost("{userId:guid}/reset-password")]
    [RequirePermission("identity.passwords.reset")]
    public async Task<ActionResult<ResetPasswordResult>> ResetPassword(Guid userId, CancellationToken cancellationToken) => Ok(await service.ResetPasswordAsync(currentUser.UserId!.Value, userId, cancellationToken));

    [HttpPost("{userId:guid}/roles/{roleId:guid}")]
    [RequirePermission("identity.roles.assign")]
    public async Task<IActionResult> AssignRole(Guid userId, Guid roleId, CancellationToken cancellationToken) { await service.AssignRoleAsync(currentUser.UserId!.Value, userId, roleId, cancellationToken); return NoContent(); }

    [HttpDelete("{userId:guid}/roles/{roleId:guid}")]
    [RequirePermission("identity.roles.assign")]
    public async Task<IActionResult> RemoveRole(Guid userId, Guid roleId, CancellationToken cancellationToken) { await service.RemoveRoleAsync(currentUser.UserId!.Value, userId, roleId, cancellationToken); return NoContent(); }

    [HttpGet("{userId:guid}/permissions")]
    [RequirePermission("identity.permissions.view")]
    public async Task<ActionResult<IReadOnlyList<PermissionEditorItem>>> Permissions(Guid userId, CancellationToken cancellationToken) => Ok(await service.GetPermissionEditorAsync(currentUser.UserId!.Value, userId, cancellationToken));

    [HttpPut("{userId:guid}/permissions/{permissionId:guid}")]
    [RequirePermission("identity.permissions.assign")]
    public async Task<IActionResult> SetPermission(Guid userId, Guid permissionId, SetPermissionOverrideRequest request, CancellationToken cancellationToken) { await service.SetPermissionOverrideAsync(currentUser.UserId!.Value, userId, permissionId, request, cancellationToken); return NoContent(); }
}
