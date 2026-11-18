using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class RoleService(PharmaCoreDbContext dbContext, IPermissionService permissionService) : IRoleService
{
    public async Task<IReadOnlyList<RoleResponse>> GetRolesAsync(Guid actorUserId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.roles.view", cancellationToken);
        var roles = await dbContext.Roles.AsNoTracking().Where(item => item.IsActive).OrderBy(item => item.Code).ToListAsync(cancellationToken);
        var permissions = await (from link in dbContext.RolePermissions.AsNoTracking() join permission in dbContext.Permissions.AsNoTracking() on link.PermissionId equals permission.Id select new { link.RoleId, permission.Code }).ToListAsync(cancellationToken);
        return roles.Select(role => new RoleResponse(role.Id, role.Code, role.NameAr, role.NameEn, role.IsSystemRole, permissions.Where(item => item.RoleId == role.Id).Select(item => item.Code).OrderBy(item => item).ToArray())).ToList();
    }

    public async Task<IReadOnlyList<PermissionResponse>> GetPermissionsAsync(Guid actorUserId, CancellationToken cancellationToken = default)
    {
        if (!(await permissionService.ResolveEffectivePermissionsAsync(actorUserId, cancellationToken: cancellationToken)).Contains("identity.permissions.view")) throw new ApplicationForbiddenException("ليس لديك صلاحية لعرض الصلاحيات.");
        return await dbContext.Permissions.AsNoTracking().Where(item => item.IsActive).OrderBy(item => item.Module).ThenBy(item => item.Code).Select(item => new PermissionResponse(item.Id, item.Code, item.NameAr, item.NameEn, item.Module, item.Sensitivity.ToString().ToUpperInvariant(), item.IsActive)).ToListAsync(cancellationToken);
    }

    private async Task EnsurePermissionAsync(Guid actorUserId, string permission, CancellationToken cancellationToken)
    {
        if (!(await permissionService.ResolveEffectivePermissionsAsync(actorUserId, cancellationToken: cancellationToken)).Contains(permission)) throw new ApplicationForbiddenException("ليس لديك صلاحية لعرض الأدوار.");
    }
}
