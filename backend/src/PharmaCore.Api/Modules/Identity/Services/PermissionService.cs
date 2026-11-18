using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class PermissionService(PharmaCoreDbContext dbContext) : IPermissionService
{
    public async Task<IReadOnlySet<string>> ResolveEffectivePermissionsAsync(Guid userId, long? storeId = null, CancellationToken cancellationToken = default)
    {
        if (storeId.HasValue)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var rolePermissions = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join rolePermission in dbContext.RolePermissions.AsNoTracking() on userRole.RoleId equals rolePermission.RoleId
            join permission in dbContext.Permissions.AsNoTracking() on rolePermission.PermissionId equals permission.Id
            where userRole.UserAccountId == userId && permission.IsActive
            select permission.Code).Distinct().ToListAsync(cancellationToken);

        var overrides = await (
            from item in dbContext.UserPermissionOverrides.AsNoTracking()
            join permission in dbContext.Permissions.AsNoTracking() on item.PermissionId equals permission.Id
            where item.UserAccountId == userId && permission.IsActive && item.ScopeStoreId == null
            select new { permission.Code, item.IsGranted }).ToListAsync(cancellationToken);

        var effective = new HashSet<string>(rolePermissions, StringComparer.Ordinal);
        foreach (var item in overrides)
        {
            if (item.IsGranted)
            {
                effective.Add(item.Code);
            }
            else
            {
                effective.Remove(item.Code);
            }
        }

        return effective;
    }

    public async Task<IReadOnlyList<EffectivePermissionResponse>> GetEffectivePermissionDetailsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var permissions = await dbContext.Permissions.AsNoTracking().Where(item => item.IsActive).OrderBy(item => item.Module).ThenBy(item => item.Code).ToListAsync(cancellationToken);
        var roleCodes = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join rolePermission in dbContext.RolePermissions.AsNoTracking() on userRole.RoleId equals rolePermission.RoleId
            join permission in dbContext.Permissions.AsNoTracking() on rolePermission.PermissionId equals permission.Id
            where userRole.UserAccountId == userId && permission.IsActive
            select permission.Code).Distinct().ToListAsync(cancellationToken);
        var overrides = await (
            from item in dbContext.UserPermissionOverrides.AsNoTracking()
            join permission in dbContext.Permissions.AsNoTracking() on item.PermissionId equals permission.Id
            where item.UserAccountId == userId && permission.IsActive
            select new { permission.Code, item.IsGranted, item.ScopeStoreId }).ToListAsync(cancellationToken);

        var direct = overrides.ToDictionary(item => item.Code, item => item);
        return permissions.Select(permission =>
        {
            var inherited = roleCodes.Contains(permission.Code, StringComparer.Ordinal) ? "GRANT" : "NONE";
            var directState = direct.TryGetValue(permission.Code, out var value) ? (value.IsGranted ? "GRANT" : "DENY") : "INHERIT";
            var effective = directState == "DENY" ? "DENY" : directState == "GRANT" || inherited == "GRANT" ? "GRANT" : "DENY";
            var source = directState is "GRANT" or "DENY" ? "DIRECT" : inherited == "GRANT" ? "ROLE" : "DEFAULT";
            return new EffectivePermissionResponse(permission.Id, permission.Code, permission.NameAr, permission.NameEn, permission.Module, permission.Sensitivity.ToString().ToUpperInvariant(), source, effective);
        }).ToList();
    }
}
