using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Employees.DTOs;
using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.Api.Modules.Employees.Interfaces;

public interface IEmployeeService
{
    Task<PagedResult<EmployeeListResponse>> QueryAsync(QueryEmployeesRequest request, CancellationToken cancellationToken = default);
    Task<EmployeeResponse> GetAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<EmployeeResponse> CreateAsync(CreateEmployeeRequest request, CancellationToken cancellationToken = default);
    Task<EmployeeResponse> UpdateAsync(Guid employeeId, UpdateEmployeeRequest request, CancellationToken cancellationToken = default);
    Task<EmployeeResponse> SetMonthlySalaryAsync(Guid employeeId, SetMonthlySalaryRequest request, CancellationToken cancellationToken = default);
    Task<EmployeeResponse> ChangeStatusAsync(Guid employeeId, ChangeEmployeeStatusRequest request, CancellationToken cancellationToken = default);
    Task LinkAccountAsync(Guid employeeId, LinkEmployeeAccountRequest request, CancellationToken cancellationToken = default);
    Task UnlinkAccountAsync(Guid employeeId, string reason, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JobResponse>> GetJobsAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<UserAccountSummaryResponse>> GetAccountsAsync(QueryEmployeeAccountsRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<AuditEventResponse>> GetHistoryAsync(Guid employeeId, int page, int pageSize, CancellationToken cancellationToken = default);
}
