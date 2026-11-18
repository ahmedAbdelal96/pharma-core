using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Controllers;

[ApiController]
[Route("api/roles")]
public sealed class RolesController(IRoleService service, ICurrentUserContext currentUser) : ControllerBase
{
    [HttpGet]
    [RequirePermission("identity.roles.view")]
    public async Task<ActionResult<IReadOnlyList<RoleResponse>>> GetRoles(CancellationToken cancellationToken) => Ok(await service.GetRolesAsync(currentUser.UserId!.Value, cancellationToken));

    [HttpGet("permissions")]
    [RequirePermission("identity.permissions.view")]
    public async Task<ActionResult<IReadOnlyList<PermissionResponse>>> GetPermissions(CancellationToken cancellationToken) => Ok(await service.GetPermissionsAsync(currentUser.UserId!.Value, cancellationToken));
}
