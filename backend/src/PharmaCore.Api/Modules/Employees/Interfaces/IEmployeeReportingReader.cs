namespace PharmaCore.Api.Modules.Employees.Interfaces;

/// <summary>Read-only salary facts for authorized reports; this contract never prepares or posts payroll effects.</summary>
public sealed record MonthlySalaryReportTotals(int ObligationCount, decimal ObligationAmount, decimal PaidAmount,
    decimal OutstandingAmount, int ActiveEmployeesWithUnknownSalary, int ActiveEmployeesWithoutPreparedObligation);

public interface IEmployeeReportingReader
{
    Task<MonthlySalaryReportTotals> ReadMonthlySalaryTotalsAsync(int year, int month, CancellationToken cancellationToken = default);
}
