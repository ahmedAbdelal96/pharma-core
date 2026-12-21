using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Employees.Interfaces;

namespace PharmaCore.Api.Modules.Employees.Services;

public sealed class EmployeeReportingReader(PharmaCoreDbContext db) : IEmployeeReportingReader
{
    public async Task<MonthlySalaryReportTotals> ReadMonthlySalaryTotalsAsync(int year, int month, CancellationToken cancellationToken = default)
    {
        var obligations = db.MonthlySalaryObligations.AsNoTracking().Where(x => x.Year == year && x.Month == month);
        var obligationCount = await obligations.CountAsync(cancellationToken);
        var obligationAmount = await obligations.SumAsync(x => (decimal?)x.AgreedAmount, cancellationToken) ?? 0m;
        var paid = await (from payment in db.SalaryPayments.AsNoTracking()
                          join obligation in obligations on payment.ObligationId equals obligation.Id
                          join document in db.FinancialDocuments.AsNoTracking() on payment.FinancialDocumentId equals document.Id
                          where document.Status == FinancialDocumentStatus.Posted
                          select (decimal?)payment.Amount).SumAsync(cancellationToken) ?? 0m;
        var unknown = await db.Employees.AsNoTracking().CountAsync(x => x.Status == EmploymentStatus.Active && x.MonthlySalary == null, cancellationToken);
        var unprepared = await db.Employees.AsNoTracking().CountAsync(x => x.Status == EmploymentStatus.Active && x.MonthlySalary.HasValue
            && !db.MonthlySalaryObligations.Any(o => o.EmployeeId == x.Id && o.Year == year && o.Month == month), cancellationToken);
        return new(obligationCount, obligationAmount, paid, obligationAmount - paid, unknown, unprepared);
    }
}
