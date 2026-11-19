namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface IIdentityOwnerLifecycleGuard
{
    Task LockAsync(CancellationToken cancellationToken = default);
    Task EnsureCanSuspendAsync(Guid userAccountId, CancellationToken cancellationToken = default);
    Task EnsureCanRemoveOwnerRoleAsync(Guid userAccountId, CancellationToken cancellationToken = default);
}
