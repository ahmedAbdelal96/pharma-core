using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Employees.DTOs;
using PharmaCore.Api.Modules.Employees.Interfaces;
using PharmaCore.Api.Modules.Identity.DTOs;

namespace PharmaCore.Api.Modules.Employees.Controllers;

[ApiController]
[Route("api/employees")]
public sealed class EmployeesController(IEmployeeService service, IMonthlySalaryService salaryService) : ControllerBase
{
    [HttpGet]
    [RequirePermission("employees.list.view")]
    public async Task<ActionResult<PagedResult<EmployeeListResponse>>> Query([FromQuery] QueryEmployeesRequest request, CancellationToken cancellationToken) => Ok(await service.QueryAsync(request, cancellationToken));

    [HttpGet("jobs")]
    [RequirePermission("employees.list.view")]
    public async Task<ActionResult<IReadOnlyList<JobResponse>>> Jobs(CancellationToken cancellationToken) => Ok(await service.GetJobsAsync(cancellationToken));

    [HttpGet("accounts")]
    [RequirePermission("employees.edit")]
    public async Task<ActionResult<PagedResult<UserAccountSummaryResponse>>> Accounts([FromQuery] QueryEmployeeAccountsRequest request, CancellationToken cancellationToken) => Ok(await service.GetAccountsAsync(request, cancellationToken));

    [HttpGet("{employeeId:guid}")]
    [RequirePermission("employees.detail.view")]
    public async Task<ActionResult<EmployeeResponse>> Get(Guid employeeId, CancellationToken cancellationToken) => Ok(await service.GetAsync(employeeId, cancellationToken));

    [HttpGet("{employeeId:guid}/history")]
    [RequirePermission("identity.audit.view")]
    public async Task<ActionResult<PagedResult<AuditEventResponse>>> History(Guid employeeId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken cancellationToken = default) => Ok(await service.GetHistoryAsync(employeeId, page, pageSize, cancellationToken));

    [HttpPost]
    [RequirePermission("employees.create")]
    public async Task<ActionResult<EmployeeResponse>> Create(CreateEmployeeRequest request, CancellationToken cancellationToken) { var employee = await service.CreateAsync(request, cancellationToken); return CreatedAtAction(nameof(Get), new { employeeId = employee.Id }, employee); }

    [HttpPut("{employeeId:guid}")]
    [RequirePermission("employees.edit")]
    public async Task<ActionResult<EmployeeResponse>> Update(Guid employeeId, UpdateEmployeeRequest request, CancellationToken cancellationToken) => Ok(await service.UpdateAsync(employeeId, request, cancellationToken));

    [HttpPut("{employeeId:guid}/monthly-salary")]
    [RequirePermission("employees.salary.manage")]
    public async Task<ActionResult<EmployeeResponse>> SetMonthlySalary(Guid employeeId, SetMonthlySalaryRequest request, CancellationToken cancellationToken) => Ok(await service.SetMonthlySalaryAsync(employeeId, request, cancellationToken));

    [HttpGet("salaries/monthly")]
    [RequirePermission("employees.salary.view")]
    public async Task<ActionResult<MonthlySalarySummaryResponse>> MonthlySalaries([FromQuery] int year, [FromQuery] int month, CancellationToken cancellationToken) => Ok(await salaryService.QueryAsync(year, month, cancellationToken));

    [HttpPost("salaries/monthly/prepare")]
    [RequirePermission("employees.salary.manage")]
    public async Task<ActionResult<MonthlySalarySummaryResponse>> PrepareMonthlySalaries(PrepareMonthlySalariesRequest request, CancellationToken cancellationToken) => Ok(await salaryService.PrepareAsync(request.Year, request.Month, cancellationToken));

    [HttpPost("salaries/payments")]
    [RequirePermission("employees.salary.pay")]
    [RequirePermission("cash.expense.post")]
    public async Task<ActionResult<SalaryPaymentResponse>> PaySalary(CreateSalaryPaymentRequest request, CancellationToken cancellationToken) => Ok(await salaryService.PayAsync(request, cancellationToken));

    [HttpPost("{employeeId:guid}/status")]
    [RequirePermission("employees.retire")]
    public async Task<ActionResult<EmployeeResponse>> ChangeStatus(Guid employeeId, ChangeEmployeeStatusRequest request, CancellationToken cancellationToken) => Ok(await service.ChangeStatusAsync(employeeId, request, cancellationToken));

    [HttpPost("{employeeId:guid}/account")]
    [RequirePermission("employees.edit")]
    public async Task<IActionResult> LinkAccount(Guid employeeId, LinkEmployeeAccountRequest request, CancellationToken cancellationToken) { await service.LinkAccountAsync(employeeId, request, cancellationToken); return NoContent(); }

    [HttpDelete("{employeeId:guid}/account")]
    [RequirePermission("employees.edit")]
    public async Task<IActionResult> UnlinkAccount(Guid employeeId, [FromQuery] string reason, CancellationToken cancellationToken) { await service.UnlinkAccountAsync(employeeId, reason, cancellationToken); return NoContent(); }
}
