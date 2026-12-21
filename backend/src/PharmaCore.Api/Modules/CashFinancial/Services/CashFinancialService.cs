using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

public sealed class CashFinancialService(PharmaCoreDbContext db, ICurrentUserContext user, IAuditService audit, IClock clock, IPharmacyCalendar calendar) : ICashFinancialService
{
    public async Task<CheckoutFinancialContext> GetCheckoutContextAsync(Guid storeLocationId, CancellationToken cancellationToken = default)
    {
        var accounts = await db.FinancialAccounts.AsNoTracking().Where(x => x.StoreLocationId == storeLocationId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId) && (x.Type != FinancialAccountType.CashDrawer || x.IsDefault)).OrderBy(x => x.Type).ThenBy(x => x.Name).Select(x => new CheckoutAccountOption(x.Id, x.Type, x.Name, x.ExternalReferenceMasked, x.IsDefault, x.PaymentFeeMode, x.PaymentFeeValue.ToString("0.####", CultureInfo.InvariantCulture), x.PaymentFeeMinimum.HasValue ? x.PaymentFeeMinimum.Value.ToString("0.####", CultureInfo.InvariantCulture) : null, x.PaymentFeeMaximum.HasValue ? x.PaymentFeeMaximum.Value.ToString("0.####", CultureInfo.InvariantCulture) : null, x.PaymentFeeBearer, x.AllowCustomerFee)).ToListAsync(cancellationToken);
        return new CheckoutFinancialContext(accounts, "EGP", "المبالغ المالية تقبل حتى 4 منازل عشرية، ولا يتم التقريب تلقائيًا.");
    }

    public async Task<PagedResult<FinancialAccountResponse>> QueryAccountsAsync(Guid? storeLocationId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("cash.balances.view"); var p = new PageRequest(page, pageSize); var query = db.FinancialAccounts.AsNoTracking(); if (storeLocationId.HasValue) query = query.Where(x => x.StoreLocationId == storeLocationId.Value); var total = await query.CountAsync(cancellationToken); var items = await query.OrderBy(x => x.StoreLocationId).ThenBy(x => x.Type).ThenBy(x => x.Name).Skip(p.Skip).Take(p.PageSize).ToListAsync(cancellationToken); var ids = items.Select(x => x.Id).ToArray(); var balances = await db.AccountMovements.AsNoTracking().Where(x => ids.Contains(x.AccountId)).GroupBy(x => x.AccountId).Select(g => new { g.Key, Balance = g.Sum(x => x.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Balance, cancellationToken); var tokens = await db.FinancialAccounts.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") }).ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken); return new PagedResult<FinancialAccountResponse>(items.Select(x => Map(x, balances.GetValueOrDefault(x.Id), tokens.GetValueOrDefault(x.Id))).ToList(), p.Page, p.PageSize, total);
    }

    public async Task<FinancialAccountResponse> CreateAccountAsync(CreateFinancialAccountRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.account.manage"); _ = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود."); var name = Clean(request.Name) ?? throw Validation("name", "اسم الحساب مطلوب."); if (request.RequireCashierShift && request.Type != FinancialAccountType.CashDrawer) throw Validation("requireCashierShift", "شرط الوردية متاح لأدراج النقدية فقط."); var fee = ParseAccountFee(request.PaymentFeeMode, request.PaymentFeeValueText, request.PaymentFeeMinimumText, request.PaymentFeeMaximumText, request.PaymentFeeBearer, request.AllowCustomerFee); if (fee.Mode != PaymentFeeMode.None) Require("cash.payment-fee.manage"); if (await db.FinancialAccounts.AnyAsync(x => x.StoreLocationId == request.StoreLocationId && x.Type == request.Type && x.Name == name, cancellationToken)) throw new ApplicationConflictException("اسم الحساب مستخدم في نفس النوع والمخزن."); await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken); if (request.IsDefault) { var old = await db.FinancialAccounts.Where(x => x.StoreLocationId == request.StoreLocationId && x.Type == request.Type && x.IsDefault).ToListAsync(cancellationToken); foreach (var x in old) x.IsDefault = false; } var now = clock.UtcNow; var entity = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = request.StoreLocationId, Type = request.Type, Name = name, ExternalReferenceMasked = Clean(request.ExternalReferenceMasked), IsDefault = request.IsDefault, RequireCashierShift = request.RequireCashierShift, PaymentFeeMode = fee.Mode, PaymentFeeValue = fee.Value, PaymentFeeMinimum = fee.Minimum, PaymentFeeMaximum = fee.Maximum, PaymentFeeBearer = fee.Bearer, AllowCustomerFee = fee.AllowCustomerFee, AssignedUserId = request.AssignedUserId, CreatedAtUtc = now, UpdatedAtUtc = now, CreatedByUserId = user.UserId }; db.FinancialAccounts.Add(entity); audit.Record(new AuditEventData("CASH_ACCOUNT_CREATED", "cash-financial", "account_create", "SUCCESS", ResourceType: "financial_account", ResourceId: entity.Id.ToString(), After: AuditEvidence.Fields(("storeLocationId", entity.StoreLocationId), ("type", entity.Type.ToString()), ("name", entity.Name), ("isDefault", entity.IsDefault), ("requireCashierShift", entity.RequireCashierShift), ("paymentFeeMode", fee.Mode.ToString()), ("paymentFeeBearer", fee.Bearer.ToString()), ("allowCustomerFee", fee.AllowCustomerFee), ("externalReferenceMasked", entity.ExternalReferenceMasked)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return Map(entity, 0m, db.Entry(entity).Property<uint>("xmin").CurrentValue);
    }

    public async Task<FinancialAccountResponse> UpdateAccountAsync(Guid accountId, UpdateFinancialAccountRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.account.manage"); var entity = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken) ?? throw new ApplicationNotFoundException("الحساب المالي غير موجود.");
        var before = new { entity.Name, entity.IsActive, entity.IsDefault, entity.RequireCashierShift, PaymentFeeMode = entity.PaymentFeeMode.ToString(), PaymentFeeValueText = Format(entity.PaymentFeeValue), PaymentFeeMinimumText = entity.PaymentFeeMinimum.HasValue ? Format(entity.PaymentFeeMinimum.Value) : null, PaymentFeeMaximumText = entity.PaymentFeeMaximum.HasValue ? Format(entity.PaymentFeeMaximum.Value) : null, PaymentFeeBearer = entity.PaymentFeeBearer.ToString(), entity.AllowCustomerFee, entity.AssignedUserId };
        db.Entry(entity).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken; if (request.IsDefault == true) { var old = await db.FinancialAccounts.Where(x => x.StoreLocationId == entity.StoreLocationId && x.Type == entity.Type && x.IsDefault && x.Id != entity.Id).ToListAsync(cancellationToken); foreach (var x in old) x.IsDefault = false; } entity.Name = Clean(request.Name) ?? throw Validation("name", "اسم الحساب مطلوب."); entity.IsActive = request.IsActive ?? entity.IsActive; entity.IsDefault = request.IsDefault ?? entity.IsDefault; entity.AssignedUserId = request.AssignedUserId; if (request.RequireCashierShift.HasValue) { if (request.RequireCashierShift.Value && entity.Type != FinancialAccountType.CashDrawer) throw Validation("requireCashierShift", "شرط الوردية متاح لأدراج النقدية فقط."); if (!request.RequireCashierShift.Value && await db.CashierShifts.AnyAsync(x => x.AccountId == entity.Id && x.Status == CashierShiftStatus.Open, cancellationToken)) throw new ApplicationConflictException("أغلق الوردية المفتوحة قبل تغيير سياسة الحساب."); entity.RequireCashierShift = request.RequireCashierShift.Value; } if (request.PaymentFeeMode.HasValue || request.PaymentFeeValueText is not null || request.PaymentFeeMinimumText is not null || request.PaymentFeeMaximumText is not null || request.PaymentFeeBearer.HasValue || request.AllowCustomerFee.HasValue) { Require("cash.payment-fee.manage"); var fee = ParseAccountFee(request.PaymentFeeMode ?? entity.PaymentFeeMode, request.PaymentFeeValueText ?? entity.PaymentFeeValue.ToString("0.####", CultureInfo.InvariantCulture), request.PaymentFeeMinimumText ?? entity.PaymentFeeMinimum?.ToString("0.####", CultureInfo.InvariantCulture), request.PaymentFeeMaximumText ?? entity.PaymentFeeMaximum?.ToString("0.####", CultureInfo.InvariantCulture), request.PaymentFeeBearer ?? entity.PaymentFeeBearer, request.AllowCustomerFee ?? entity.AllowCustomerFee); entity.PaymentFeeMode = fee.Mode; entity.PaymentFeeValue = fee.Value; entity.PaymentFeeMinimum = fee.Minimum; entity.PaymentFeeMaximum = fee.Maximum; entity.PaymentFeeBearer = fee.Bearer; entity.AllowCustomerFee = fee.AllowCustomerFee; } entity.UpdatedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("CASH_ACCOUNT_UPDATED", "cash-financial", "account_update", "SUCCESS", ResourceType: "financial_account", ResourceId: entity.Id.ToString(), Before: AuditEvidence.Fields(("name", before.Name), ("isActive", before.IsActive), ("isDefault", before.IsDefault), ("requireCashierShift", before.RequireCashierShift), ("paymentFeeMode", before.PaymentFeeMode), ("paymentFeeValueText", before.PaymentFeeValueText), ("paymentFeeMinimumText", before.PaymentFeeMinimumText), ("paymentFeeMaximumText", before.PaymentFeeMaximumText), ("paymentFeeBearer", before.PaymentFeeBearer), ("allowCustomerFee", before.AllowCustomerFee), ("assignedUserId", before.AssignedUserId)), After: AuditEvidence.Fields(("name", entity.Name), ("isActive", entity.IsActive), ("isDefault", entity.IsDefault), ("requireCashierShift", entity.RequireCashierShift), ("paymentFeeMode", entity.PaymentFeeMode.ToString()), ("paymentFeeValueText", Format(entity.PaymentFeeValue)), ("paymentFeeMinimumText", entity.PaymentFeeMinimum.HasValue ? Format(entity.PaymentFeeMinimum.Value) : null), ("paymentFeeMaximumText", entity.PaymentFeeMaximum.HasValue ? Format(entity.PaymentFeeMaximum.Value) : null), ("paymentFeeBearer", entity.PaymentFeeBearer.ToString()), ("allowCustomerFee", entity.AllowCustomerFee), ("assignedUserId", entity.AssignedUserId))));
        try { await db.SaveChangesAsync(cancellationToken); } catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("الحساب اتعدل من مستخدم آخر. أعد تحميله."); } return Map(entity, await db.AccountMovements.Where(x => x.AccountId == entity.Id).SumAsync(x => x.Amount, cancellationToken), db.Entry(entity).Property<uint>("xmin").CurrentValue);
    }

    public async Task<PagedResult<AccountMovementResponse>> QueryMovementsAsync(Guid? accountId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("cash.summary.view");
        var request = new PageRequest(page, pageSize);
        var query = db.AccountMovements.AsNoTracking().AsQueryable();
        if (accountId.HasValue) query = query.Where(x => x.AccountId == accountId.Value);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);
        var actorNames = await ActorNamesAsync(rows, cancellationToken);
        var items = rows.Select(x => MapMovement(x, x.ActorUserId is Guid id && actorNames.TryGetValue(id, out var name) ? name : null)).ToList();
        return new PagedResult<AccountMovementResponse>(items, request.Page, request.PageSize, total);
    }

    public async Task<FinancialAccountStatementResponse> GetAccountStatementAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.balances.view");
        if (request.From > request.To) throw Validation("from", "بداية الفترة يجب أن تسبق نهايتها.");
        var account = await db.FinancialAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken) ?? throw new ApplicationNotFoundException("الحساب المالي غير موجود.");
        var startUtc = calendar.GetStartOfBusinessDateUtc(request.From);
        var endUtc = calendar.GetStartOfBusinessDateUtc(request.To.AddDays(1));
        var all = db.AccountMovements.AsNoTracking().Where(x => x.AccountId == accountId);
        var opening = await all.Where(x => x.BusinessDate.HasValue ? x.BusinessDate.Value < request.From : x.CreatedAtUtc < startUtc).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var range = all.Where(x => x.BusinessDate.HasValue
            ? x.BusinessDate.Value >= request.From && x.BusinessDate.Value <= request.To
            : x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc);
        var incoming = await range.Where(x => x.Amount > 0).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var outgoing = await range.Where(x => x.Amount < 0).SumAsync(x => (decimal?)-x.Amount, cancellationToken) ?? 0m;
        var movementCount = await range.LongCountAsync(cancellationToken);
        var filtered = range.AsQueryable();
        if (request.MovementType.HasValue) filtered = filtered.Where(x => x.MovementType == request.MovementType.Value);
        var search = Clean(request.Search);
        if (search is not null) filtered = filtered.Where(x => x.SourceDocumentId.Contains(search) || x.SourceModule.Contains(search) || (x.Reason != null && x.Reason.Contains(search)) || (x.OperatorReference != null && x.OperatorReference.Contains(search)) || (x.ClassificationCode != null && x.ClassificationCode.Contains(search)));
        var total = await filtered.CountAsync(cancellationToken);
        var page = new PageRequest(request.Page, request.PageSize);
        var rows = await filtered.OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var actorNames = await ActorNamesAsync(rows, cancellationToken);
        return new(accountId, account.Name, request.From, request.To, Format(opening), Format(incoming), Format(outgoing), Format(opening + incoming - outgoing), movementCount, rows.Select(x => MapMovement(x, x.ActorUserId is Guid id && actorNames.TryGetValue(id, out var name) ? name : null)).ToList(), page.Page, page.PageSize, total, (int)Math.Ceiling(total / (double)page.PageSize));
    }

    public async Task<byte[]> ExportAccountStatementCsvAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken = default)
    {
        var statement = await GetCompleteAccountStatementForExportAsync(accountId, request, cancellationToken);
        var csv = new StringBuilder();
        csv.AppendLine(Csv("الحساب", statement.AccountName));
        csv.AppendLine(Csv("الفترة", $"{statement.From:yyyy-MM-dd} - {statement.To:yyyy-MM-dd}"));
        csv.AppendLine(Csv("رصيد أول المدة", statement.OpeningBalanceText));
        csv.AppendLine(Csv("الوارد", statement.IncomingText));
        csv.AppendLine(Csv("المنصرف", statement.OutgoingText));
        csv.AppendLine(Csv("رصيد آخر المدة", statement.ClosingBalanceText));
        csv.AppendLine(Csv("عدد الحركات المطابقة", statement.TotalCount.ToString(CultureInfo.InvariantCulture)));
        csv.AppendLine(Csv("تاريخ العمل", "نوع الحركة", "التصنيف", "المستند المصدري", "المبلغ", "البيان", "بواسطة", "حالة العكس"));
        foreach (var item in statement.Items)
        {
            csv.AppendLine(Csv(item.BusinessDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? item.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
                ArabicMovement(item.MovementType), item.ClassificationCode ?? string.Empty, item.SourceDocumentId, item.AmountText,
                item.Reason ?? string.Empty, item.ActorDisplayName ?? string.Empty, item.ReversesMovementId.HasValue ? "حركة عكس" : "أصل"));
        }
        await AuditStatementExportAsync(accountId, statement.TotalCount, "csv", cancellationToken);
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    public async Task<FinancialAccountStatementResponse> GetAccountStatementForPrintAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.balances.view");
        var statement = await GetCompleteAccountStatementForExportAsync(accountId, request, cancellationToken);
        await AuditStatementExportAsync(accountId, statement.TotalCount, "print", cancellationToken);
        return statement;
    }

    public async Task<byte[]> ExportAccountStatementXlsxAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken = default)
    {
        var statement = await GetCompleteAccountStatementForExportAsync(accountId, request, cancellationToken);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("كشف الحساب");
        sheet.Cell(1, 1).Value = "كشف حساب مالي";
        sheet.Cell(2, 1).Value = "الحساب"; sheet.Cell(2, 2).Value = statement.AccountName;
        sheet.Cell(3, 1).Value = "الفترة"; sheet.Cell(3, 2).Value = $"{statement.From:yyyy-MM-dd} - {statement.To:yyyy-MM-dd}";
        sheet.Cell(4, 1).Value = "رصيد أول المدة"; sheet.Cell(4, 2).Value = statement.OpeningBalanceText;
        sheet.Cell(5, 1).Value = "الوارد"; sheet.Cell(5, 2).Value = statement.IncomingText;
        sheet.Cell(6, 1).Value = "المنصرف"; sheet.Cell(6, 2).Value = statement.OutgoingText;
        sheet.Cell(7, 1).Value = "رصيد آخر المدة"; sheet.Cell(7, 2).Value = statement.ClosingBalanceText;
        sheet.Cell(8, 1).Value = "عدد الحركات المطابقة"; sheet.Cell(8, 2).Value = statement.TotalCount;
        var headers = new[] { "تاريخ العمل", "نوع الحركة", "التصنيف", "المستند المصدري", "المبلغ", "البيان", "بواسطة", "حالة العكس" };
        for (var i = 0; i < headers.Length; i++) sheet.Cell(10, i + 1).Value = headers[i];
        var rowIndex = 11;
        foreach (var item in statement.Items)
        {
            var values = new object?[] { item.BusinessDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? item.CreatedAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture), ArabicMovement(item.MovementType), item.ClassificationCode ?? string.Empty, item.SourceDocumentId, item.AmountText, item.Reason ?? string.Empty, item.ActorDisplayName ?? string.Empty, item.ReversesMovementId.HasValue ? "حركة عكس" : "أصل" };
            for (var i = 0; i < values.Length; i++) sheet.Cell(rowIndex, i + 1).Value = XLCellValue.FromObject(values[i]);
            rowIndex++;
        }
        sheet.Range(10, 1, 10, headers.Length).Style.Font.Bold = true;
        sheet.RightToLeft = true;
        sheet.SheetView.FreezeRows(10);
        sheet.Columns().AdjustToContents(8, 48);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        await AuditStatementExportAsync(accountId, statement.TotalCount, "xlsx", cancellationToken);
        return stream.ToArray();
    }

    private async Task<FinancialAccountStatementResponse> GetCompleteAccountStatementForExportAsync(Guid accountId, QueryFinancialAccountStatementRequest request, CancellationToken cancellationToken)
    {
        const int exportLimit = 10_000;
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancellationToken);
        var first = await GetAccountStatementAsync(accountId, new QueryFinancialAccountStatementRequest { From = request.From, To = request.To, Search = request.Search, MovementType = request.MovementType, Page = 1, PageSize = 100 }, cancellationToken);
        if (first.TotalCount > exportLimit) throw Validation("export", $"التصدير محدود بـ {exportLimit:N0} حركة. ضيّق الفترة أو الفلاتر.");

        var startUtc = calendar.GetStartOfBusinessDateUtc(request.From);
        var endUtc = calendar.GetStartOfBusinessDateUtc(request.To.AddDays(1));
        var query = db.AccountMovements.AsNoTracking().Where(x => x.AccountId == accountId && (x.BusinessDate.HasValue
            ? x.BusinessDate.Value >= request.From && x.BusinessDate.Value <= request.To
            : x.CreatedAtUtc >= startUtc && x.CreatedAtUtc < endUtc));
        if (request.MovementType.HasValue) query = query.Where(x => x.MovementType == request.MovementType.Value);
        var search = Clean(request.Search);
        if (search is not null) query = query.Where(x => x.SourceDocumentId.Contains(search) || x.SourceModule.Contains(search) || (x.Reason != null && x.Reason.Contains(search)) || (x.OperatorReference != null && x.OperatorReference.Contains(search)) || (x.ClassificationCode != null && x.ClassificationCode.Contains(search)));
        var rows = await query.OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).Take(exportLimit + 1).ToListAsync(cancellationToken);
        if (rows.Count != first.TotalCount) throw new ApplicationConflictException("تغير سجل الحركات أثناء تجهيز الكشف. أعد المحاولة.");

        var actorNames = await ActorNamesAsync(rows, cancellationToken);
        var items = rows.Select(x => MapMovement(x, x.ActorUserId is Guid id && actorNames.TryGetValue(id, out var name) ? name : null)).ToArray();
        await transaction.CommitAsync(cancellationToken);
        return first with { Items = items, Page = 1, PageSize = Math.Max(items.Length, 1), TotalPages = 1 };
    }

    private async Task AuditStatementExportAsync(Guid accountId, int rowCount, string format, CancellationToken cancellationToken)
        => await audit.RecordAndSaveAsync(new AuditEventData("FINANCIAL_ACCOUNT_STATEMENT_EXPORTED", "cash-financial", "account_statement_export", "SUCCESS", ResourceType: "financial_account", ResourceId: accountId.ToString(), After: AuditEvidence.Fields(("format", format), ("rowCount", rowCount))), cancellationToken);

    private static string Csv(params string[] values) => string.Join(',', values.Select(value => $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""));

    private static string ArabicMovement(FinancialMovementType movementType) => movementType switch
    {
        FinancialMovementType.SaleTender => "تحصيل مبيعات", FinancialMovementType.SaleRefund => "رد مبيعات", FinancialMovementType.CustomerCollection => "تحصيل عميل",
        FinancialMovementType.SupplierPayment => "سداد مورد", FinancialMovementType.SupplierRefund => "رد مورد", FinancialMovementType.CashDeposit => "إيداع",
        FinancialMovementType.CashWithdrawal => "سحب", FinancialMovementType.Expense => "مصروف", FinancialMovementType.OtherIncome => "إيراد آخر",
        FinancialMovementType.InternalTransfer => "تحويل بين الحسابات", FinancialMovementType.OpeningBalance => "رصيد افتتاحي", FinancialMovementType.Reversal => "عكس حركة",
        FinancialMovementType.PaymentProcessingFee => "رسوم تحصيل", FinancialMovementType.OwnerContribution => "مساهمة من المالك", FinancialMovementType.OwnerWithdrawal => "سحب للمالك", _ => movementType.ToString()
    };

    public async Task<PagedResult<CustomerReceivableResponse>> QueryReceivablesAsync(Guid customerId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("customers.financial.view");
        _ = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId, cancellationToken) ?? throw new ApplicationNotFoundException("العميل غير موجود.");
        var request = new PageRequest(page, pageSize);
        var query = db.CustomerReceivables.AsNoTracking().Where(x => x.CustomerId == customerId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);
        var ids = rows.Select(x => x.Id).ToArray();
        var allocations = await db.CustomerCollectionAllocations.AsNoTracking().Where(x => ids.Contains(x.CustomerReceivableId)).OrderBy(x => x.CreatedAtUtc).Select(x => new CustomerCollectionAllocationResponse(x.Id, x.AccountMovementId, x.CustomerReceivableId, x.AmountText, x.CreatedAtUtc)).ToListAsync(cancellationToken);
        var items = rows.Select(x => new CustomerReceivableResponse(x.Id, x.CustomerId, x.SourceDocumentId, x.OriginalAmountText, x.OutstandingAmountText, x.CreatedAtUtc, x.UpdatedAtUtc, allocations.Where(a => a.CustomerReceivableId == x.Id).ToList())).ToList();
        return new PagedResult<CustomerReceivableResponse>(items, request.Page, request.PageSize, total);
    }

    public async Task<SaleSettlementResult> PostSaleSettlementAsync(SaleSettlementRequest request, CancellationToken cancellationToken = default)
    {
        if (!TryMoney(request.TotalText, out var total) || total <= 0m) throw Validation("totalText", "إجمالي الفاتورة غير صالح."); if (string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw Validation("idempotencyKey", "مفتاح إعادة المحاولة مطلوب.");
        var allocations = request.Allocations?.ToList() ?? []; if (allocations.Count == 0) allocations.Add(new SaleSettlementAllocation(SaleTenderMethod.CashDrawer, request.TotalText));
        var parsed = allocations.Select((x, i) => (Allocation: x, Index: i, Amount: ParsePositiveMoney(x.AmountText, $"allocations[{i}].amountText"))).ToList(); if (parsed.Sum(x => x.Amount) != total) throw new ApplicationConflictException("مجموع طرق الدفع يجب أن يساوي إجمالي الفاتورة بدقة.");
        var cashRows = parsed.Where(x => x.Allocation.Method == SaleTenderMethod.CashDrawer).ToList();
        decimal change = 0m;
        IDbContextTransaction? owned = null; if (db.Database.CurrentTransaction is null) owned = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var existing = await db.AccountMovements.Where(x => x.SourceModule == "Sales" && x.SourceDocumentId == request.SaleId.ToString()).OrderBy(x => x.Id).ToListAsync(cancellationToken);
            var existingReceivable = await db.CustomerReceivables.SingleOrDefaultAsync(x => x.SourceDocumentId == request.SaleId.ToString(), cancellationToken);
            if (existing.Count > 0 || existingReceivable is not null)
            {
                if (existing.Count(x => x.MovementType == FinancialMovementType.SaleTender) != parsed.Count(x => x.Allocation.Method != SaleTenderMethod.Credit)) throw new ApplicationConflictException("نتيجة التسوية موجودة بمحتوى مختلف.");
                await (owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask); return BuildResult(existing, existingReceivable);
            }
            var movementIds = new List<Guid>(); decimal credit = 0m; decimal collected = 0m; var accountRows = new List<(FinancialAccount Account, SaleSettlementAllocation Allocation, decimal Amount, int Index, decimal TotalFee, decimal CustomerFee, decimal PharmacyFee)>();
            foreach (var item in parsed)
            {
                FinancialAccount? account = null;
                if (item.Allocation.Method == SaleTenderMethod.CashDrawer && item.Allocation.AccountId.HasValue) throw new ApplicationBlockedException("البيع النقدي يستخدم درج النقدية الافتراضي فقط.", ["CASH-DEFAULT-ONLY"]);
                if (item.Allocation.Method != SaleTenderMethod.Credit) account = await ResolveAccountAsync(request.StoreLocationId, ToAccountType(item.Allocation.Method), item.Allocation.Method == SaleTenderMethod.CashDrawer ? null : item.Allocation.AccountId, cancellationToken);
                if (account is not null)
                {
                    var fee = CalculatePaymentFee(account, item.Amount, item.Allocation, item.Index);
                    accountRows.Add((account, item.Allocation with { FeeAmountText = Format(fee.Total), CustomerFeeAmountText = Format(fee.Customer), PharmacyFeeAmountText = Format(fee.Pharmacy), FeePolicySnapshot = fee.Policy }, item.Amount, item.Index, fee.Total, fee.Customer, fee.Pharmacy));
                }
                if (item.Allocation.Method == SaleTenderMethod.Credit) credit += item.Amount; else collected += item.Amount;
            }
            if (request.CashReceivedText is not null)
            {
                if (cashRows.Count != 1) throw new ApplicationConflictException("المبلغ المستلم يُستخدم فقط مع تحصيل نقدي واحد.");
                var cashRow = accountRows.Single(x => x.Index == cashRows[0].Index);
                var required = cashRow.Amount + cashRow.CustomerFee;
                var received = ParseNonNegativeMoney(request.CashReceivedText, "cashReceivedText");
                if (received < required) throw new ApplicationConflictException("المبلغ المستلم أقل من قيمة البيع والرسوم المعلنة؛ لم تتحول العملية إلى آجل.");
                change = received - required;
            }
            if (credit > 0m)
            {
                if (!request.CustomerId.HasValue) throw new ApplicationBlockedException("البيع الآجل يحتاج عميلًا مسجلًا ومؤهلًا.", ["CUSTOMER-CREDIT-REQUIRED"]);
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customers WHERE id = {request.CustomerId.Value} FOR UPDATE", cancellationToken);
                var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == request.CustomerId.Value, cancellationToken) ?? throw new ApplicationNotFoundException("العميل غير موجود."); if (!customer.IsActive || !customer.CreditEligible || !customer.CreditLimit.HasValue) throw new ApplicationBlockedException("العميل غير مؤهل للبيع الآجل أو لا يملك حد ائتمان معتمدًا.", ["CUSTOMER-CREDIT-BLOCKED"]); var prior = await db.CustomerReceivables.Where(x => x.CustomerId == customer.Id).SumAsync(x => x.OutstandingAmount, cancellationToken); if (prior + credit > customer.CreditLimit.Value) throw new ApplicationBlockedException("البيع سيتجاوز حد ائتمان العميل.", ["CUSTOMER-CREDIT-LIMIT"]);
            }
            var now = clock.UtcNow;
            foreach (var row in accountRows)
            {
                var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = row.Account.Id, MovementType = FinancialMovementType.SaleTender, Amount = row.Amount + row.CustomerFee, AmountText = Format(row.Amount + row.CustomerFee), SourceModule = "Sales", SourceDocumentId = request.SaleId.ToString(), SourceLineId = row.Index.ToString(CultureInfo.InvariantCulture), IdempotencyKey = $"{request.IdempotencyKey.Trim()}:{row.Index}", OperatorReference = Clean(row.Allocation.OperatorReference), ExternalReconciliationStatus = row.Allocation.Method == SaleTenderMethod.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = row.CustomerFee > 0m ? "SALE_TENDER_WITH_CUSTOMER_FEE" : "SALE_TENDER", Account = row.Account };
                movement.CashierShiftId = await ResolveCashierShiftAsync(row.Account, cancellationToken); db.AccountMovements.Add(movement); movementIds.Add(movement.Id);
                if (row.PharmacyFee > 0m)
                {
                    var feeMovement = new AccountMovement { Id = Guid.NewGuid(), AccountId = row.Account.Id, MovementType = FinancialMovementType.PaymentProcessingFee, Amount = -row.PharmacyFee, AmountText = Format(-row.PharmacyFee), SourceModule = "Sales", SourceDocumentId = request.SaleId.ToString(), SourceLineId = row.Index.ToString(CultureInfo.InvariantCulture), IdempotencyKey = $"{request.IdempotencyKey.Trim()}:{row.Index}:fee", OperatorReference = Clean(row.Allocation.OperatorReference), ExternalReconciliationStatus = row.Allocation.Method == SaleTenderMethod.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = "PAYMENT_PROCESSING_FEE", Reason = row.Allocation.FeeOverrideReason ?? "رسوم معالجة الدفع حسب إعداد الحساب", Account = row.Account };
                    feeMovement.CashierShiftId = await ResolveCashierShiftAsync(row.Account, cancellationToken); db.AccountMovements.Add(feeMovement); movementIds.Add(feeMovement.Id);
                }
            }
            Guid? receivableId = null; if (credit > 0m) { var receivable = new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = request.CustomerId!.Value, SourceDocumentId = request.SaleId.ToString(), OriginalAmount = credit, OutstandingAmount = credit, OriginalAmountText = credit.ToString("0.####", CultureInfo.InvariantCulture), OutstandingAmountText = credit.ToString("0.####", CultureInfo.InvariantCulture), IdempotencyKey = $"{request.IdempotencyKey.Trim()}:credit", CreatedAtUtc = now, UpdatedAtUtc = now }; db.CustomerReceivables.Add(receivable); receivableId = receivable.Id; }
            audit.Record(new AuditEventData("CASH_SALE_SETTLEMENT_POSTED", "cash-financial", "sale_settlement_post", "SUCCESS", ResourceType: "sale", ResourceId: request.SaleId.ToString(), SourceReference: $"Sales:{request.SaleId}", After: AuditEvidence.Fields(("movementCount", movementIds.Count), ("collectedText", collected.ToString("0.####", CultureInfo.InvariantCulture)), ("creditText", credit.ToString("0.####", CultureInfo.InvariantCulture)), ("pharmacyFeeCount", accountRows.Count(x => x.PharmacyFee > 0m)), ("customerFeeCount", accountRows.Count(x => x.CustomerFee > 0m)), ("manualDigitalTransfer", parsed.Any(x => x.Allocation.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet)))));
            var feeAllocations = allocations.ToArray(); foreach (var row in accountRows) feeAllocations[row.Index] = row.Allocation;
            await db.SaveChangesAsync(cancellationToken); if (owned is not null) await owned.CommitAsync(cancellationToken); return new SaleSettlementResult(movementIds, receivableId, collected.ToString("0.####", CultureInfo.InvariantCulture), credit.ToString("0.####", CultureInfo.InvariantCulture), change.ToString("0.####", CultureInfo.InvariantCulture), parsed.Any(x => x.Allocation.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet) ? "OPERATOR_ATTESTED" : "NOT_APPLICABLE", FeeAllocations: feeAllocations);
        }
        catch { if (owned is not null) await owned.RollbackAsync(cancellationToken); throw; }
        finally { if (owned is not null) await owned.DisposeAsync(); }
    }

    public async Task<SaleSettlementResult> GetSaleSettlementAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        var movements = await db.AccountMovements.AsNoTracking().Where(x => x.SourceModule == "Sales" && x.SourceDocumentId == saleId.ToString()).OrderBy(x => x.SourceLineId).ToListAsync(cancellationToken); var receivable = await db.CustomerReceivables.AsNoTracking().SingleOrDefaultAsync(x => x.SourceDocumentId == saleId.ToString(), cancellationToken); return BuildResult(movements, receivable);
    }

    public async Task<SaleSettlementResult> PostSaleRefundAsync(SaleRefundRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.refund");
        var amount = ParsePositiveMoney(request.AmountText, "amountText");
        var maximum = ParsePositiveMoney(request.MaximumEligibleAmountText, "maximumEligibleAmountText");
        if (amount > maximum) throw new ApplicationConflictException("قيمة الرد تتجاوز الحد المالي المعتمد من Sales.");
        IDbContextTransaction? owned = null;
        if (db.Database.CurrentTransaction is null) owned = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var key = request.IdempotencyKey.Trim();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
            var existing = await db.AccountMovements.SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
            if (existing is not null)
            {
                await (owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask);
                return new SaleSettlementResult([existing.Id], null, "0", Math.Abs(existing.Amount).ToString("0.####", CultureInfo.InvariantCulture), "0", existing.ExternalReconciliationStatus.ToString().ToUpperInvariant());
            }
            Guid? receivableId = null;
            FinancialAccount? account = null;
            if (request.Method == SaleTenderMethod.Credit)
            {
                if (!request.CustomerId.HasValue) throw new ApplicationBlockedException("عكس الائتمان يحتاج عميلًا مسجلًا.", ["CUSTOMER-CREDIT-REQUIRED"]);
                var existingAdjustment = await db.CustomerReceivableAdjustments.SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
                if (existingAdjustment is not null)
                {
                    await (owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask);
                    return new SaleSettlementResult([], existingAdjustment.CustomerReceivableId, "0", existingAdjustment.AmountText, "0", "NOT_APPLICABLE");
                }
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customer_receivables WHERE customer_id = {request.CustomerId.Value} AND source_document_id = {request.SaleId.ToString()} FOR UPDATE", cancellationToken);
                var receivable = await db.CustomerReceivables.SingleOrDefaultAsync(x => x.CustomerId == request.CustomerId.Value && x.SourceDocumentId == request.SaleId.ToString(), cancellationToken) ?? throw new ApplicationConflictException("لا يوجد مستحق مرتبط بالفاتورة الأصلية.");
                if (amount > receivable.OutstandingAmount) throw new ApplicationConflictException("العميل سدد هذا الائتمان بالفعل أو لا يملك رصيدًا كافيًا لرد الائتمان؛ استخدم سياسة تصحيح معتمدة.");
                receivable.OutstandingAmount -= amount; receivable.OutstandingAmountText = receivable.OutstandingAmount.ToString("0.####", CultureInfo.InvariantCulture); receivable.UpdatedAtUtc = clock.UtcNow;
                db.CustomerReceivableAdjustments.Add(new CustomerReceivableAdjustment { Id = Guid.NewGuid(), CustomerReceivableId = receivable.Id, Amount = amount, AmountText = amount.ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "Sales", SourceDocumentId = request.ReturnId.ToString(), IdempotencyKey = key, CreatedAtUtc = clock.UtcNow });
                receivableId = receivable.Id;
            }
            else account = await ResolveAccountAsync(request.StoreLocationId, ToAccountType(request.Method), request.AccountId, cancellationToken);
            var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account?.Id ?? Guid.Empty, MovementType = FinancialMovementType.SaleRefund, Amount = -amount, AmountText = (-amount).ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "Sales", SourceDocumentId = request.SaleId.ToString(), SourceLineId = request.ReturnId.ToString(), IdempotencyKey = key, ExternalReconciliationStatus = request.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet ? ExternalReconciliationStatus.OperatorAttested : ExternalReconciliationStatus.NotApplicable, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, BusinessDate = calendar.GetBusinessDate(clock.UtcNow), ClassificationCode = "SALE_REFUND", Account = account! };
            if (account is not null) movement.CashierShiftId = await ResolveCashierShiftAsync(account, cancellationToken);
            if (account is not null) db.AccountMovements.Add(movement);
            await db.SaveChangesAsync(cancellationToken);
            if (owned is not null) await owned.CommitAsync(cancellationToken);
            return new SaleSettlementResult(account is null ? [] : [movement.Id], receivableId, "0", amount.ToString("0.####", CultureInfo.InvariantCulture), "0", request.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet ? "OPERATOR_ATTESTED" : "NOT_APPLICABLE");
        }
        catch { if (owned is not null) await owned.RollbackAsync(cancellationToken); throw; }
        finally { if (owned is not null) await owned.DisposeAsync(); }
    }

    public async Task<SaleSettlementResult> CollectCustomerAsync(CustomerCollectionRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.payment.record");
        var amount = ParsePositiveMoney(request.AmountText, "amountText");
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.CustomerId, cancellationToken) ?? throw new ApplicationNotFoundException("العميل غير موجود.");
        if (!customer.IsActive) throw new ApplicationConflictException("العميل غير نشط.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var key = request.IdempotencyKey.Trim();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var existing = await db.AccountMovements.SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.MovementType == FinancialMovementType.CustomerCollection, cancellationToken);
        if (existing is not null)
        {
            var existingAllocations = await db.CustomerCollectionAllocations.AsNoTracking().Where(x => x.AccountMovementId == existing.Id).OrderBy(x => x.CustomerReceivableId).Select(x => new CustomerCollectionAllocationResponse(x.Id, x.AccountMovementId, x.CustomerReceivableId, x.AmountText, x.CreatedAtUtc)).ToListAsync(cancellationToken);
            if (!string.Equals(existing.AmountText, request.AmountText.Trim(), StringComparison.Ordinal) || request.Allocations.Count > 0 && (existingAllocations.Count != request.Allocations.Count || request.Allocations.Any(requested => !existingAllocations.Any(saved => saved.CustomerReceivableId == requested.CustomerReceivableId && saved.AmountText == requested.AmountText.Trim()))))
                throw new ApplicationConflictException("مفتاح التحصيل مستخدم بطلب مختلف.");
            await tx.CommitAsync(cancellationToken);
            return new SaleSettlementResult([existing.Id], existingAllocations.FirstOrDefault()?.CustomerReceivableId, existing.AmountText, "0", "0", existing.ExternalReconciliationStatus.ToString().ToUpperInvariant(), "POSTED", existingAllocations);
        }

        var receivables = await db.CustomerReceivables.AsNoTracking().Where(x => x.CustomerId == request.CustomerId && x.OutstandingAmount > 0).OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        foreach (var receivable in receivables) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customer_receivables WHERE id = {receivable.Id} FOR UPDATE", cancellationToken);
        receivables = await db.CustomerReceivables.Where(x => x.CustomerId == request.CustomerId && x.OutstandingAmount > 0).OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        if (receivables.Count == 0) throw new ApplicationConflictException("لا يوجد رصيد مستحق على العميل.");

        var allocations = new List<(CustomerReceivable Receivable, decimal Amount)>();
        if (request.Allocations.Count == 0)
        {
            if (receivables.Count != 1) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["allocations"] = ["العميل عليه أكثر من فاتورة؛ حدد توزيع التحصيل على الفواتير صراحة."] });
            allocations.Add((receivables[0], amount));
        }
        else
        {
            var seen = new HashSet<Guid>();
            foreach (var requested in request.Allocations)
            {
                if (!seen.Add(requested.CustomerReceivableId)) throw Validation("allocations", "لا يمكن تكرار نفس الفاتورة في توزيع التحصيل.");
                var receivable = receivables.SingleOrDefault(x => x.Id == requested.CustomerReceivableId) ?? throw new ApplicationConflictException("فاتورة التحصيل لا تخص العميل أو لا تملك رصيدًا مستحقًا.");
                var allocated = ParsePositiveMoney(requested.AmountText, "allocations.amountText");
                if (allocated > receivable.OutstandingAmount) throw new ApplicationConflictException("توزيع التحصيل أكبر من الرصيد المستحق في إحدى الفواتير.");
                allocations.Add((receivable, allocated));
            }
            if (allocations.Sum(x => x.Amount) != amount) throw new ApplicationConflictException("مجموع توزيع التحصيل يجب أن يساوي قيمة الدفعة بدقة.");
        }
        if (allocations.Sum(x => x.Amount) != amount || allocations.Any(x => x.Amount > x.Receivable.OutstandingAmount)) throw new ApplicationConflictException("توزيع التحصيل غير صالح.");
        var account = await ResolveAccountAsync(request.StoreLocationId, request.Method, request.AccountId, cancellationToken);
        var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, MovementType = FinancialMovementType.CustomerCollection, Amount = amount, AmountText = amount.ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = "CUSTOMER:" + request.CustomerId, SourceLineId = null, IdempotencyKey = key, OperatorReference = Clean(request.OperatorReference), ExternalReconciliationStatus = request.Method == FinancialAccountType.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, BusinessDate = calendar.GetBusinessDate(clock.UtcNow), ClassificationCode = "CUSTOMER_COLLECTION", Account = account };
        movement.CashierShiftId = await ResolveCashierShiftAsync(account, cancellationToken);
        db.AccountMovements.Add(movement);
        var allocationResponses = new List<CustomerCollectionAllocationResponse>();
        foreach (var allocation in allocations)
        {
            allocation.Receivable.OutstandingAmount -= allocation.Amount; allocation.Receivable.OutstandingAmountText = allocation.Receivable.OutstandingAmount.ToString("0.####", CultureInfo.InvariantCulture); allocation.Receivable.UpdatedAtUtc = clock.UtcNow;
            var row = new CustomerCollectionAllocation { Id = Guid.NewGuid(), AccountMovementId = movement.Id, CustomerReceivableId = allocation.Receivable.Id, Amount = allocation.Amount, AmountText = allocation.Amount.ToString("0.####", CultureInfo.InvariantCulture), CreatedAtUtc = clock.UtcNow };
            db.CustomerCollectionAllocations.Add(row); allocationResponses.Add(new CustomerCollectionAllocationResponse(row.Id, row.AccountMovementId, row.CustomerReceivableId, row.AmountText, row.CreatedAtUtc));
        }
        audit.Record(new AuditEventData("CUSTOMER_COLLECTION_POSTED", "cash-financial", "customer_collection", "SUCCESS", ResourceType: "customer", ResourceId: request.CustomerId.ToString(), After: AuditEvidence.Fields(("amountText", movement.AmountText), ("allocationCount", allocationResponses.Count), ("allocationReceivableIds", allocationResponses.Select(x => x.CustomerReceivableId).ToArray()))));
        await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken);
        return new SaleSettlementResult([movement.Id], allocationResponses.FirstOrDefault()?.CustomerReceivableId, movement.AmountText, "0", "0", movement.ExternalReconciliationStatus.ToString().ToUpperInvariant(), "POSTED", allocationResponses);
    }

    public async Task<CashMovementResult> PostCashMovementAsync(CashMovementRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.movement.record");
        if (request.Operation is CashMovementOperation.OwnerContribution or CashMovementOperation.OwnerWithdrawal)
            Require("cash.owner-capital.manage");
        if (request.Operation is CashMovementOperation.Expense or CashMovementOperation.OtherIncome)
            throw new ApplicationBlockedException("سجل المصروف أو الإيراد من مستند مصنف حتى يظهر التصنيف والمستند مع الحركة المالية.", ["FINANCIAL_DOCUMENT_REQUIRED"]);
        var amount = ParsePositiveMoney(request.AmountText, "amountText");
        var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب الحركة مطلوب.");
        var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح الحركة مطلوب.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var prior = await db.AccountMovements.Where(x => x.IdempotencyKey == key || x.IdempotencyKey.StartsWith(key + ":")).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        if (prior.Count > 0) { var expected = request.Operation == CashMovementOperation.Transfer ? 2 : 1; var wrongAccounts = request.Operation == CashMovementOperation.Transfer ? !request.DestinationAccountId.HasValue || !prior.Select(x => x.AccountId).ToHashSet().SetEquals([request.AccountId, request.DestinationAccountId.Value]) : prior.Any(x => x.AccountId != request.AccountId); var expectedType = request.Operation switch { CashMovementOperation.Deposit => FinancialMovementType.CashDeposit, CashMovementOperation.Withdrawal => FinancialMovementType.CashWithdrawal, CashMovementOperation.OwnerContribution => FinancialMovementType.OwnerContribution, CashMovementOperation.OwnerWithdrawal => FinancialMovementType.OwnerWithdrawal, CashMovementOperation.Expense => FinancialMovementType.Expense, CashMovementOperation.OtherIncome => FinancialMovementType.OtherIncome, _ => FinancialMovementType.InternalTransfer }; var wrongType = prior.Any(x => x.MovementType != expectedType); if (prior.Count != expected || wrongAccounts || wrongType || prior.Any(x => Math.Abs(x.Amount) != amount || x.Reason != reason)) throw new ApplicationConflictException("مفتاح الحركة مستخدم بطلب مختلف."); await tx.CommitAsync(cancellationToken); return new(prior.Select(x => x.Id).ToList(), amount.ToString("0.####", CultureInfo.InvariantCulture), request.Operation.ToString()); }
        var account = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == request.AccountId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId), cancellationToken) ?? throw new ApplicationNotFoundException("الحساب المالي غير موجود أو غير نشط.");
        var now = clock.UtcNow; var group = request.Operation == CashMovementOperation.Transfer ? Guid.NewGuid() : (Guid?)null;
        var ids = new List<Guid>();
        AccountMovement NewMove(FinancialAccount a, decimal signed, FinancialMovementType type, string suffix) => new() { Id = Guid.NewGuid(), AccountId = a.Id, Account = a, MovementType = type, Amount = signed, AmountText = signed.ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = key, IdempotencyKey = key + suffix, Reason = reason, OperatorReference = Clean(request.OperatorReference), TransferGroupId = group, ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = type == FinancialMovementType.InternalTransfer ? "INTERNAL_TRANSFER" : type.ToString().ToUpperInvariant() };
        switch (request.Operation)
        {
            case CashMovementOperation.Transfer:
                if (!request.DestinationAccountId.HasValue || request.DestinationAccountId == account.Id) throw Validation("destinationAccountId", "اختر حسابًا مختلفًا للتحويل.");
                var destination = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == request.DestinationAccountId && x.IsActive, cancellationToken) ?? throw new ApplicationNotFoundException("حساب الوجهة غير موجود أو غير نشط.");
                if (destination.StoreLocationId != account.StoreLocationId || destination.Currency != account.Currency) throw new ApplicationConflictException("التحويل متاح بين حسابات نفس المخزن والعملة فقط.");
                var outMove = NewMove(account, -amount, FinancialMovementType.InternalTransfer, ":out"); var inMove = NewMove(destination, amount, FinancialMovementType.InternalTransfer, ":in"); db.AccountMovements.AddRange(outMove, inMove); ids.AddRange([outMove.Id, inMove.Id]); break;
            case CashMovementOperation.Deposit: Add(account, amount, FinancialMovementType.CashDeposit); break;
            case CashMovementOperation.Withdrawal: Add(account, -amount, FinancialMovementType.CashWithdrawal); break;
            case CashMovementOperation.OwnerContribution: Add(account, amount, FinancialMovementType.OwnerContribution); break;
            case CashMovementOperation.OwnerWithdrawal: Add(account, -amount, FinancialMovementType.OwnerWithdrawal); break;
            case CashMovementOperation.Expense: Add(account, -amount, FinancialMovementType.Expense); break;
            case CashMovementOperation.OtherIncome: Add(account, amount, FinancialMovementType.OtherIncome); break;
            default: throw Validation("operation", "نوع الحركة غير مدعوم.");
        }
        void Add(FinancialAccount a, decimal signed, FinancialMovementType type) { var m = NewMove(a, signed, type, ""); db.AccountMovements.Add(m); ids.Add(m.Id); }
        foreach (var entry in db.ChangeTracker.Entries<AccountMovement>().Where(x => x.State == EntityState.Added && x.Entity.ActorUserId == user.UserId && (x.Entity.IdempotencyKey == key || x.Entity.IdempotencyKey.StartsWith(key + ":"))))
            entry.Entity.CashierShiftId = await ResolveCashierShiftAsync(entry.Entity.Account, cancellationToken);
        audit.Record(new AuditEventData("CASH_MANUAL_MOVEMENT_POSTED", "cash-financial", "cash_movement", "SUCCESS", ResourceType: "financial_account", ResourceId: account.Id.ToString(), Reason: reason, After: AuditEvidence.Fields(("operation", request.Operation.ToString()), ("amountText", request.AmountText), ("movementCount", ids.Count))));
        await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken);
        return new(ids, amount.ToString("0.####", CultureInfo.InvariantCulture), request.Operation.ToString());
    }

    public async Task<SupplierStatementResponse> GetSupplierStatementAsync(Guid supplierId, CancellationToken cancellationToken = default)
    {
        Require("purchases.financial.view");
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken);
        if (supplier is null) throw new ApplicationNotFoundException("المورد غير موجود.");
        var rows = await db.SupplierPayables.AsNoTracking().Where(x => x.SupplierId == supplierId).OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        return new(supplierId, supplier.NameAr, rows.Where(x => x.OutstandingAmount > 0).Sum(x => x.OutstandingAmount).ToString("0.####", CultureInfo.InvariantCulture), rows.Where(x => x.OutstandingAmount < 0).Sum(x => Math.Abs(x.OutstandingAmount)).ToString("0.####", CultureInfo.InvariantCulture), rows.Select(x => new SupplierPayableResponse(x.Id, x.SupplierId, x.SourceDocumentId, null, x.BusinessDate, x.OriginalAmountText, x.OutstandingAmountText, x.CreatedAtUtc)).ToList());
    }

    public async Task<SupplierSettlementResult> PaySupplierAsync(Guid supplierId, SupplierPaymentRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.payment.record"); var amount = ParsePositiveMoney(request.AmountText, "amountText"); var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح الدفعة مطلوب.");
        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken) : null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var prior = await db.AccountMovements.SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.MovementType == FinancialMovementType.SupplierPayment, cancellationToken);
        if (prior is not null) { var saved = await db.SupplierPaymentAllocations.AsNoTracking().Where(x => x.AccountMovementId == prior.Id).Select(x => new SupplierPaymentAllocationResponse(x.SupplierPayableId, x.AmountText, "", null, null)).ToListAsync(cancellationToken); if (tx is not null) await tx.CommitAsync(cancellationToken); return new(prior.Id, prior.AmountText, "POSTED", saved); }
        var payableRows = await db.SupplierPayables.Where(x => x.SupplierId == supplierId && x.OutstandingAmount > 0).OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        foreach (var payable in payableRows) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM supplier_payables WHERE id = {payable.Id} FOR UPDATE", cancellationToken);
        payableRows = await db.SupplierPayables.Where(x => x.SupplierId == supplierId && x.OutstandingAmount > 0).OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        var allocations = new List<(SupplierPayable Row, decimal Amount)>();
        if (request.Allocations is { Count: > 0 }) foreach (var a in request.Allocations) { var row = payableRows.SingleOrDefault(x => x.Id == a.SupplierPayableId) ?? throw new ApplicationConflictException("الفاتورة لا تخص المورد أو لا يوجد عليها رصيد."); var paid = ParsePositiveMoney(a.AmountText, "allocations.amountText"); if (paid > row.OutstandingAmount) throw new ApplicationConflictException("قيمة الدفعة تتجاوز رصيد الفاتورة."); allocations.Add((row, paid)); }
        else { var remaining = amount; foreach (var row in payableRows) { var take = Math.Min(remaining, row.OutstandingAmount); if (take > 0) allocations.Add((row, take)); remaining -= take; if (remaining == 0) break; } }
        if (allocations.Sum(x => x.Amount) != amount) throw new ApplicationConflictException("لا يوجد رصيد مورد كافٍ لتوزيع الدفعة بالكامل.");
        var account = await ResolveAccountAsync(request.StoreLocationId, request.Method, request.AccountId, cancellationToken);
        var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = FinancialMovementType.SupplierPayment, Amount = -amount, AmountText = (-amount).ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = "SUPPLIER:" + supplierId, IdempotencyKey = key, OperatorReference = Clean(request.OperatorReference), ExternalReconciliationStatus = request.Method == FinancialAccountType.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, BusinessDate = calendar.GetBusinessDate(clock.UtcNow), ClassificationCode = "SUPPLIER_PAYMENT" };
        movement.CashierShiftId = await ResolveCashierShiftAsync(account, cancellationToken);
        db.AccountMovements.Add(movement); var result = new List<SupplierPaymentAllocationResponse>(); foreach (var (row, paid) in allocations) { row.OutstandingAmount -= paid; row.OutstandingAmountText = row.OutstandingAmount.ToString("0.####", CultureInfo.InvariantCulture); row.UpdatedAtUtc = clock.UtcNow; db.SupplierPaymentAllocations.Add(new SupplierPaymentAllocation { Id = Guid.NewGuid(), AccountMovementId = movement.Id, SupplierPayableId = row.Id, Amount = paid, AmountText = paid.ToString("0.####", CultureInfo.InvariantCulture), CreatedAtUtc = clock.UtcNow }); result.Add(new(row.Id, paid.ToString("0.####", CultureInfo.InvariantCulture), row.SourceDocumentId, null, row.BusinessDate)); }
        audit.Record(new AuditEventData("SUPPLIER_PAYMENT_POSTED", "cash-financial", "supplier_payment", "SUCCESS", ResourceType: "supplier", ResourceId: supplierId.ToString(), After: AuditEvidence.Fields(("amountText", amount.ToString("0.####", CultureInfo.InvariantCulture)), ("allocationCount", result.Count)))); await db.SaveChangesAsync(cancellationToken); if (tx is not null) await tx.CommitAsync(cancellationToken); return new(movement.Id, amount.ToString("0.####", CultureInfo.InvariantCulture), "POSTED", result);
    }

    public async Task<SupplierSettlementResult> ReverseSupplierPaymentAsync(Guid movementId, ReverseSupplierPaymentRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.adjustment.approve");
        var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب عكس دفعة المورد مطلوب.");
        var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح العكس مطلوب.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var original = await db.AccountMovements.SingleOrDefaultAsync(x => x.Id == movementId && x.MovementType == FinancialMovementType.SupplierPayment, cancellationToken)
            ?? throw new ApplicationNotFoundException("دفعة المورد غير موجودة.");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM account_movements WHERE id = {original.Id} FOR UPDATE", cancellationToken);
        var repeated = await db.AccountMovements.SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.ReversesMovementId == original.Id, cancellationToken);
        if (repeated is not null) { await tx.CommitAsync(cancellationToken); return new(repeated.Id, repeated.AmountText, "REVERSED", []); }
        if (await db.AccountMovements.AnyAsync(x => x.IdempotencyKey == key, cancellationToken)) throw new ApplicationConflictException("مفتاح العكس مستخدم لحركة مالية أخرى.");
        if (await db.AccountMovements.AnyAsync(x => x.ReversesMovementId == original.Id, cancellationToken)) throw new ApplicationConflictException("تم عكس دفعة المورد بالفعل.");
        var allocations = await db.SupplierPaymentAllocations.Where(x => x.AccountMovementId == original.Id).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        if (allocations.Count == 0) throw new ApplicationConflictException("لا يوجد توزيع محفوظ للدفعة؛ لا يمكن عكسها بأمان.");
        foreach (var id in allocations.Select(x => x.SupplierPayableId).Distinct().Order())
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM supplier_payables WHERE id = {id} FOR UPDATE", cancellationToken);
        var payables = await db.SupplierPayables.Where(x => allocations.Select(a => a.SupplierPayableId).Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var now = clock.UtcNow;
        foreach (var allocation in allocations)
        {
            if (!payables.TryGetValue(allocation.SupplierPayableId, out var payable)) throw new ApplicationConflictException("مستند المورد المرتبط بالدفعة غير موجود.");
            payable.OutstandingAmount += allocation.Amount;
            payable.OutstandingAmountText = payable.OutstandingAmount.ToString("0.####", CultureInfo.InvariantCulture);
            payable.UpdatedAtUtc = now;
        }
        var reversal = new AccountMovement { Id = Guid.NewGuid(), AccountId = original.AccountId, MovementType = FinancialMovementType.Reversal,
            Amount = -original.Amount, AmountText = (-original.Amount).ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial",
            SourceDocumentId = original.Id.ToString(), IdempotencyKey = key, ReversesMovementId = original.Id, Reason = reason,
            ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = now,
            BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = "REVERSAL" };
        reversal.CashierShiftId = await ResolveCashierShiftAsync(await db.FinancialAccounts.SingleAsync(x => x.Id == original.AccountId, cancellationToken), cancellationToken);
        db.AccountMovements.Add(reversal);
        audit.Record(new AuditEventData("SUPPLIER_PAYMENT_REVERSED", "cash-financial", "supplier_payment_reverse", "SUCCESS", ResourceType: "account_movement", ResourceId: original.Id.ToString(), Reason: reason,
            After: AuditEvidence.Fields(("reversalMovementId", reversal.Id), ("restoredAllocationCount", allocations.Count))));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new(reversal.Id, reversal.AmountText, "REVERSED", allocations.Select(x => new SupplierPaymentAllocationResponse(x.SupplierPayableId, x.AmountText, payables[x.SupplierPayableId].SourceDocumentId, null, payables[x.SupplierPayableId].BusinessDate)).ToList());
    }

    public async Task<IReadOnlyList<FinancialOpeningBalanceResponse>> QueryOpeningBalancesAsync(FinancialOpeningBalanceStatus? status, CancellationToken cancellationToken = default)
    { Require("cash.balances.view"); var rows = await db.FinancialOpeningBalances.AsNoTracking().Where(x => !status.HasValue || x.Status == status).OrderByDescending(x => x.CreatedAtUtc).Take(300).ToListAsync(cancellationToken); return rows.Select(MapOpening).ToList(); }

    public async Task<FinancialOpeningBalanceResponse> CreateOpeningBalanceAsync(CreateFinancialOpeningBalanceRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.adjustment.approve"); if (!Enum.IsDefined(request.TargetType)) throw Validation("targetType", "نوع الرصيد غير مدعوم."); var amount = ParseNonNegativeMoney(request.AmountText, "amountText"); var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب الرصيد مطلوب."); var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح المراجعة مطلوب.");
        var exists = request.TargetType switch { FinancialOpeningBalanceTargetType.CashAccount => await db.FinancialAccounts.AnyAsync(x => x.Id == request.TargetId, cancellationToken), FinancialOpeningBalanceTargetType.Customer => await db.Customers.AnyAsync(x => x.Id == request.TargetId, cancellationToken), FinancialOpeningBalanceTargetType.Supplier => await db.Suppliers.AnyAsync(x => x.Id == request.TargetId, cancellationToken), _ => false }; if (!exists) throw new ApplicationNotFoundException("الحساب أو الطرف غير موجود.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"opening:{request.TargetType}:{request.TargetId}"}, 0))", cancellationToken);
        var repeated = await db.FinancialOpeningBalances.SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken); if (repeated is not null) { if (repeated.TargetId != request.TargetId || repeated.TargetType != request.TargetType || repeated.Amount != amount || repeated.EffectiveDate != request.EffectiveDate || repeated.Reason != reason) throw new ApplicationConflictException("مفتاح طلب الرصيد مستخدم ببيانات مختلفة."); await tx.CommitAsync(cancellationToken); return MapOpening(repeated); }
        var hasActivity = request.TargetType switch { FinancialOpeningBalanceTargetType.CashAccount => await db.AccountMovements.AnyAsync(x => x.AccountId == request.TargetId, cancellationToken), FinancialOpeningBalanceTargetType.Customer => await db.CustomerReceivables.AnyAsync(x => x.CustomerId == request.TargetId, cancellationToken), FinancialOpeningBalanceTargetType.Supplier => await db.SupplierPayables.AnyAsync(x => x.SupplierId == request.TargetId, cancellationToken), _ => true }; if (hasActivity) throw new ApplicationConflictException("לلطرف حركات تشغيلية بالفعل؛ لا يمكن إضافة رصيد افتتاحي فوقها. استخدم التسوية من الحركات الحالية.");
        var evidenceIds = request.SourceEvidenceIds ?? [];
        if (evidenceIds.Count > 0) { var evidence = await db.LegacyFinancialEvidence.Where(x => evidenceIds.Contains(x.Id)).ToListAsync(cancellationToken); if (evidence.Count != evidenceIds.Distinct().Count() || evidence.Count != evidenceIds.Count) throw new ApplicationConflictException("بعض مراجع الدليل المالي غير موجودة أو مكررة."); if (request.TargetType == FinancialOpeningBalanceTargetType.Customer && evidence.Any(x => x.CustomerId != request.TargetId)) throw new ApplicationConflictException("مرجع الدليل لا يخص العميل المختار."); if (request.TargetType == FinancialOpeningBalanceTargetType.Supplier && evidence.Any(x => x.SupplierId != request.TargetId)) throw new ApplicationConflictException("مرجع الدليل لا يخص المورد المختار."); }
        var row = new FinancialOpeningBalance { Id = Guid.NewGuid(), TargetType = request.TargetType, TargetId = request.TargetId, Amount = amount, AmountText = amount.ToString("0.####", CultureInfo.InvariantCulture), EffectiveDate = request.EffectiveDate, Reason = reason, SourceEvidenceIdsJson = System.Text.Json.JsonSerializer.Serialize(evidenceIds), Status = FinancialOpeningBalanceStatus.PendingApproval, IdempotencyKey = key, CreatedByUserId = user.UserId ?? throw new ApplicationForbiddenException(), CreatedAtUtc = clock.UtcNow }; db.FinancialOpeningBalances.Add(row); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return MapOpening(row);
    }

    public async Task<FinancialOpeningBalanceResponse> ReviewOpeningBalanceAsync(Guid id, ReviewFinancialOpeningBalanceRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.adjustment.approve"); var row = await db.FinancialOpeningBalances.SingleOrDefaultAsync(x => x.Id == id, cancellationToken) ?? throw new ApplicationNotFoundException("طلب الرصيد الافتتاحي غير موجود."); if (row.Status != FinancialOpeningBalanceStatus.PendingApproval) throw new ApplicationConflictException("تمت مراجعة هذا الرصيد مسبقًا."); var decision = request.Decision.Trim().ToLowerInvariant();
        if (decision == "approve") { if (row.CreatedByUserId == user.UserId) throw new ApplicationForbiddenException("يلزم اعتماد الرصيد بواسطة مستخدم آخر."); await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken); var hasActivity = row.TargetType switch { FinancialOpeningBalanceTargetType.CashAccount => await db.AccountMovements.AnyAsync(x => x.AccountId == row.TargetId, cancellationToken), FinancialOpeningBalanceTargetType.Customer => await db.CustomerReceivables.AnyAsync(x => x.CustomerId == row.TargetId, cancellationToken), FinancialOpeningBalanceTargetType.Supplier => await db.SupplierPayables.AnyAsync(x => x.SupplierId == row.TargetId, cancellationToken), _ => true }; if (hasActivity) throw new ApplicationConflictException("ظهرت حركات تشغيلية بعد تسجيل الطلب؛ لا يمكن اعتماد رصيد افتتاحي فوقها."); row.Status = FinancialOpeningBalanceStatus.Approved; row.ApprovedByUserId = user.UserId; row.ApprovedAtUtc = clock.UtcNow; row.ReviewNote = Clean(request.ReviewNote); if (row.Amount > 0) { if (row.TargetType == FinancialOpeningBalanceTargetType.CashAccount) { var account = await db.FinancialAccounts.SingleAsync(x => x.Id == row.TargetId, cancellationToken); var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = FinancialMovementType.OpeningBalance, Amount = row.Amount, AmountText = row.AmountText, SourceModule = "CashFinancial", SourceDocumentId = "OPENING:" + row.Id, IdempotencyKey = "opening:" + row.Id, Reason = row.Reason, ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = clock.UtcNow, BusinessDate = row.EffectiveDate, ClassificationCode = "OPENING_BALANCE" }; db.AccountMovements.Add(movement); row.PostedMovementId = movement.Id; } else if (row.TargetType == FinancialOpeningBalanceTargetType.Customer) { var r = new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = row.TargetId, SourceDocumentId = "OPENING:" + row.Id, OriginalAmount = row.Amount, OutstandingAmount = row.Amount, OriginalAmountText = row.AmountText, OutstandingAmountText = row.AmountText, IdempotencyKey = "opening:" + row.Id, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow }; db.CustomerReceivables.Add(r); } else { var p = new SupplierPayable { Id = Guid.NewGuid(), SupplierId = row.TargetId, SourceDocumentId = "OPENING:" + row.Id, OriginalAmount = row.Amount, OutstandingAmount = row.Amount, OriginalAmountText = row.AmountText, OutstandingAmountText = row.AmountText, IdempotencyKey = "opening:" + row.Id, BusinessDate = row.EffectiveDate, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow }; db.SupplierPayables.Add(p); } } audit.Record(new AuditEventData("FINANCIAL_OPENING_BALANCE_APPROVED", "cash-financial", "opening_balance_approve", "SUCCESS", ResourceType: "financial_opening_balance", ResourceId: row.Id.ToString(), Reason: row.Reason, After: AuditEvidence.Fields(("targetType", row.TargetType.ToString()), ("targetId", row.TargetId), ("amountText", row.AmountText), ("effectiveDate", row.EffectiveDate)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); }
        else if (decision == "reject") { row.Status = FinancialOpeningBalanceStatus.Rejected; row.ReviewNote = Clean(request.ReviewNote) ?? throw Validation("reviewNote", "سبب الرفض مطلوب."); await db.SaveChangesAsync(cancellationToken); } else throw Validation("decision", "الاختيار approve أو reject فقط."); return MapOpening(row);
    }

    public async Task<CashBalanceReconciliationResponse> ReconcileCashAsync(CashBalanceReconciliationRequest request, CancellationToken cancellationToken = default)
    { Require("cash.reconcile"); await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancellationToken); var counted = ParseNonNegativeMoney(request.CountedBalanceText, "countedBalanceText"); var account = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == request.AccountId && x.Type == FinancialAccountType.CashDrawer, cancellationToken) ?? throw new ApplicationNotFoundException("درج النقدية غير موجود."); var book = await db.AccountMovements.Where(x => x.AccountId == account.Id).SumAsync(x => x.Amount, cancellationToken); var row = new CashBalanceReconciliation { Id = Guid.NewGuid(), AccountId = account.Id, BusinessDate = request.BusinessDate, BookBalance = book, BookBalanceText = book.ToString("0.####", CultureInfo.InvariantCulture), CountedBalance = counted, CountedBalanceText = counted.ToString("0.####", CultureInfo.InvariantCulture), Variance = counted - book, VarianceText = (counted-book).ToString("0.####", CultureInfo.InvariantCulture), Reason = Clean(request.Reason) ?? throw Validation("reason", "سبب المطابقة مطلوب."), ActorUserId = user.UserId ?? throw new ApplicationForbiddenException(), CreatedAtUtc = clock.UtcNow }; audit.Record(new AuditEventData("CASH_BALANCE_RECONCILED", "cash-financial", "cash_reconcile", "SUCCESS", ResourceType: "financial_account", ResourceId: account.Id.ToString(), Reason: row.Reason, After: AuditEvidence.Fields(("businessDate", row.BusinessDate), ("bookBalanceText", row.BookBalanceText), ("countedBalanceText", row.CountedBalanceText), ("varianceText", row.VarianceText)))); db.CashBalanceReconciliations.Add(row); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return new(row.Id,row.AccountId,row.BusinessDate,row.BookBalanceText,row.CountedBalanceText,row.VarianceText,"RecordedForReview",row.Reason,row.ActorUserId,row.CreatedAtUtc); }

    public async Task<IReadOnlyList<CashBalanceReconciliationResponse>> QueryReconciliationsAsync(Guid? accountId, CancellationToken cancellationToken = default)
    { Require("cash.reconcile"); var query = db.CashBalanceReconciliations.AsNoTracking(); if (accountId.HasValue) query = query.Where(x => x.AccountId == accountId.Value); return await query.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.CreatedAtUtc).Take(100).Select(x => new CashBalanceReconciliationResponse(x.Id,x.AccountId,x.BusinessDate,x.BookBalanceText,x.CountedBalanceText,x.VarianceText,"RecordedForReview",x.Reason,x.ActorUserId,x.CreatedAtUtc)).ToListAsync(cancellationToken); }

    public async Task PostReceivedPurchasePayableAsync(Guid purchaseId, Guid supplierId, DateOnly businessDate, decimal amount, CancellationToken cancellationToken = default)
    {
        if (amount <= 0 || amount != decimal.Round(amount, 4, MidpointRounding.ToZero)) throw new ApplicationConflictException("إجمالي الشراء لا يمكن تمثيله بدقة حسابية معتمدة من غير تقريب.");
        var source = purchaseId.ToString(); if (await db.SupplierPayables.AnyAsync(x => x.SourceDocumentId == source, cancellationToken)) return;
        var value = amount.ToString("0.####", CultureInfo.InvariantCulture); db.SupplierPayables.Add(new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplierId, SourceDocumentId = source, OriginalAmount = amount, OutstandingAmount = amount, OriginalAmountText = value, OutstandingAmountText = value, IdempotencyKey = "purchase:" + source, BusinessDate = businessDate, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow }); await db.SaveChangesAsync(cancellationToken);
    }

    public async Task PostPurchaseReturnCreditAsync(Guid purchaseId, Guid supplierId, Guid returnId, DateOnly businessDate, decimal amount, CancellationToken cancellationToken = default)
    {
        if (amount <= 0 || amount != decimal.Round(amount, 4, MidpointRounding.ToZero)) throw new ApplicationConflictException("قيمة المرتجع لا يمكن تمثيلها بدقة حسابية معتمدة من غير تقريب.");
        var key = "purchase-return:" + returnId; if (await db.SupplierPayableAdjustments.AnyAsync(x => x.IdempotencyKey == key, cancellationToken)) return;
        var payable = await db.SupplierPayables.SingleOrDefaultAsync(x => x.SupplierId == supplierId && x.SourceDocumentId == purchaseId.ToString(), cancellationToken) ?? throw new ApplicationConflictException("لا يوجد رصيد فاتورة مورد مرحّل لربط المرتجع به.");
        var value = amount.ToString("0.####", CultureInfo.InvariantCulture); db.SupplierPayableAdjustments.Add(new SupplierPayableAdjustment { Id = Guid.NewGuid(), SupplierPayableId = payable.Id, SourceDocumentId = returnId.ToString(), Amount = amount, AmountText = value, IdempotencyKey = key, Reason = "مرتجع مشتريات", CreatedAtUtc = clock.UtcNow }); payable.OutstandingAmount -= amount; payable.OutstandingAmountText = payable.OutstandingAmount.ToString("0.####", CultureInfo.InvariantCulture); payable.UpdatedAtUtc = clock.UtcNow; await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CashMovementResult> ReverseCashMovementAsync(Guid movementId, ReverseCashMovementRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.adjustment.approve"); var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب العكس مطلوب."); var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح العكس مطلوب.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var repeated = await db.AccountMovements.Where(x => x.IdempotencyKey.StartsWith(key + ":reverse:")).OrderBy(x => x.Id).ToListAsync(cancellationToken); if (repeated.Count > 0) { await tx.CommitAsync(cancellationToken); return new(repeated.Select(x => x.Id).ToList(), repeated.Sum(x => Math.Abs(x.Amount)).ToString("0.####", CultureInfo.InvariantCulture), "Reversal"); }
        var original = await db.AccountMovements.SingleOrDefaultAsync(x => x.Id == movementId, cancellationToken) ?? throw new ApplicationNotFoundException("الحركة المالية غير موجودة.");
        if (original.MovementType is not (FinancialMovementType.CashDeposit or FinancialMovementType.CashWithdrawal or FinancialMovementType.Expense or FinancialMovementType.OtherIncome or FinancialMovementType.InternalTransfer)) throw new ApplicationConflictException("يجب عكس البيع أو الشراء من شاشة المستند الأصلي.");
        var targets = original.TransferGroupId.HasValue ? await db.AccountMovements.Where(x => x.TransferGroupId == original.TransferGroupId).OrderBy(x => x.Id).ToListAsync(cancellationToken) : [original];
        if (targets.Count == 0 || targets.Any(x => x.MovementType != FinancialMovementType.InternalTransfer && x.Id != original.Id)) throw new ApplicationConflictException("مجموعة التحويل غير مكتملة.");
        foreach (var item in targets) { await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM account_movements WHERE id = {item.Id} FOR UPDATE", cancellationToken); if (await db.AccountMovements.AnyAsync(x => x.ReversesMovementId == item.Id, cancellationToken)) throw new ApplicationConflictException("تم عكس الحركة مسبقًا."); }
        var now = clock.UtcNow; var reversed = new List<AccountMovement>(); var index = 0;
        foreach (var item in targets) { var account = await db.FinancialAccounts.SingleAsync(x => x.Id == item.AccountId, cancellationToken); var move = new AccountMovement { Id = Guid.NewGuid(), AccountId = item.AccountId, MovementType = FinancialMovementType.Reversal, Amount = -item.Amount, AmountText = (-item.Amount).ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = item.Id.ToString(), IdempotencyKey = key + ":reverse:" + index++, ReversesMovementId = item.Id, TransferGroupId = item.TransferGroupId, Reason = reason, ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = "REVERSAL", CashierShiftId = await ResolveCashierShiftAsync(account, cancellationToken) }; db.AccountMovements.Add(move); reversed.Add(move); }
        audit.Record(new AuditEventData("CASH_MOVEMENT_REVERSED", "cash-financial", "cash_movement_reverse", "SUCCESS", ResourceType: "account_movement", ResourceId: movementId.ToString(), Reason: reason, After: AuditEvidence.Fields(("reversalCount", reversed.Count)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return new(reversed.Select(x => x.Id).ToList(), reversed.Sum(x => Math.Abs(x.Amount)).ToString("0.####", CultureInfo.InvariantCulture), "Reversal");
    }

    public async Task<SupplierSettlementResult> RefundSupplierAsync(Guid supplierId, SupplierRefundRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.refund"); var amount = ParsePositiveMoney(request.AmountText, "amountText"); var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح الرد مطلوب."); await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var prior = await db.AccountMovements.SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.MovementType == FinancialMovementType.SupplierRefund, cancellationToken); if (prior is not null) { await tx.CommitAsync(cancellationToken); return new(prior.Id, Math.Abs(prior.Amount).ToString("0.####", CultureInfo.InvariantCulture), "POSTED", []); }
        var credits = await db.SupplierPayables.Where(x => x.SupplierId == supplierId && x.OutstandingAmount < 0).OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken); foreach (var row in credits) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM supplier_payables WHERE id = {row.Id} FOR UPDATE", cancellationToken); credits = await db.SupplierPayables.Where(x => x.SupplierId == supplierId && x.OutstandingAmount < 0).OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        var allocations = new List<(SupplierPayable Row, decimal Amount)>(); if (request.Allocations is { Count: > 0 }) foreach (var requested in request.Allocations) { var row = credits.SingleOrDefault(x => x.Id == requested.SupplierPayableId) ?? throw new ApplicationConflictException("المستند لا يحتوي رصيد رد مستحق للمورد."); var part = ParsePositiveMoney(requested.AmountText, "allocations.amountText"); if (part > -row.OutstandingAmount) throw new ApplicationConflictException("قيمة الرد تتجاوز رصيد المورد الدائن."); allocations.Add((row, part)); } else { var left = amount; foreach (var row in credits) { var part = Math.Min(left, -row.OutstandingAmount); if (part > 0) allocations.Add((row, part)); left -= part; if (left == 0) break; } }
        if (allocations.Sum(x => x.Amount) != amount) throw new ApplicationConflictException("رصيد الرد المتاح لا يكفي للمبلغ المطلوب."); var account = await ResolveAccountAsync(request.StoreLocationId, request.Method, request.AccountId, cancellationToken); var now = clock.UtcNow; var move = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = FinancialMovementType.SupplierRefund, Amount = amount, AmountText = amount.ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = "SUPPLIER:" + supplierId, IdempotencyKey = key, OperatorReference = Clean(request.OperatorReference), ExternalReconciliationStatus = request.Method == FinancialAccountType.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = "SUPPLIER_REFUND", CashierShiftId = await ResolveCashierShiftAsync(account, cancellationToken) }; db.AccountMovements.Add(move); var result = new List<SupplierPaymentAllocationResponse>(); foreach (var (row, part) in allocations) { row.OutstandingAmount += part; row.OutstandingAmountText = row.OutstandingAmount.ToString("0.####", CultureInfo.InvariantCulture); row.UpdatedAtUtc = now; db.SupplierPaymentAllocations.Add(new SupplierPaymentAllocation { Id = Guid.NewGuid(), AccountMovementId = move.Id, SupplierPayableId = row.Id, Amount = part, AmountText = part.ToString("0.####", CultureInfo.InvariantCulture), CreatedAtUtc = now }); result.Add(new(row.Id, part.ToString("0.####", CultureInfo.InvariantCulture), row.SourceDocumentId, null, row.BusinessDate)); } audit.Record(new AuditEventData("SUPPLIER_REFUND_POSTED", "cash-financial", "supplier_refund", "SUCCESS", ResourceType: "supplier", ResourceId: supplierId.ToString(), After: AuditEvidence.Fields(("amountText", amount.ToString("0.####", CultureInfo.InvariantCulture)), ("allocationCount", result.Count)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return new(move.Id, amount.ToString("0.####", CultureInfo.InvariantCulture), "POSTED", result);
    }

    private async Task<Dictionary<Guid, string>> ActorNamesAsync(IReadOnlyCollection<AccountMovement> rows, CancellationToken ct)
    {
        var ids = rows.Select(x => x.ActorUserId).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
        return ids.Length == 0 ? [] : await db.UserAccounts.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
    }

    private AccountMovementResponse MapMovement(AccountMovement x, string? actorName = null) => new(x.Id, x.AccountId, x.MovementType, x.AmountText, x.SourceModule, x.SourceDocumentId, x.SourceLineId, x.ExternalReconciliationStatus, x.CreatedAtUtc, x.Reason, x.ReversesMovementId, x.TransferGroupId, x.BusinessDate ?? calendar.GetBusinessDate(x.CreatedAtUtc), x.ClassificationCode, actorName);
    private static string Format(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    private async Task<Guid?> ResolveCashierShiftAsync(FinancialAccount account, CancellationToken ct)
    {
        if (account.Type != FinancialAccountType.CashDrawer) return null;
        var active = await db.CashierShifts.Where(x => x.AccountId == account.Id && x.CashierUserId == user.UserId && x.Status == CashierShiftStatus.Open).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (active is null && account.RequireCashierShift) throw new ApplicationBlockedException("يلزم فتح وردية على درج النقدية قبل تسجيل الحركة.", ["CASHIER-SHIFT-REQUIRED"]);
        return active;
    }
    private static FinancialOpeningBalanceResponse MapOpening(FinancialOpeningBalance x) => new(x.Id,x.TargetType,x.TargetId,x.AmountText,x.EffectiveDate,x.Reason,System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Guid>>(x.SourceEvidenceIdsJson) ?? [],x.Status,x.CreatedByUserId,x.ApprovedByUserId,x.CreatedAtUtc,x.ApprovedAtUtc,x.ReviewNote);

    private async Task<FinancialAccount> ResolveAccountAsync(Guid storeId, FinancialAccountType type, Guid? accountId, CancellationToken cancellationToken, bool allowStoreFromAccount = false)
    {
        IQueryable<FinancialAccount> query = db.FinancialAccounts.Where(x => x.StoreLocationId == storeId); if (accountId.HasValue) query = query.Where(x => x.Id == accountId.Value); query = query.Where(x => x.Type == type && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId)); var accounts = await query.OrderBy(x => x.Name).ToListAsync(cancellationToken); if (accounts.Count == 0) throw new ApplicationBlockedException("لا يوجد حساب مالي نشط ومصرح به لطريقة الدفع المختارة.", ["CASH-ACCOUNT-MISSING"]); if (accountId is null) { var defaults = accounts.Where(x => x.IsDefault).ToList(); if (defaults.Count != 1) throw new ApplicationBlockedException("لا يوجد حساب افتراضي وحيد لطريقة الدفع في هذا المخزن.", ["CASH-DEFAULT-AMBIGUOUS"]); return defaults[0]; } var result = accounts.SingleOrDefault(); return result ?? throw new ApplicationForbiddenException("الحساب المالي المختار غير مصرح به لهذا المستخدم.");
    }

    private static FinancialAccountType ToAccountType(SaleTenderMethod method) => method switch { SaleTenderMethod.CashDrawer => FinancialAccountType.CashDrawer, SaleTenderMethod.InstaPay => FinancialAccountType.InstaPay, SaleTenderMethod.Wallet => FinancialAccountType.Wallet, _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["allocations"] = ["طريقة الائتمان لا تحتاج حساب تحصيل."] }) };
    private static SaleSettlementResult BuildResult(IReadOnlyList<AccountMovement> movements, CustomerReceivable? receivable) => new(movements.Select(x => x.Id).ToList(), receivable?.Id, movements.Where(x => x.ExternalReconciliationStatus == ExternalReconciliationStatus.NotApplicable).Sum(x => x.Amount).ToString("0.####", CultureInfo.InvariantCulture), receivable?.OriginalAmountText ?? "0", "0", movements.Any(x => x.ExternalReconciliationStatus == ExternalReconciliationStatus.OperatorAttested) ? "OPERATOR_ATTESTED" : "NOT_APPLICABLE", receivable is not null || movements.Count > 0 ? "POSTED" : "PENDING");
    private static FinancialAccountResponse Map(FinancialAccount x, decimal balance, uint token) => new(x.Id, x.StoreLocationId, x.Type, x.Name, x.ExternalReferenceMasked, x.Currency, x.IsActive, x.IsDefault, x.AssignedUserId, balance.ToString("0.####", CultureInfo.InvariantCulture), x.UpdatedAtUtc, token, x.RequireCashierShift, x.PaymentFeeMode, Format(x.PaymentFeeValue), x.PaymentFeeMinimum.HasValue ? Format(x.PaymentFeeMinimum.Value) : null, x.PaymentFeeMaximum.HasValue ? Format(x.PaymentFeeMaximum.Value) : null, x.PaymentFeeBearer, x.AllowCustomerFee);
    private (decimal Total, decimal Customer, decimal Pharmacy, string Policy) CalculatePaymentFee(FinancialAccount account, decimal amount, SaleSettlementAllocation allocation, int index)
    {
        decimal fee;
        if (allocation.FeeOverrideText is not null)
        {
            Require("cash.payment-fee.override");
            if (Clean(allocation.FeeOverrideReason) is null) throw Validation($"allocations[{index}].feeOverrideReason", "سبب تجاوز الرسوم مطلوب.");
            fee = ParseNonNegativeMoney(allocation.FeeOverrideText, $"allocations[{index}].feeOverrideText");
        }
        else
        {
            fee = account.PaymentFeeMode switch
            {
                PaymentFeeMode.None => 0m,
                PaymentFeeMode.Fixed => account.PaymentFeeValue,
                PaymentFeeMode.Percentage => decimal.Round(amount * account.PaymentFeeValue / 100m, 4, MidpointRounding.AwayFromZero),
                _ => throw new ApplicationDataIntegrityException("سياسة رسوم الحساب غير معروفة.")
            };
            if (fee > 0m && account.PaymentFeeMinimum.HasValue) fee = Math.Max(fee, account.PaymentFeeMinimum.Value);
            if (account.PaymentFeeMaximum.HasValue) fee = Math.Min(fee, account.PaymentFeeMaximum.Value);
        }
        if (fee == 0m) return (0m, 0m, 0m, allocation.FeeOverrideText is null ? "None" : "Override:Zero");
        if (account.PaymentFeeBearer == PaymentFeeBearer.Customer)
        {
            if (!account.AllowCustomerFee) throw new ApplicationBlockedException("الحساب غير مفعّل لتحميل رسوم الدفع على العميل.", ["CUSTOMER_FEE_DISABLED"]);
            if (!allocation.AcceptCustomerFee) throw new ApplicationConflictException("رسوم الدفع على العميل تحتاج موافقة واضحة قبل تسجيل البيع.");
            return (fee, fee, 0m, $"{account.PaymentFeeMode}:{Format(account.PaymentFeeValue)}:Customer");
        }
        return (fee, 0m, fee, $"{account.PaymentFeeMode}:{Format(account.PaymentFeeValue)}:Pharmacy");
    }
    private static (PaymentFeeMode Mode, decimal Value, decimal? Minimum, decimal? Maximum, PaymentFeeBearer Bearer, bool AllowCustomerFee) ParseAccountFee(PaymentFeeMode mode, string? valueText, string? minimumText, string? maximumText, PaymentFeeBearer bearer, bool allowCustomerFee)
    {
        var value = ParseNonNegativeMoney(valueText ?? "0", "paymentFeeValueText");
        decimal? minimum = string.IsNullOrWhiteSpace(minimumText) ? null : ParseNonNegativeMoney(minimumText, "paymentFeeMinimumText");
        decimal? maximum = string.IsNullOrWhiteSpace(maximumText) ? null : ParseNonNegativeMoney(maximumText, "paymentFeeMaximumText");
        if (mode == PaymentFeeMode.None && (value != 0m || minimum.HasValue || maximum.HasValue)) throw Validation("paymentFeeMode", "امسح قيمة الرسوم والحدود عند اختيار بدون رسوم.");
        if (mode == PaymentFeeMode.Percentage && value > 100m) throw Validation("paymentFeeValueText", "نسبة الرسوم لا يمكن أن تزيد عن 100%.");
        if (minimum.HasValue && maximum.HasValue && minimum.Value > maximum.Value) throw Validation("paymentFeeMinimumText", "الحد الأدنى للرسوم يجب ألا يزيد عن الحد الأقصى.");
        if (allowCustomerFee && bearer != PaymentFeeBearer.Customer) throw Validation("allowCustomerFee", "تفعيل رسوم على العميل يتطلب اختيار العميل كجهة تحمل الرسوم.");
        if (mode != PaymentFeeMode.None && value <= 0m) throw Validation("paymentFeeValueText", "قيمة الرسوم يجب أن تكون أكبر من صفر.");
        return (mode, value, minimum, maximum, bearer, allowCustomerFee);
    }
    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    private static bool TryMoney(string? value, out decimal result) { result = 0m; return decimal.TryParse(value?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result) && result >= 0m && decimal.GetBits(result)[3] >> 16 <= 4; }
    private static decimal ParsePositiveMoney(string? text, string field) { if (!TryMoney(text, out var result) || result <= 0m) throw Validation(field, "المبلغ يجب أن يكون موجبًا وبدقة لا تتجاوز 4 منازل، من غير تقريب."); return result; }
    private static decimal ParseNonNegativeMoney(string? text, string field) { if (!TryMoney(text, out var result)) throw Validation(field, "المبلغ غير صالح أو يحتوي دقة غير مدعومة."); return result; }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
}
