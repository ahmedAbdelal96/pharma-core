using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Customers.DTOs;
using PharmaCore.Api.Modules.Customers.Interfaces;

namespace PharmaCore.Api.Modules.Customers.Controllers;

[ApiController, Route("api/customers")]
public sealed class CustomersController(ICustomersService service) : ControllerBase
{
    [HttpGet, RequirePermission("customers.view")]
    public Task<PagedResult<CustomerResponse>> Query([FromQuery] QueryCustomersRequest request, CancellationToken cancellationToken) => service.QueryAsync(request, cancellationToken);
    [HttpGet("{customerId:guid}"), RequirePermission("customers.view")]
    public Task<CustomerResponse> Get(Guid customerId, CancellationToken cancellationToken) => service.GetAsync(customerId, cancellationToken);
    [HttpPost, RequirePermission("customers.create")]
    public Task<CustomerResponse> Create(CreateCustomerRequest request, CancellationToken cancellationToken) => service.CreateAsync(request, cancellationToken);
    [HttpPut("{customerId:guid}"), RequirePermission("customers.edit")]
    public Task<CustomerResponse> Update(Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken) => service.UpdateAsync(customerId, request, cancellationToken);
    [HttpPost("bulk-lifecycle"), RequirePermission("customers.edit")]
    public Task<BulkCustomerLifecycleResponse> BulkLifecycle(BulkCustomerLifecycleRequest request, CancellationToken cancellationToken) => service.BulkSetLifecycleAsync(request, cancellationToken);
}
