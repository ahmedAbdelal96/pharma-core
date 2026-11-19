namespace PharmaCore.Api.Modules.Identity.Interfaces;

public interface IIdentityLifecycleService
{
    Task SuspendAccountAsync(Guid userAccountId, Guid? employeeId, long? legacyEmployeeId, string reason, CancellationToken cancellationToken = default);
}
