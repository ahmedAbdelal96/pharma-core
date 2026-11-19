using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Identity.Services;

public sealed class IdentityPublicReadService(PharmaCoreDbContext dbContext) : IIdentityPublicReadService
{
    public async Task<UserAccountSummary?> GetUserAccountSummaryAsync(Guid userAccountId, CancellationToken cancellationToken = default)
    {
        return await dbContext.UserAccounts.AsNoTracking()
            .Where(item => item.Id == userAccountId)
            .Select(item => new UserAccountSummary(item.Id, item.Username, item.DisplayName, item.Status.ToString()))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserAccountSummary>> GetUserAccountSummariesAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        var query = dbContext.UserAccounts.AsNoTracking();
        if (activeOnly) query = query.Where(item => item.Status == AccountStatus.Active);
        return await query.OrderBy(item => item.DisplayName)
            .Select(item => new UserAccountSummary(item.Id, item.Username, item.DisplayName, item.Status.ToString()))
            .ToListAsync(cancellationToken);
    }
}
