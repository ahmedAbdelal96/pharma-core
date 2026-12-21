using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Employees.DTOs;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Employees.Interfaces;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.Employees.Services;

public sealed class MonthlySalaryService(PharmaCoreDbContext db, IFinancialDocumentsService documents, ICurrentUserContext user, IAuditService audit, IClock clock) : IMonthlySalaryService
{
    public Task<MonthlySalarySummaryResponse> QueryAsync(int year, int month, CancellationToken ct = default)
    {
        Require("employees.salary.view");
        ValidatePeriod(year, month);
        return BuildAsync(year, month, ct);
    }

    public async Task<MonthlySalarySummaryResponse> PrepareAsync(int year, int month, CancellationToken ct = default)
    {
        Require("employees.salary.manage");
        ValidatePeriod(year, month);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"salary-obligations:{year:D4}-{month:D2}"}, 0))", ct);
        var existing = await db.MonthlySalaryObligations.Where(x => x.Year == year && x.Month == month).Select(x => x.EmployeeId).ToListAsync(ct);
        var employees = await db.Employees.Where(x => x.Status == EmploymentStatus.Active && x.MonthlySalary.HasValue && !existing.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(ct);
        foreach (var employee in employees)
            db.MonthlySalaryObligations.Add(new MonthlySalaryObligation { Id = Guid.NewGuid(), EmployeeId = employee.Id, Year = year, Month = month, AgreedAmount = employee.MonthlySalary!.Value, CreatedAtUtc = clock.UtcNow, CreatedByUserId = user.UserId ?? throw new ApplicationForbiddenException() });
        if (employees.Count > 0)
        {
            audit.Record(new AuditEventData("MONTHLY_SALARY_OBLIGATIONS_PREPARED", "employees", "salary_month_prepare", "SUCCESS", Reason: $"{year:D4}-{month:D2}", After: AuditEvidence.Fields(("year", year), ("month", month), ("createdCount", employees.Count))));
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return await BuildAsync(year, month, ct);
    }

    public async Task<SalaryPaymentResponse> PayAsync(CreateSalaryPaymentRequest request, CancellationToken ct = default)
    {
        Require("employees.salary.pay");
        var amount = ParseMoney(request.AmountText);
        var idempotencyKey = request.IdempotencyKey?.Trim();
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 400) throw Validation("idempotencyKey", "مفتاح العملية مطلوب ولا يتجاوز 400 حرف.");
        if (request.PaymentDate == default) throw Validation("paymentDate", "تاريخ الدفع مطلوب.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({idempotencyKey}, 0))", ct);
        var repeated = await db.SalaryPayments.SingleOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);
        if (repeated is not null)
        {
            var repeatedDocument = await db.FinancialDocuments.AsNoTracking().SingleAsync(x => x.Id == repeated.FinancialDocumentId, ct);
            if (repeated.ObligationId != request.ObligationId || repeated.Amount != amount || repeated.PaymentDate != request.PaymentDate || repeatedDocument.AccountId != request.AccountId)
                throw new ApplicationConflictException("مفتاح العملية مستخدم ببيانات مختلفة.");
            await tx.CommitAsync(ct);
            return await MapPaymentAsync(repeated, ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM monthly_salary_obligations WHERE id = {request.ObligationId} FOR UPDATE", ct);
        var obligation = await db.MonthlySalaryObligations.SingleOrDefaultAsync(x => x.Id == request.ObligationId, ct) ?? throw new ApplicationNotFoundException("استحقاق الراتب غير موجود.");
            var paid = await db.SalaryPayments.Where(x => x.ObligationId == obligation.Id && db.FinancialDocuments.Any(d => d.Id == x.FinancialDocumentId && d.Status == FinancialDocumentStatus.Posted)).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        if (amount > obligation.AgreedAmount - paid) throw new ApplicationConflictException("قيمة الدفعة أكبر من المتبقي لهذا الشهر.");
        var monthRef = $"SALARY:{obligation.Year:D4}-{obligation.Month:D2}:{obligation.EmployeeId:N}";
        var expense = await documents.PostSalaryExpenseInCurrentTransactionAsync(obligation.EmployeeId, monthRef, request.AccountId, request.AmountText, request.PaymentDate, "salary-payment:" + idempotencyKey, ct);
        var payment = new SalaryPayment { Id = Guid.NewGuid(), ObligationId = obligation.Id, FinancialDocumentId = expense.Id, Amount = amount, PaymentDate = request.PaymentDate, IdempotencyKey = idempotencyKey, CreatedByUserId = user.UserId ?? throw new ApplicationForbiddenException(), CreatedAtUtc = clock.UtcNow };
        db.SalaryPayments.Add(payment);
        audit.Record(new AuditEventData("EMPLOYEE_SALARY_PAID", "employees", "salary_payment", "SUCCESS", EmployeeId: obligation.EmployeeId, ResourceType: "salary_payment", ResourceId: payment.Id.ToString(), SourceReference: monthRef, After: AuditEvidence.Fields(("amountText", request.AmountText), ("financialDocumentId", expense.Id), ("accountId", request.AccountId), ("paymentDate", request.PaymentDate))));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(payment.Id, expense.Id, expense.AmountText, expense.BusinessDate, expense.Status.ToString(), expense.MovementId);
    }

    private async Task<MonthlySalarySummaryResponse> BuildAsync(int year, int month, CancellationToken ct)
    {
        var rows = await (from obligation in db.MonthlySalaryObligations.AsNoTracking()
                          join employee in db.Employees.AsNoTracking() on obligation.EmployeeId equals employee.Id
                          where obligation.Year == year && obligation.Month == month
                          orderby employee.NameAr, employee.Id
                          select new { obligation, employee.NameAr, employee.EmployeeCode }).ToListAsync(ct);
        var ids = rows.Select(x => x.obligation.Id).ToArray();
        var payments = await (from payment in db.SalaryPayments.AsNoTracking()
                              join document in db.FinancialDocuments.AsNoTracking() on payment.FinancialDocumentId equals document.Id
                              where ids.Contains(payment.ObligationId)
                              orderby payment.PaymentDate, payment.CreatedAtUtc
                              select new { payment, document.Status, document.MovementId }).ToListAsync(ct);
        var result = new List<MonthlySalaryEmployeeResponse>();
        foreach (var row in rows)
        {
            var history = payments.Where(x => x.payment.ObligationId == row.obligation.Id).ToList();
            var paid = history.Where(x => x.Status == FinancialDocumentStatus.Posted).Sum(x => x.payment.Amount);
            var remaining = row.obligation.AgreedAmount - paid;
            result.Add(new(row.obligation.Id, row.obligation.EmployeeId, row.NameAr, row.EmployeeCode, F(row.obligation.AgreedAmount), F(paid), F(remaining), remaining == 0 ? "Paid" : paid == 0 ? "Unpaid" : "Partial", history.Select(x => new SalaryPaymentResponse(x.payment.Id, x.payment.FinancialDocumentId, F(x.payment.Amount), x.payment.PaymentDate, x.Status.ToString(), x.MovementId)).ToList()));
        }
        var unknown = await db.Employees.CountAsync(x => x.Status == EmploymentStatus.Active && x.MonthlySalary == null, ct);
        return new(year, month, F(rows.Sum(x => x.obligation.AgreedAmount)), F(result.Sum(x => decimal.Parse(x.PaidAmountText, CultureInfo.InvariantCulture))), F(result.Sum(x => decimal.Parse(x.RemainingAmountText, CultureInfo.InvariantCulture))), rows.Count, unknown, result);
    }

    private async Task<SalaryPaymentResponse> MapPaymentAsync(SalaryPayment x, CancellationToken ct)
    {
        var doc = await db.FinancialDocuments.AsNoTracking().SingleAsync(d => d.Id == x.FinancialDocumentId, ct);
        return new(x.Id, doc.Id, F(x.Amount), x.PaymentDate, doc.Status.ToString(), doc.MovementId);
    }
    private static decimal ParseMoney(string text) { if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) || amount <= 0 || (decimal.GetBits(amount)[3] >> 16 & 0x7F) > 4) throw Validation("amountText", "اكتب مبلغًا موجبًا حتى 4 منازل عشرية."); return amount; }
    private static string F(decimal amount) => amount.ToString("0.####", CultureInfo.InvariantCulture);
    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private static void ValidatePeriod(int year, int month) { if (year is < 2000 or > 9999 || month is < 1 or > 12) throw Validation("period", "الشهر أو السنة غير صالحين."); }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
}
