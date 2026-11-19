using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Pagination;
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

    public async Task<IReadOnlyList<UserAccountSummary>> GetUserAccountSummariesByIdsAsync(IEnumerable<Guid> userAccountIds, CancellationToken cancellationToken = default)
    {
        var ids = userAccountIds.Distinct().ToArray();
        if (ids.Length == 0) return [];
        return await dbContext.UserAccounts.AsNoTracking().Where(item => ids.Contains(item.Id)).OrderBy(item => item.DisplayName).ThenBy(item => item.Username)
            .Select(item => new UserAccountSummary(item.Id, item.Username, item.DisplayName, item.Status.ToString()))
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<UserAccountSummary>> QueryUserAccountSummariesAsync(QueryUserAccountSummariesRequest request, CancellationToken cancellationToken = default)
    {
        var query = dbContext.UserAccounts.AsNoTracking();
        if (request.ActiveOnly) query = query.Where(item => item.Status == AccountStatus.Active);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(item => item.Username.Contains(search) || item.DisplayName.Contains(search));
        }
        var page = request.ToPageRequest();
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(item => item.DisplayName).ThenBy(item => item.Username).Skip(page.Skip).Take(page.PageSize)
            .Select(item => new UserAccountSummary(item.Id, item.Username, item.DisplayName, item.Status.ToString())).ToListAsync(cancellationToken);
        return new PagedResult<UserAccountSummary>(items, page.Page, page.PageSize, total);
    }
}
