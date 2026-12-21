using PharmaCore.Api.Modules.Employees.DTOs;

namespace PharmaCore.Api.Modules.Employees.Interfaces;

public interface IMonthlySalaryService
{
    Task<MonthlySalarySummaryResponse> QueryAsync(int year, int month, CancellationToken cancellationToken = default);
    Task<MonthlySalarySummaryResponse> PrepareAsync(int year, int month, CancellationToken cancellationToken = default);
    Task<SalaryPaymentResponse> PayAsync(CreateSalaryPaymentRequest request, CancellationToken cancellationToken = default);
}
