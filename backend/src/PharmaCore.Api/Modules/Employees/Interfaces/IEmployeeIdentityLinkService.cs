namespace PharmaCore.Api.Modules.Employees.Interfaces;

public interface IEmployeeIdentityLinkService
{
    Task LinkAsync(Guid employeeId, Guid userAccountId, CancellationToken cancellationToken = default);
    Task UnlinkAsync(Guid employeeId, Guid userAccountId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, Guid>> GetEmployeeIdsByUserAccountIdsAsync(IEnumerable<Guid> userAccountIds, CancellationToken cancellationToken = default);
}
