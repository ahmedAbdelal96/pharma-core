using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Employees.Interfaces;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Errors;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class UserManagementService(
    PharmaCoreDbContext dbContext,
    IPasswordHasher<UserAccount> passwordHasher,
    IPermissionService permissionService,
    IAuditService auditService,
    IEmployeeIdentityLinkService employeeLinkService,
    IClock clock,
    IIdentityOwnerLifecycleGuard ownerGuard) : IUserManagementService
{
    public async Task<PagedResult<UserResponse>> QueryAsync(Guid actorUserId, QueryUsersRequest request, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.users.view", cancellationToken);
        var query = dbContext.UserAccounts.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(item => item.Username.Contains(search) || item.DisplayName.Contains(search));
        }
        if (Enum.TryParse<AccountStatus>(request.Status, true, out var status))
        {
            query = query.Where(item => item.Status == status);
        }
        if (request.RoleId.HasValue)
        {
            query = query.Where(item => dbContext.UserRoles.Any(role => role.UserAccountId == item.Id && role.RoleId == request.RoleId.Value));
        }

        var page = request.ToPageRequest();
        var total = await query.CountAsync(cancellationToken);
        var accounts = await query.OrderBy(item => item.DisplayName).ThenBy(item => item.Username).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var ids = accounts.Select(item => item.Id).ToArray();
        var employeeIds = await employeeLinkService.GetEmployeeIdsByUserAccountIdsAsync(ids, cancellationToken);
        var roles = await dbContext.UserRoles.AsNoTracking().Where(item => ids.Contains(item.UserAccountId)).Join(dbContext.Roles.AsNoTracking(), item => item.RoleId, role => role.Id, (item, role) => new { item.UserAccountId, Role = new RoleSummaryResponse(role.Id, role.Code, role.NameAr, role.NameEn) }).ToListAsync(cancellationToken);
        var direct = await (
            from item in dbContext.UserPermissionOverrides.AsNoTracking()
            join permission in dbContext.Permissions.AsNoTracking() on item.PermissionId equals permission.Id
            where ids.Contains(item.UserAccountId)
            select new { item.UserAccountId, permission.Code, item.IsGranted }).ToListAsync(cancellationToken);
        var items = accounts.Select(account => MapUser(account, employeeIds.GetValueOrDefault(account.Id), roles.Where(item => item.UserAccountId == account.Id).Select(item => item.Role).ToList(), direct.Where(item => item.UserAccountId == account.Id).Select(item => $"{(item.IsGranted ? "+" : "-")}{item.Code}").ToList())).ToList();
        return new PagedResult<UserResponse>(items, page.Page, page.PageSize, total);
    }

    public async Task<UserResponse> GetAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.users.view", cancellationToken);
        var account = await dbContext.UserAccounts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == userId, cancellationToken) ?? throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        return await BuildUserResponseAsync(account, cancellationToken);
    }

    public async Task<CreateUserResult> CreateAsync(Guid actorUserId, CreateUserRequest request, HttpContext httpContext, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.users.create", cancellationToken);
        var normalized = AuthService.NormalizeUsername(request.Username);
        if (await dbContext.UserAccounts.AnyAsync(item => item.NormalizedUsername == normalized, cancellationToken))
        {
            throw new ApplicationConflictException("اسم المستخدم مستخدم بالفعل.");
        }

        var roleIds = request.RoleIds?.Distinct().ToArray() ?? [];
        await EnsureRolesAssignableAsync(actorUserId, roleIds, cancellationToken);
        var now = clock.UtcNow;
        var account = new UserAccount { Id = Guid.NewGuid(), Username = request.Username.Trim(), NormalizedUsername = normalized, DisplayName = request.DisplayName.Trim(), Status = AccountStatus.Active, MaxSalesDiscountPercent = ParseDiscountLimit(request.MaxSalesDiscountPercent, "maxSalesDiscountPercent", 100m), MaxSalesDiscountAmount = ParseDiscountLimit(request.MaxSalesDiscountAmount, "maxSalesDiscountAmount", null), CreatedAtUtc = now, UpdatedAtUtc = now };
        var temporaryPassword = GenerateTemporaryPassword();
        account.Credential = new UserCredential { Id = Guid.NewGuid(), UserAccountId = account.Id, UserAccount = account, PasswordHash = passwordHasher.HashPassword(account, temporaryPassword), Algorithm = "aspnet_password_hasher_identity_v3", CreatedAtUtc = now, LastChangedAtUtc = now, MustChangeOnNextLogin = true };
        dbContext.UserAccounts.Add(account);
        if (request.EmployeeId.HasValue)
        {
            await employeeLinkService.LinkAsync(request.EmployeeId.Value, account.Id, cancellationToken);
        }
        foreach (var roleId in roleIds)
        {
            dbContext.UserRoles.Add(new UserRole { UserAccountId = account.Id, RoleId = roleId, AssignedByUserId = actorUserId, AssignedAtUtc = now });
            auditService.Record(new AuditEventData("ROLE_ASSIGNED", "identity", "role_assign", "SUCCESS", ActorUserId: actorUserId, TargetUserId: account.Id, ResourceType: "role", ResourceId: roleId.ToString()));
        }
        auditService.Record(new AuditEventData("ACCOUNT_CREATED", "identity", "user_create", "SUCCESS", ActorUserId: actorUserId, TargetUserId: account.Id, ResourceType: "user_account", ResourceId: account.Id.ToString(), After: AuditEvidence.Fields(("username", account.Username), ("displayName", account.DisplayName), ("employeeId", request.EmployeeId), ("maxSalesDiscountPercent", account.MaxSalesDiscountPercent), ("maxSalesDiscountAmount", account.MaxSalesDiscountAmount))));
        await dbContext.SaveChangesAsync(cancellationToken);
        var user = await BuildUserResponseAsync(account, cancellationToken);
        return new CreateUserResult(user, temporaryPassword);
    }

    public async Task<UserResponse> UpdateAsync(Guid actorUserId, Guid userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.users.create", cancellationToken);
        var account = await dbContext.UserAccounts.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken) ?? throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        var existingEmployeeMap = await employeeLinkService.GetEmployeeIdsByUserAccountIdsAsync([userId], cancellationToken);
        Guid? oldEmployeeId = existingEmployeeMap.TryGetValue(userId, out var currentEmployeeId) ? currentEmployeeId : null;
        var before = new { account.DisplayName, account.MaxSalesDiscountPercent, account.MaxSalesDiscountAmount };
        account.DisplayName = request.DisplayName.Trim();
        // Null keeps the cap; Clear* removes it (open/unlimited for that dimension).
        account.MaxSalesDiscountPercent = request.ClearMaxSalesDiscountPercent ? null
            : ParseDiscountLimit(request.MaxSalesDiscountPercent, "maxSalesDiscountPercent", 100m) ?? account.MaxSalesDiscountPercent;
        account.MaxSalesDiscountAmount = request.ClearMaxSalesDiscountAmount ? null
            : ParseDiscountLimit(request.MaxSalesDiscountAmount, "maxSalesDiscountAmount", null) ?? account.MaxSalesDiscountAmount;
        account.UpdatedAtUtc = clock.UtcNow;
        if (oldEmployeeId != request.EmployeeId)
        {
            if (oldEmployeeId.HasValue)
            {
                await employeeLinkService.UnlinkAsync(oldEmployeeId.Value, userId, cancellationToken);
            }
            if (request.EmployeeId.HasValue)
            {
                await employeeLinkService.LinkAsync(request.EmployeeId.Value, userId, cancellationToken);
            }
        }
        auditService.Record(new AuditEventData("ACCOUNT_UPDATED", "identity", "user_update", "SUCCESS", ActorUserId: actorUserId, TargetUserId: userId, ResourceType: "user_account", ResourceId: userId.ToString(),
            Before: AuditEvidence.Fields(("displayName", before.DisplayName), ("maxSalesDiscountPercent", before.MaxSalesDiscountPercent), ("maxSalesDiscountAmount", before.MaxSalesDiscountAmount)),
            After: AuditEvidence.Fields(("displayName", account.DisplayName), ("employeeId", request.EmployeeId), ("maxSalesDiscountPercent", account.MaxSalesDiscountPercent), ("maxSalesDiscountAmount", account.MaxSalesDiscountAmount))));
        await dbContext.SaveChangesAsync(cancellationToken);
        return await BuildUserResponseAsync(account, cancellationToken);
    }

    public async Task DisableAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.users.disable", cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ownerGuard.LockAsync(cancellationToken);
        var account = await dbContext.UserAccounts.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken) ?? throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        await ownerGuard.EnsureCanSuspendAsync(userId, cancellationToken);
        var beforeStatus = account.Status.ToString();
        account.Status = AccountStatus.Suspended;
        account.UpdatedAtUtc = clock.UtcNow;
        await RevokeSessionsInternalAsync(userId, "ACCOUNT_SUSPENDED", cancellationToken);
        auditService.Record(new AuditEventData("ACCOUNT_DISABLED", "identity", "user_disable", "SUCCESS", ActorUserId: actorUserId, TargetUserId: userId, ResourceType: "user_account", ResourceId: userId.ToString(), Before: AuditEvidence.Fields(("status", beforeStatus)), After: AuditEvidence.Fields(("status", account.Status.ToString()))));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ReactivateAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.users.disable", cancellationToken);
        var account = await dbContext.UserAccounts.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken) ?? throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        if (account.Status == AccountStatus.Deactivated)
        {
            throw new ApplicationConflictException("الحساب المغلق نهائياً لا يمكن إعادة تفعيله.");
        }
        var beforeStatus = account.Status.ToString();
        account.Status = AccountStatus.Active;
        account.FailedLoginCount = 0;
        account.LockedUntilUtc = null;
        account.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("ACCOUNT_ENABLED", "identity", "user_reactivate", "SUCCESS", ActorUserId: actorUserId, TargetUserId: userId, ResourceType: "user_account", ResourceId: userId.ToString(), Before: AuditEvidence.Fields(("status", beforeStatus)), After: AuditEvidence.Fields(("status", account.Status.ToString()))));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<ResetPasswordResult> ResetPasswordAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.passwords.reset", cancellationToken);
        var account = await dbContext.UserAccounts.Include(item => item.Credential).SingleOrDefaultAsync(item => item.Id == userId, cancellationToken) ?? throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        var temporaryPassword = GenerateTemporaryPassword();
        var now = clock.UtcNow;
        if (account.Credential is null)
        {
            account.Credential = new UserCredential { Id = Guid.NewGuid(), UserAccountId = userId, UserAccount = account, PasswordHash = string.Empty, CreatedAtUtc = now, LastChangedAtUtc = now, Algorithm = "aspnet_password_hasher_identity_v3" };
        }
        account.Credential.PasswordHash = passwordHasher.HashPassword(account, temporaryPassword);
        account.Credential.LastChangedAtUtc = now;
        account.Credential.MustChangeOnNextLogin = true;
        await RevokeSessionsInternalAsync(userId, "PASSWORD_RESET", cancellationToken);
        auditService.Record(new AuditEventData("PASSWORD_RESET", "identity", "password_reset", "SUCCESS", ActorUserId: actorUserId, TargetUserId: userId, Before: AuditEvidence.Fields(("mustChangeOnNextLogin", false)), After: AuditEvidence.Fields(("mustChangeOnNextLogin", true), ("sessionsRevoked", true))));
        await dbContext.SaveChangesAsync(cancellationToken);
        return new ResetPasswordResult(userId, temporaryPassword);
    }

    public async Task AssignRoleAsync(Guid actorUserId, Guid userId, Guid roleId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.roles.assign", cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ownerGuard.LockAsync(cancellationToken);
        await EnsureRolesAssignableAsync(actorUserId, [roleId], cancellationToken);
        var role = await dbContext.Roles.AsNoTracking().SingleOrDefaultAsync(item => item.Id == roleId && item.IsActive, cancellationToken) ?? throw new ApplicationNotFoundException("الدور غير موجود.");
        if (!await dbContext.UserAccounts.AnyAsync(item => item.Id == userId, cancellationToken)) throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        if (await dbContext.UserRoles.AnyAsync(item => item.UserAccountId == userId && item.RoleId == roleId, cancellationToken)) return;
        dbContext.UserRoles.Add(new UserRole { UserAccountId = userId, RoleId = roleId, AssignedByUserId = actorUserId, AssignedAtUtc = clock.UtcNow });
        auditService.Record(new AuditEventData("ROLE_ASSIGNED", "identity", "role_assign", "SUCCESS", ActorUserId: actorUserId, TargetUserId: userId, ResourceType: "role", ResourceId: role.Code));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemoveRoleAsync(Guid actorUserId, Guid userId, Guid roleId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.roles.assign", cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await ownerGuard.LockAsync(cancellationToken);
        var role = await dbContext.Roles.SingleOrDefaultAsync(item => item.Id == roleId, cancellationToken) ?? throw new ApplicationNotFoundException("الدور غير موجود.");
        if (role.Code == "OWNER") await ownerGuard.EnsureCanRemoveOwnerRoleAsync(userId, cancellationToken);
        var assignment = await dbContext.UserRoles.SingleOrDefaultAsync(item => item.UserAccountId == userId && item.RoleId == roleId, cancellationToken);
        if (assignment is null) return;
        dbContext.UserRoles.Remove(assignment);
        auditService.Record(new AuditEventData("ROLE_REMOVED", "identity", "role_remove", "SUCCESS", ActorUserId: actorUserId, TargetUserId: userId, ResourceType: "role", ResourceId: role.Code));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SetPermissionOverrideAsync(Guid actorUserId, Guid userId, Guid permissionId, SetPermissionOverrideRequest request, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.permissions.assign", cancellationToken);
        if (request.ScopeStoreId.HasValue)
        {
            throw new ApplicationConflictException("لا يمكن حفظ صلاحية مرتبطة بمخزن قبل اعتماد جدول ربط المستخدمين بالمخازن.");
        }
        var permission = await dbContext.Permissions.SingleOrDefaultAsync(item => item.Id == permissionId && item.IsActive, cancellationToken) ?? throw new ApplicationNotFoundException("الصلاحية غير موجودة.");
        if (permission.Code == "legacy.cutover.authorize") throw new ApplicationForbiddenException("صلاحية التحويل النهائي تدار من خلال موافقة مرتبطة بعملية محددة.");
        var actorPermissions = await permissionService.ResolveEffectivePermissionsAsync(actorUserId, cancellationToken: cancellationToken);
        // An administrator must be able to remove an existing direct override even
        // when that override currently denies the actor the target permission.
        // Creating or changing a grant/deny still requires the actor to hold it.
        if (request.IsGranted.HasValue && !actorPermissions.Contains(permission.Code))
        {
            throw new ApplicationForbiddenException(IdentityErrors.PermissionDenied);
        }

        if (!await dbContext.UserAccounts.AnyAsync(item => item.Id == userId, cancellationToken))
        {
            throw new ApplicationNotFoundException("حساب المستخدم غير موجود.");
        }

        var existing = await dbContext.UserPermissionOverrides.SingleOrDefaultAsync(item => item.UserAccountId == userId && item.PermissionId == permissionId && item.ScopeStoreId == null, cancellationToken);
        var before = existing is null ? AuditEvidence.Fields(("state", PermissionStates.Inherit)) : AuditEvidence.Fields(("state", existing.IsGranted ? PermissionStates.Grant : PermissionStates.Deny), ("reason", existing.Reason));
        if (request.IsGranted is null)
        {
            if (existing is not null) dbContext.UserPermissionOverrides.Remove(existing);
        }
        else if (existing is null)
        {
            dbContext.UserPermissionOverrides.Add(new UserPermissionOverride { Id = Guid.NewGuid(), UserAccountId = userId, PermissionId = permissionId, IsGranted = request.IsGranted.Value, ScopeStoreId = null, Reason = request.Reason?.Trim(), GrantedByUserId = actorUserId, GrantedAtUtc = clock.UtcNow });
        }
        else
        {
            existing.IsGranted = request.IsGranted.Value;
            existing.ScopeStoreId = request.ScopeStoreId;
            existing.Reason = request.Reason?.Trim();
            existing.GrantedByUserId = actorUserId;
            existing.GrantedAtUtc = clock.UtcNow;
        }
        auditService.Record(new AuditEventData("PERMISSION_CHANGED", "identity", "permission_override", "SUCCESS", ActorUserId: actorUserId, TargetUserId: userId, ResourceType: "permission", ResourceId: permission.Code, Reason: request.Reason, Before: before, After: AuditEvidence.Fields(("state", request.IsGranted.HasValue ? (request.IsGranted.Value ? PermissionStates.Grant : PermissionStates.Deny) : PermissionStates.Inherit), ("scopeStatus", "GLOBAL"))));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PermissionEditorItem>> GetPermissionEditorAsync(Guid actorUserId, Guid userId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync(actorUserId, "identity.permissions.view", cancellationToken);
        return (await permissionService.GetEffectivePermissionDetailsAsync(userId, cancellationToken)).Select(item => new PermissionEditorItem(item.Id, item.Code, item.NameAr, item.NameEn, item.Module, item.Sensitivity, item.InheritedState, item.DirectState, item.EffectiveState, item.Source, item.ScopeStoreId, item.ScopeStatus)).ToList();
    }

    private async Task<UserResponse> BuildUserResponseAsync(UserAccount account, CancellationToken cancellationToken)
    {
        var roles = await dbContext.UserRoles.AsNoTracking().Where(item => item.UserAccountId == account.Id).Join(dbContext.Roles.AsNoTracking(), item => item.RoleId, role => role.Id, (_, role) => new { role.Id, role.Code, role.NameAr, role.NameEn }).OrderBy(item => item.Code).Select(item => new RoleSummaryResponse(item.Id, item.Code, item.NameAr, item.NameEn)).ToListAsync(cancellationToken);
        var direct = await (from item in dbContext.UserPermissionOverrides.AsNoTracking() join permission in dbContext.Permissions.AsNoTracking() on item.PermissionId equals permission.Id where item.UserAccountId == account.Id select $"{(item.IsGranted ? "+" : "-")}{permission.Code}").ToListAsync(cancellationToken);
        var employeeMap = await employeeLinkService.GetEmployeeIdsByUserAccountIdsAsync([account.Id], cancellationToken);
        Guid? employeeId = employeeMap.TryGetValue(account.Id, out var linkedEmployeeId) ? linkedEmployeeId : null;
        return MapUser(account, employeeId, roles, direct);
    }

    private UserResponse MapUser(UserAccount account, Guid? employeeId, IReadOnlyList<RoleSummaryResponse> roles, IReadOnlyList<string> direct) => new(account.Id, account.Username, account.DisplayName, account.Status.ToString(), account.LockedUntilUtc > clock.UtcNow, account.CreatedAtUtc, account.LastAuthenticatedAtUtc, employeeId, roles, direct, FormatLimit(account.MaxSalesDiscountPercent), FormatLimit(account.MaxSalesDiscountAmount));

    private static string? FormatLimit(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture);

    private static decimal? ParseDiscountLimit(string? text, string field, decimal? maximum)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (!decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
            || value < 0m || decimal.GetBits(value)[3] >> 16 > 4 || (maximum.HasValue && value > maximum.Value))
            throw new ApplicationValidationException(new Dictionary<string, string[]>
            {
                [field] = [maximum.HasValue ? $"الحد يجب أن يكون بين 0 و{maximum.Value.ToString(CultureInfo.InvariantCulture)}." : "الحد يجب أن يكون مبلغًا غير سالب حتى 4 منازل عشرية."]
            });
        return value;
    }

    private async Task EnsurePermissionAsync(Guid actorUserId, string permission, CancellationToken cancellationToken)
    {
        if (!(await permissionService.ResolveEffectivePermissionsAsync(actorUserId, cancellationToken: cancellationToken)).Contains(permission)) throw new ApplicationForbiddenException(IdentityErrors.PermissionDenied);
    }

    private async Task EnsureRolesAssignableAsync(Guid actorUserId, IEnumerable<Guid> roleIds, CancellationToken cancellationToken)
    {
        var actorPermissions = await permissionService.ResolveEffectivePermissionsAsync(actorUserId, cancellationToken: cancellationToken);
        var rolePermissionCodes = await (from rolePermission in dbContext.RolePermissions.AsNoTracking() join permission in dbContext.Permissions.AsNoTracking() on rolePermission.PermissionId equals permission.Id where roleIds.Contains(rolePermission.RoleId) select permission.Code).Distinct().ToListAsync(cancellationToken);
        if (rolePermissionCodes.Any(code => !actorPermissions.Contains(code))) throw new ApplicationForbiddenException("لا يمكن تعيين دور يفتح صلاحيات غير موجودة لديك.");
    }

    private async Task RevokeSessionsInternalAsync(Guid userId, string reason, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var sessions = await dbContext.UserSessions.Where(item => item.UserAccountId == userId && item.RevokedAtUtc == null).ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.RevokedAtUtc = now;
            session.RevocationReason = reason;
        }
    }

    private static string GenerateTemporaryPassword() => $"PC-{Convert.ToBase64String(RandomNumberGenerator.GetBytes(12)).Replace('+', 'A').Replace('/', 'B').Replace('=', 'C')}9";
}
