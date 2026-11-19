using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.Identity.Interfaces;

public sealed record UserAccountSummary(Guid Id, string Username, string DisplayName, string Status);

public interface IIdentityPublicReadService
{
    Task<UserAccountSummary?> GetUserAccountSummaryAsync(Guid userAccountId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserAccountSummary>> GetUserAccountSummariesByIdsAsync(IEnumerable<Guid> userAccountIds, CancellationToken cancellationToken = default);
    Task<PagedResult<UserAccountSummary>> QueryUserAccountSummariesAsync(QueryUserAccountSummariesRequest request, CancellationToken cancellationToken = default);
}

public sealed record QueryUserAccountSummariesRequest(int Page = 1, int PageSize = 25, string? Search = null, bool ActiveOnly = true)
{
    public PageRequest ToPageRequest() => new(Page, PageSize);
}
