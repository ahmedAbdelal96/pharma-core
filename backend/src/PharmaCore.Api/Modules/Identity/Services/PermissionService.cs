using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class PermissionService(PharmaCoreDbContext dbContext) : IPermissionService
{
    public async Task<PermissionResolution> EvaluateAsync(Guid userId, long? storeId = null, CancellationToken cancellationToken = default)
    {
        if (storeId.HasValue)
        {
            return new PermissionResolution(
                new HashSet<string>(StringComparer.Ordinal),
                storeId,
                ScopeConfigured: false,
                ScopeStatus: PermissionStates.ScopeBlocked);
        }

        var rolePermissions = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            join rolePermission in dbContext.RolePermissions.AsNoTracking() on userRole.RoleId equals rolePermission.RoleId
            join permission in dbContext.Permissions.AsNoTracking() on rolePermission.PermissionId equals permission.Id
            where userRole.UserAccountId == userId && role.IsActive && permission.IsActive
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

        return new PermissionResolution(effective, null, ScopeConfigured: true, ScopeStatus: "GLOBAL");
    }

    public async Task<IReadOnlySet<string>> ResolveEffectivePermissionsAsync(Guid userId, long? storeId = null, CancellationToken cancellationToken = default)
    {
        var resolution = await EvaluateAsync(userId, storeId, cancellationToken);
        if (!resolution.ScopeConfigured)
        {
            throw new ApplicationForbiddenException("لا يمكن تنفيذ العملية على مخزن قبل اعتماد نموذج ربط المستخدمين بالمخازن.");
        }

        return resolution.Permissions;
    }

    public async Task<IReadOnlyList<EffectivePermissionResponse>> GetEffectivePermissionDetailsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var permissions = await dbContext.Permissions.AsNoTracking().Where(item => item.IsActive).OrderBy(item => item.Module).ThenBy(item => item.Code).ToListAsync(cancellationToken);
        var roleCodes = await (
            from userRole in dbContext.UserRoles.AsNoTracking()
            join role in dbContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            join rolePermission in dbContext.RolePermissions.AsNoTracking() on userRole.RoleId equals rolePermission.RoleId
            join permission in dbContext.Permissions.AsNoTracking() on rolePermission.PermissionId equals permission.Id
            where userRole.UserAccountId == userId && role.IsActive && permission.IsActive
            select permission.Code).Distinct().ToListAsync(cancellationToken);
        var overrides = await (
            from item in dbContext.UserPermissionOverrides.AsNoTracking()
            join permission in dbContext.Permissions.AsNoTracking() on item.PermissionId equals permission.Id
            where item.UserAccountId == userId && permission.IsActive
            select new { permission.Code, item.IsGranted, item.ScopeStoreId }).ToListAsync(cancellationToken);

        return permissions.Select(permission =>
        {
            var inherited = roleCodes.Contains(permission.Code, StringComparer.Ordinal) ? PermissionStates.Grant : PermissionStates.None;
            var directOverride = overrides.SingleOrDefault(item => item.Code == permission.Code && item.ScopeStoreId == null);
            var hasBlockedScopedOverride = overrides.Any(item => item.Code == permission.Code && item.ScopeStoreId.HasValue);
            var directState = directOverride is null ? PermissionStates.Inherit : directOverride.IsGranted ? PermissionStates.Grant : PermissionStates.Deny;
            var effective = directState == PermissionStates.Deny
                ? PermissionStates.Deny
                : directState == PermissionStates.Grant || inherited == PermissionStates.Grant
                    ? PermissionStates.Grant
                    : PermissionStates.Deny;
            var source = directState is PermissionStates.Grant or PermissionStates.Deny
                ? PermissionStates.Direct
                : inherited == PermissionStates.Grant ? PermissionStates.Role : PermissionStates.Default;
            return new EffectivePermissionResponse(
                permission.Id,
                permission.Code,
                permission.NameAr,
                permission.NameEn,
                permission.Module,
                permission.Sensitivity.ToString().ToUpperInvariant(),
                inherited,
                directState,
                effective,
                hasBlockedScopedOverride ? PermissionStates.ScopeBlocked : source,
                directOverride?.ScopeStoreId,
                hasBlockedScopedOverride ? PermissionStates.ScopeBlocked : "GLOBAL");
        }).ToList();
    }
}
