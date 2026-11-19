namespace PharmaCore.Api.Modules.Identity.Interfaces;

public sealed record UserAccountSummary(Guid Id, string Username, string DisplayName, string Status);

public interface IIdentityPublicReadService
{
    Task<UserAccountSummary?> GetUserAccountSummaryAsync(Guid userAccountId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserAccountSummary>> GetUserAccountSummariesAsync(bool activeOnly = true, CancellationToken cancellationToken = default);
}
