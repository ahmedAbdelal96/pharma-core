using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Customers.DTOs;

namespace PharmaCore.Api.Modules.Customers.Interfaces;

public interface ICustomersService
{
    Task<PagedResult<CustomerResponse>> QueryAsync(QueryCustomersRequest request, CancellationToken cancellationToken = default);
    Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken cancellationToken = default);
    Task<CustomerResponse> UpdateAsync(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken = default);
    Task<CustomerResponse> GetAsync(Guid customerId, CancellationToken cancellationToken = default);
    Task<BulkCustomerLifecycleResponse> BulkSetLifecycleAsync(BulkCustomerLifecycleRequest request, CancellationToken cancellationToken = default);
}
