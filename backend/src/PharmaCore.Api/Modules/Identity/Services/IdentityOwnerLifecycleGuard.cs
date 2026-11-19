using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Errors;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class IdentityOwnerLifecycleGuard(PharmaCoreDbContext dbContext) : IIdentityOwnerLifecycleGuard
{
    public Task LockAsync(CancellationToken cancellationToken = default) => dbContext.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore.owner-lifecycle', 0))", cancellationToken);
    public Task EnsureCanSuspendAsync(Guid userAccountId, CancellationToken cancellationToken = default) => EnsureCanChangeOwnerAsync(userAccountId, cancellationToken);
    public Task EnsureCanRemoveOwnerRoleAsync(Guid userAccountId, CancellationToken cancellationToken = default) => EnsureCanChangeOwnerAsync(userAccountId, cancellationToken);

    private async Task EnsureCanChangeOwnerAsync(Guid userAccountId, CancellationToken cancellationToken)
    {
        var ownerRoleId = await dbContext.Roles.AsNoTracking().Where(item => item.Code == "OWNER").Select(item => (Guid?)item.Id).SingleOrDefaultAsync(cancellationToken);
        if (!ownerRoleId.HasValue) return;
        if (!await dbContext.UserRoles.AnyAsync(item => item.UserAccountId == userAccountId && item.RoleId == ownerRoleId.Value, cancellationToken)) return;
        var activeOwners = await (from assignment in dbContext.UserRoles join account in dbContext.UserAccounts on assignment.UserAccountId equals account.Id where assignment.RoleId == ownerRoleId.Value && account.Status == AccountStatus.Active select account.Id).CountAsync(cancellationToken);
        if (activeOwners <= 1) throw new ApplicationConflictException(IdentityErrors.LastOwner);
    }
}
