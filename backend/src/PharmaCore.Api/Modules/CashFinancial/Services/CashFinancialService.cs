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
        var rows = await db.FinancialAccounts.AsNoTracking().Where(x => x.StoreLocationId == storeLocationId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId) && x.Type != FinancialAccountType.Safe && (x.Type != FinancialAccountType.CashDrawer || x.IsDefault)).OrderBy(x => x.Type).ThenBy(x => x.Name).ToListAsync(cancellationToken);
        var accounts = rows.Select(x => new CheckoutAccountOption(x.Id, x.Type, x.Name, x.ExternalReferenceMasked, x.IsDefault, x.PaymentFeeMode, Format(x.PaymentFeeValue), x.PaymentFeeMinimum.HasValue ? Format(x.PaymentFeeMinimum.Value) : null, x.PaymentFeeMaximum.HasValue ? Format(x.PaymentFeeMaximum.Value) : null, x.PaymentFeeBearer, x.AllowCustomerFee, TypeLabelAr(x.Type))).ToList();
        return new CheckoutFinancialContext(accounts, "EGP", "المبالغ المالية تقبل حتى 4 منازل عشرية، ولا يتم التقريب تلقائيًا.");
    }

    public async Task<PagedResult<FinancialAccountResponse>> QueryAccountsAsync(Guid? storeLocationId, int page, int pageSize, string? search = null, CancellationToken cancellationToken = default)
    {
        Require("cash.balances.view"); var p = new PageRequest(page, pageSize); var query = db.FinancialAccounts.AsNoTracking(); if (storeLocationId.HasValue) query = query.Where(x => x.StoreLocationId == storeLocationId.Value); var term = Clean(search); if (term is not null) query = query.Where(x => x.Name.Contains(term)); var total = await query.CountAsync(cancellationToken); var items = await query.OrderBy(x => x.StoreLocationId).ThenBy(x => x.Type).ThenBy(x => x.Name).Skip(p.Skip).Take(p.PageSize).ToListAsync(cancellationToken); var ids = items.Select(x => x.Id).ToArray(); var balances = await db.AccountMovements.AsNoTracking().Where(x => ids.Contains(x.AccountId)).GroupBy(x => x.AccountId).Select(g => new { g.Key, Balance = g.Sum(x => x.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Balance, cancellationToken); var tokens = await db.FinancialAccounts.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") }).ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken); return new PagedResult<FinancialAccountResponse>(items.Select(x => Map(x, balances.GetValueOrDefault(x.Id), tokens.GetValueOrDefault(x.Id))).ToList(), p.Page, p.PageSize, total);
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
            var existingCreditUsed = await db.CustomerCreditConsumptions.Where(x => x.SourceModule == "Sales" && x.SourceDocumentId == request.SaleId.ToString()).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
            if (existing.Count > 0 || existingReceivable is not null || existingCreditUsed > 0)
            {
                if (existing.Count(x => x.MovementType == FinancialMovementType.SaleTender) != parsed.Count(x => x.Allocation.Method is not (SaleTenderMethod.Credit or SaleTenderMethod.CustomerCredit))) throw new ApplicationConflictException("نتيجة التسوية موجودة بمحتوى مختلف.");
                await (owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask); return BuildResult(existing, existingReceivable, existingCreditUsed);
            }
            var movementIds = new List<Guid>(); decimal credit = 0m; decimal collected = 0m; decimal customerCreditUsed = 0m; var accountRows = new List<(FinancialAccount Account, SaleSettlementAllocation Allocation, decimal Amount, int Index, decimal TotalFee, decimal CustomerFee, decimal PharmacyFee)>();
            foreach (var item in parsed)
            {
                FinancialAccount? account = null;
                if (item.Allocation.Method == SaleTenderMethod.CashDrawer && item.Allocation.AccountId.HasValue) throw new ApplicationBlockedException("البيع النقدي يستخدم درج النقدية الافتراضي فقط.", ["CASH-DEFAULT-ONLY"]);
                if (item.Allocation.Method is not (SaleTenderMethod.Credit or SaleTenderMethod.CustomerCredit)) account = await ResolveAccountAsync(request.StoreLocationId, ToAccountType(item.Allocation.Method), item.Allocation.Method == SaleTenderMethod.CashDrawer ? null : item.Allocation.AccountId, cancellationToken);
                if (account is not null)
                {
                    var fee = CalculatePaymentFee(account, item.Amount, item.Allocation, item.Index);
                    accountRows.Add((account, item.Allocation with { FeeAmountText = Format(fee.Total), CustomerFeeAmountText = Format(fee.Customer), PharmacyFeeAmountText = Format(fee.Pharmacy), FeePolicySnapshot = fee.Policy }, item.Amount, item.Index, fee.Total, fee.Customer, fee.Pharmacy));
                }
                if (item.Allocation.Method == SaleTenderMethod.Credit) credit += item.Amount;
                else if (item.Allocation.Method == SaleTenderMethod.CustomerCredit) customerCreditUsed += item.Amount;
                else collected += item.Amount;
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
            decimal? customerBalanceBefore = null;
            if (credit > 0m || customerCreditUsed > 0m)
            {
                if (!request.CustomerId.HasValue) throw new ApplicationBlockedException("البيع الآجل أو الدفع من رصيد العميل يحتاج عميلًا مسجلًا.", ["CUSTOMER-CREDIT-REQUIRED"]);
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customers WHERE id = {request.CustomerId.Value} FOR UPDATE", cancellationToken);
                var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == request.CustomerId.Value, cancellationToken) ?? throw new ApplicationNotFoundException("العميل غير موجود.");
                if (!customer.IsActive) throw new ApplicationBlockedException("العميل غير نشط.", ["CUSTOMER-INACTIVE"]);
                var parts = await CustomerBalancePartsAsync(customer.Id, cancellationToken);
                customerBalanceBefore = parts.Signed;
                // Optional limit: null = open/unlimited. The cap applies to the signed
                // balance (عليه minus له) after this sale, so a له balance offsets new آجل.
                var resulting = parts.Signed + credit - customerCreditUsed;
                if (credit > 0m && customer.CreditLimit.HasValue && resulting > customer.CreditLimit.Value)
                    throw new ApplicationBlockedException($"البيع سيعدّي حد العميل: حدّه {Format(customer.CreditLimit.Value)} جنيه، رصيده قبل الفاتورة {Format(parts.Signed)} جنيه ({CustomerDirection(parts.Signed).DirectionText})، وسيصبح {Format(resulting)} جنيه. علّق الفاتورة وارفع حد العميل من ملفه أو قلّل الآجل.", ["CUSTOMER-CREDIT-LIMIT"]);
            }
            var now = clock.UtcNow;
            if (customerCreditUsed > 0m)
                await ConsumeCustomerCreditFifoAsync(request.CustomerId!.Value, customerCreditUsed, "Sales", request.SaleId.ToString(), request.IdempotencyKey.Trim(), now, cancellationToken);
            foreach (var row in accountRows)
            {
                var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = row.Account.Id, MovementType = FinancialMovementType.SaleTender, Amount = row.Amount + row.CustomerFee, AmountText = Format(row.Amount + row.CustomerFee), SourceModule = "Sales", SourceDocumentId = request.SaleId.ToString(), SourceLineId = row.Index.ToString(CultureInfo.InvariantCulture), IdempotencyKey = $"{request.IdempotencyKey.Trim()}:{row.Index}", OperatorReference = Clean(row.Allocation.OperatorReference), ExternalReconciliationStatus = row.Allocation.Method is SaleTenderMethod.CashDrawer or SaleTenderMethod.Safe ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = row.CustomerFee > 0m ? "SALE_TENDER_WITH_CUSTOMER_FEE" : "SALE_TENDER", Account = row.Account };
                movement.CashierShiftId = await ResolveCashierShiftAsync(row.Account, cancellationToken); db.AccountMovements.Add(movement); movementIds.Add(movement.Id);
                if (row.PharmacyFee > 0m)
                {
                    var feeMovement = new AccountMovement { Id = Guid.NewGuid(), AccountId = row.Account.Id, MovementType = FinancialMovementType.PaymentProcessingFee, Amount = -row.PharmacyFee, AmountText = Format(-row.PharmacyFee), SourceModule = "Sales", SourceDocumentId = request.SaleId.ToString(), SourceLineId = row.Index.ToString(CultureInfo.InvariantCulture), IdempotencyKey = $"{request.IdempotencyKey.Trim()}:{row.Index}:fee", OperatorReference = Clean(row.Allocation.OperatorReference), ExternalReconciliationStatus = row.Allocation.Method is SaleTenderMethod.CashDrawer or SaleTenderMethod.Safe ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = "PAYMENT_PROCESSING_FEE", Reason = row.Allocation.FeeOverrideReason ?? "رسوم معالجة الدفع حسب إعداد الحساب", Account = row.Account };
                    feeMovement.CashierShiftId = await ResolveCashierShiftAsync(row.Account, cancellationToken); db.AccountMovements.Add(feeMovement); movementIds.Add(feeMovement.Id);
                }
            }
            Guid? receivableId = null; if (credit > 0m) { var receivable = new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = request.CustomerId!.Value, SourceDocumentId = request.SaleId.ToString(), OriginalAmount = credit, OutstandingAmount = credit, OriginalAmountText = credit.ToString("0.####", CultureInfo.InvariantCulture), OutstandingAmountText = credit.ToString("0.####", CultureInfo.InvariantCulture), IdempotencyKey = $"{request.IdempotencyKey.Trim()}:credit", CreatedAtUtc = now, UpdatedAtUtc = now }; db.CustomerReceivables.Add(receivable); receivableId = receivable.Id; }
            audit.Record(new AuditEventData("CASH_SALE_SETTLEMENT_POSTED", "cash-financial", "sale_settlement_post", "SUCCESS", ResourceType: "sale", ResourceId: request.SaleId.ToString(), SourceReference: $"Sales:{request.SaleId}", After: AuditEvidence.Fields(("movementCount", movementIds.Count), ("collectedText", collected.ToString("0.####", CultureInfo.InvariantCulture)), ("creditText", credit.ToString("0.####", CultureInfo.InvariantCulture)), ("pharmacyFeeCount", accountRows.Count(x => x.PharmacyFee > 0m)), ("customerFeeCount", accountRows.Count(x => x.CustomerFee > 0m)), ("manualDigitalTransfer", parsed.Any(x => x.Allocation.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet or SaleTenderMethod.VodafoneCash)), ("customerCreditUsedText", Format(customerCreditUsed)), ("customerBalanceBeforeText", customerBalanceBefore.HasValue ? Format(customerBalanceBefore.Value) : null), ("customerBalanceAfterText", customerBalanceBefore.HasValue ? Format(customerBalanceBefore.Value + credit + customerCreditUsed) : null))));
            var feeAllocations = allocations.ToArray(); foreach (var row in accountRows) feeAllocations[row.Index] = row.Allocation;
            await db.SaveChangesAsync(cancellationToken); if (owned is not null) await owned.CommitAsync(cancellationToken); return new SaleSettlementResult(movementIds, receivableId, collected.ToString("0.####", CultureInfo.InvariantCulture), credit.ToString("0.####", CultureInfo.InvariantCulture), change.ToString("0.####", CultureInfo.InvariantCulture), parsed.Any(x => x.Allocation.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet or SaleTenderMethod.VodafoneCash) ? "OPERATOR_ATTESTED" : "NOT_APPLICABLE", FeeAllocations: feeAllocations, CustomerBalanceBeforeText: customerBalanceBefore.HasValue ? Format(customerBalanceBefore.Value) : null, CustomerBalanceAfterText: customerBalanceBefore.HasValue ? Format(customerBalanceBefore.Value + credit + customerCreditUsed) : null, CustomerBalanceDirectionAfter: customerBalanceBefore.HasValue ? CustomerDirection(customerBalanceBefore.Value + credit + customerCreditUsed).Direction : null, CustomerCreditUsedText: Format(customerCreditUsed));
        }
        catch { if (owned is not null) await owned.RollbackAsync(cancellationToken); throw; }
        finally { if (owned is not null) await owned.DisposeAsync(); }
    }

    public async Task<SaleSettlementResult> GetSaleSettlementAsync(Guid saleId, CancellationToken cancellationToken = default)
    {
        var movements = await db.AccountMovements.AsNoTracking().Where(x => x.SourceModule == "Sales" && x.SourceDocumentId == saleId.ToString()).OrderBy(x => x.SourceLineId).ToListAsync(cancellationToken); var receivable = await db.CustomerReceivables.AsNoTracking().SingleOrDefaultAsync(x => x.SourceDocumentId == saleId.ToString(), cancellationToken); var creditUsed = await db.CustomerCreditConsumptions.AsNoTracking().Where(x => x.SourceModule == "Sales" && x.SourceDocumentId == saleId.ToString()).SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m; return BuildResult(movements, receivable, creditUsed);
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
                return new SaleSettlementResult([existing.Id], null, "0", Format(Math.Abs(existing.Amount)), "0", existing.ExternalReconciliationStatus.ToString().ToUpperInvariant());
            }
            var now = clock.UtcNow;

            // Credit-side refund: reduce what the customer owes first (the original
            // invoice, then FIFO), and any surplus becomes له credit instead of
            // blocking the return. CustomerCredit method puts it all into credit.
            if (request.Method is SaleTenderMethod.Credit or SaleTenderMethod.CustomerCredit)
            {
                if (!request.CustomerId.HasValue) throw new ApplicationBlockedException("رد القيمة لحساب العميل يحتاج عميلًا مسجلًا.", ["CUSTOMER-CREDIT-REQUIRED"]);
                var existingAdjustment = await db.CustomerReceivableAdjustments.SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
                var existingCredit = await db.CustomerCreditEntries.SingleOrDefaultAsync(x => x.IdempotencyKey == key + ":credit", cancellationToken);
                if (existingAdjustment is not null || existingCredit is not null)
                {
                    await (owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask);
                    return new SaleSettlementResult([], existingAdjustment?.CustomerReceivableId, "0", Format(amount), "0", "NOT_APPLICABLE", CreditCreatedText: existingCredit?.OriginalAmountText ?? "0");
                }
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customers WHERE id = {request.CustomerId.Value} FOR UPDATE", cancellationToken);
                var balanceBefore = (await CustomerBalancePartsAsync(request.CustomerId.Value, cancellationToken)).Signed;
                var remaining = amount;
                Guid? receivableId = null;
                if (request.Method == SaleTenderMethod.Credit)
                {
                    var receivables = await db.CustomerReceivables
                        .Where(x => x.CustomerId == request.CustomerId.Value && x.OutstandingAmount > 0)
                        .OrderByDescending(x => x.SourceDocumentId == request.SaleId.ToString())
                        .ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(cancellationToken);
                    foreach (var receivable in receivables)
                        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customer_receivables WHERE id = {receivable.Id} FOR UPDATE", cancellationToken);
                    var index = 0;
                    foreach (var receivable in receivables)
                    {
                        if (remaining <= 0) break;
                        var take = Math.Min(remaining, receivable.OutstandingAmount);
                        receivable.OutstandingAmount -= take;
                        receivable.OutstandingAmountText = Format(receivable.OutstandingAmount);
                        receivable.UpdatedAtUtc = now;
                        db.CustomerReceivableAdjustments.Add(new CustomerReceivableAdjustment { Id = Guid.NewGuid(), CustomerReceivableId = receivable.Id, Amount = take, AmountText = Format(take), SourceModule = "Sales", SourceDocumentId = request.ReturnId.ToString(), IdempotencyKey = index == 0 ? key : $"{key}:adj:{index}", CreatedAtUtc = now });
                        receivableId ??= receivable.Id;
                        remaining -= take;
                        index++;
                    }
                }
                if (remaining > 0)
                    AddCustomerCreditEntry(request.CustomerId.Value, remaining, "Sales", request.ReturnId.ToString(), key + ":credit", null, now);
                var balanceAfter = balanceBefore - amount;
                audit.Record(new AuditEventData("SALE_REFUND_TO_CUSTOMER_BALANCE", "cash-financial", "sale_refund_credit", "SUCCESS", ResourceType: "customer", ResourceId: request.CustomerId.Value.ToString(), SourceReference: $"SalesReturn:{request.ReturnId}",
                    Before: AuditEvidence.Fields(("balanceText", Format(balanceBefore))),
                    After: AuditEvidence.Fields(("amountText", Format(amount)), ("creditCreatedText", Format(remaining)), ("balanceText", Format(balanceAfter)), ("direction", CustomerDirection(balanceAfter).Direction))));
                await db.SaveChangesAsync(cancellationToken);
                if (owned is not null) await owned.CommitAsync(cancellationToken);
                return new SaleSettlementResult([], receivableId, "0", Format(amount), "0", "NOT_APPLICABLE",
                    CustomerBalanceBeforeText: Format(balanceBefore), CustomerBalanceAfterText: Format(balanceAfter),
                    CustomerBalanceDirectionAfter: CustomerDirection(balanceAfter).Direction, CreditCreatedText: Format(remaining));
            }

            var account = await ResolveAccountAsync(request.StoreLocationId, ToAccountType(request.Method), request.AccountId, cancellationToken);
            var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, MovementType = FinancialMovementType.SaleRefund, Amount = -amount, AmountText = Format(-amount), SourceModule = "Sales", SourceDocumentId = request.SaleId.ToString(), SourceLineId = request.ReturnId.ToString(), IdempotencyKey = key, ExternalReconciliationStatus = request.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet or SaleTenderMethod.VodafoneCash ? ExternalReconciliationStatus.OperatorAttested : ExternalReconciliationStatus.NotApplicable, ActorUserId = user.UserId, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = "SALE_REFUND", Account = account };
            movement.CashierShiftId = await ResolveCashierShiftAsync(account, cancellationToken);
            db.AccountMovements.Add(movement);
            await db.SaveChangesAsync(cancellationToken);
            if (owned is not null) await owned.CommitAsync(cancellationToken);
            return new SaleSettlementResult([movement.Id], null, "0", Format(amount), "0", movement.ExternalReconciliationStatus.ToString().ToUpperInvariant());
        }
        catch { if (owned is not null) await owned.RollbackAsync(cancellationToken); throw; }
        finally { if (owned is not null) await owned.DisposeAsync(); }
    }

    public async Task<SaleSettlementResult> CollectCustomerAsync(CustomerCollectionRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.payment.record");
        // Free amount: partial, full, overpayment, or advance deposit (توريد) at zero balance.
        var amount = ParsePositiveMoney(string.IsNullOrWhiteSpace(request.AmountText) ? request.Amount : request.AmountText, "amountText");
        var requestedAllocations = request.Allocations ?? [];
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح إعادة المحاولة مطلوب.");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var existing = await db.AccountMovements.SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.MovementType == FinancialMovementType.CustomerCollection, cancellationToken);
        if (existing is not null)
        {
            var existingAllocations = await db.CustomerCollectionAllocations.AsNoTracking().Where(x => x.AccountMovementId == existing.Id).OrderBy(x => x.CreatedAtUtc).Select(x => new CustomerCollectionAllocationResponse(x.Id, x.AccountMovementId, x.CustomerReceivableId, x.AmountText, x.CreatedAtUtc)).ToListAsync(cancellationToken);
            var existingCredit = await db.CustomerCreditEntries.AsNoTracking().Where(x => x.AccountMovementId == existing.Id).SumAsync(x => (decimal?)x.OriginalAmount, cancellationToken) ?? 0m;
            if (existing.Amount != amount || existing.SourceDocumentId != "CUSTOMER:" + request.CustomerId)
                throw new ApplicationConflictException("مفتاح التحصيل مستخدم بطلب مختلف.");
            var current = await CustomerBalancePartsAsync(request.CustomerId, cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return new SaleSettlementResult([existing.Id], existingAllocations.FirstOrDefault()?.CustomerReceivableId, existing.AmountText, "0", "0", existing.ExternalReconciliationStatus.ToString().ToUpperInvariant(), "POSTED", existingAllocations,
                CustomerBalanceAfterText: Format(current.Signed), CustomerBalanceDirectionAfter: CustomerDirection(current.Signed).Direction, CreditCreatedText: Format(existingCredit));
        }

        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customers WHERE id = {request.CustomerId} FOR UPDATE", cancellationToken);
        var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == request.CustomerId, cancellationToken) ?? throw new ApplicationNotFoundException("العميل غير موجود.");
        if (!customer.IsActive) throw new ApplicationConflictException("العميل غير نشط.");
        var balanceBefore = (await CustomerBalancePartsAsync(request.CustomerId, cancellationToken)).Signed;

        var receivables = await db.CustomerReceivables.Where(x => x.CustomerId == request.CustomerId && x.OutstandingAmount > 0).OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(cancellationToken);
        foreach (var receivable in receivables) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customer_receivables WHERE id = {receivable.Id} FOR UPDATE", cancellationToken);
        receivables = await db.CustomerReceivables.Where(x => x.CustomerId == request.CustomerId && x.OutstandingAmount > 0).OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(cancellationToken);

        var allocations = new List<(CustomerReceivable Receivable, decimal Amount)>();
        if (requestedAllocations.Count == 0)
        {
            // FIFO oldest-first across however many invoices; the excess is credit, never an error.
            var remaining = amount;
            foreach (var receivable in receivables)
            {
                if (remaining <= 0) break;
                var take = Math.Min(remaining, receivable.OutstandingAmount);
                allocations.Add((receivable, take));
                remaining -= take;
            }
        }
        else
        {
            var seen = new HashSet<Guid>();
            foreach (var requested in requestedAllocations)
            {
                if (!seen.Add(requested.CustomerReceivableId)) throw Validation("allocations", "لا يمكن تكرار نفس الفاتورة في توزيع التحصيل.");
                var receivable = receivables.SingleOrDefault(x => x.Id == requested.CustomerReceivableId) ?? throw new ApplicationConflictException("فاتورة التحصيل لا تخص العميل أو لا تملك رصيدًا مستحقًا.");
                var allocated = ParsePositiveMoney(requested.AmountText, "allocations.amountText");
                if (allocated > receivable.OutstandingAmount) throw new ApplicationConflictException($"توزيع التحصيل أكبر من الرصيد المستحق في إحدى الفواتير ({Format(receivable.OutstandingAmount)} جنيه).");
                allocations.Add((receivable, allocated));
            }
            if (allocations.Sum(x => x.Amount) > amount) throw new ApplicationConflictException("مجموع توزيع التحصيل أكبر من قيمة الدفعة.");
        }
        var creditCreated = amount - allocations.Sum(x => x.Amount);
        var account = await ResolveAccountAsync(request.StoreLocationId, request.Method, request.AccountId, cancellationToken);
        var now = clock.UtcNow;
        var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, MovementType = FinancialMovementType.CustomerCollection, Amount = amount, AmountText = Format(amount), SourceModule = "CashFinancial", SourceDocumentId = "CUSTOMER:" + request.CustomerId, SourceLineId = null, IdempotencyKey = key, OperatorReference = Clean(request.OperatorReference), ExternalReconciliationStatus = request.Method is FinancialAccountType.CashDrawer or FinancialAccountType.Safe ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = now, BusinessDate = calendar.GetBusinessDate(now), ClassificationCode = allocations.Count == 0 ? "CUSTOMER_DEPOSIT" : creditCreated > 0 ? "CUSTOMER_COLLECTION_WITH_CREDIT" : "CUSTOMER_COLLECTION", Account = account };
        movement.CashierShiftId = await ResolveCashierShiftAsync(account, cancellationToken);
        db.AccountMovements.Add(movement);
        var allocationResponses = new List<CustomerCollectionAllocationResponse>();
        foreach (var allocation in allocations)
        {
            allocation.Receivable.OutstandingAmount -= allocation.Amount; allocation.Receivable.OutstandingAmountText = Format(allocation.Receivable.OutstandingAmount); allocation.Receivable.UpdatedAtUtc = now;
            var row = new CustomerCollectionAllocation { Id = Guid.NewGuid(), AccountMovementId = movement.Id, CustomerReceivableId = allocation.Receivable.Id, Amount = allocation.Amount, AmountText = Format(allocation.Amount), CreatedAtUtc = now };
            db.CustomerCollectionAllocations.Add(row); allocationResponses.Add(new CustomerCollectionAllocationResponse(row.Id, row.AccountMovementId, row.CustomerReceivableId, row.AmountText, row.CreatedAtUtc));
        }
        if (creditCreated > 0)
            AddCustomerCreditEntry(request.CustomerId, creditCreated, "CashFinancial", "CUSTOMER:" + request.CustomerId, key + ":credit", movement.Id, now);
        var balanceAfter = balanceBefore - amount;
        audit.Record(new AuditEventData("CUSTOMER_COLLECTION_POSTED", "cash-financial", "customer_collection", "SUCCESS", ResourceType: "customer", ResourceId: request.CustomerId.ToString(),
            Before: AuditEvidence.Fields(("balanceText", Format(balanceBefore)), ("direction", CustomerDirection(balanceBefore).Direction)),
            After: AuditEvidence.Fields(("amountText", movement.AmountText), ("allocationCount", allocationResponses.Count), ("allocationReceivableIds", allocationResponses.Select(x => x.CustomerReceivableId).ToArray()), ("creditCreatedText", Format(creditCreated)), ("balanceText", Format(balanceAfter)), ("direction", CustomerDirection(balanceAfter).Direction), ("accountType", account.Type.ToString()))));
        await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken);
        return new SaleSettlementResult([movement.Id], allocationResponses.FirstOrDefault()?.CustomerReceivableId, movement.AmountText, "0", "0", movement.ExternalReconciliationStatus.ToString().ToUpperInvariant(), "POSTED", allocationResponses,
            CustomerBalanceBeforeText: Format(balanceBefore), CustomerBalanceAfterText: Format(balanceAfter), CustomerBalanceDirectionAfter: CustomerDirection(balanceAfter).Direction, CreditCreatedText: Format(creditCreated));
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

    public async Task<SupplierStatementResponse> GetSupplierStatementAsync(Guid supplierId, int page = 1, int pageSize = 25, string? search = null, CancellationToken cancellationToken = default)
    {
        Require("purchases.financial.view");
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken)
            ?? throw new ApplicationNotFoundException("المورد غير موجود.");
        var due = await db.SupplierPayables.AsNoTracking().Where(x => x.SupplierId == supplierId && x.OutstandingAmount > 0).SumAsync(x => (decimal?)x.OutstandingAmount, cancellationToken) ?? 0m;
        var credit = await db.SupplierPayables.AsNoTracking().Where(x => x.SupplierId == supplierId && x.OutstandingAmount < 0).SumAsync(x => (decimal?)-x.OutstandingAmount, cancellationToken) ?? 0m;
        var signed = due - credit;
        // Server-paged rows with an explicit total: the previous silent
        // Take(200) hid older payables while the totals covered them all.
        var pageRequest = new PageRequest(page, pageSize);
        var query = db.SupplierPayables.AsNoTracking().Where(x => x.SupplierId == supplierId);
        var term = Clean(search);
        if (term is not null)
        {
            // Search reaches the invoice numbers the employee knows, not
            // only the internal source-document id stored on the payable.
            var matchingSources = (await db.PurchaseDocuments.AsNoTracking()
                .Where(x => x.SupplierId == supplierId &&
                    (x.InvoiceNumber.Contains(term) || (x.SupplierInvoiceNumber != null && x.SupplierInvoiceNumber.Contains(term))))
                .Select(x => x.Id).ToListAsync(cancellationToken))
                .Select(x => x.ToString()).ToList();
            query = query.Where(x => x.SourceDocumentId.Contains(term) || matchingSources.Contains(x.SourceDocumentId));
        }
        var totalItemCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip(pageRequest.Skip).Take(pageRequest.PageSize).ToListAsync(cancellationToken);
        var rowPurchaseIds = rows.Select(x => Guid.TryParse(x.SourceDocumentId, out var id) ? id : Guid.Empty)
            .Where(x => x != Guid.Empty).Distinct().ToList();
        var invoices = await db.PurchaseDocuments.AsNoTracking()
            .Where(x => rowPurchaseIds.Contains(x.Id))
            .Select(x => new { x.Id, x.InvoiceNumber, x.SupplierInvoiceNumber, x.InvoiceDate })
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var (direction, directionText) = SupplierDirection(signed);
        return new(supplierId, supplier.NameAr, Format(due), Format(credit),
            rows.Select(x =>
            {
                var invoice = Guid.TryParse(x.SourceDocumentId, out var purchaseId) && invoices.TryGetValue(purchaseId, out var found) ? found : null;
                return new SupplierPayableResponse(x.Id, x.SupplierId, x.SourceDocumentId,
                    invoice?.SupplierInvoiceNumber ?? invoice?.InvoiceNumber,
                    invoice?.InvoiceDate ?? x.BusinessDate,
                    x.OriginalAmountText, x.OutstandingAmountText, x.CreatedAtUtc);
            }).ToList(),
            Format(signed), direction, directionText,
            supplier.MaxPayableLimit.HasValue ? Format(supplier.MaxPayableLimit.Value) : null,
            totalItemCount, pageRequest.Page, pageRequest.PageSize);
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
        if (allocations.Sum(x => x.Amount) > amount) throw new ApplicationConflictException("مجموع توزيع الدفعة أكبر من قيمتها.");
        var creditCreated = amount - allocations.Sum(x => x.Amount);
        var balanceBefore = await SupplierSignedBalanceAsync(supplierId, cancellationToken);
        var account = await ResolveAccountAsync(request.StoreLocationId, request.Method, request.AccountId, cancellationToken);
        var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = FinancialMovementType.SupplierPayment, Amount = -amount, AmountText = (-amount).ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = "SUPPLIER:" + supplierId, IdempotencyKey = key, OperatorReference = Clean(request.OperatorReference), ExternalReconciliationStatus = request.Method == FinancialAccountType.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, BusinessDate = calendar.GetBusinessDate(clock.UtcNow), ClassificationCode = "SUPPLIER_PAYMENT" };
        movement.CashierShiftId = await ResolveCashierShiftAsync(account, cancellationToken);
        db.AccountMovements.Add(movement); var result = new List<SupplierPaymentAllocationResponse>(); foreach (var (row, paid) in allocations) { row.OutstandingAmount -= paid; row.OutstandingAmountText = Format(row.OutstandingAmount); row.UpdatedAtUtc = clock.UtcNow; db.SupplierPaymentAllocations.Add(new SupplierPaymentAllocation { Id = Guid.NewGuid(), AccountMovementId = movement.Id, SupplierPayableId = row.Id, Amount = paid, AmountText = Format(paid), CreatedAtUtc = clock.UtcNow }); result.Add(new(row.Id, Format(paid), row.SourceDocumentId, null, row.BusinessDate)); }
        if (creditCreated > 0)
        {
            // Overpayment stays as له عند الصيدلية (negative outstanding), usable
            // against the next purchase instead of blocking the payment.
            var now = clock.UtcNow;
            db.SupplierPayables.Add(new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplierId, SourceDocumentId = "SUPPLIER-CREDIT:" + movement.Id.ToString("N"), OriginalAmount = 0m, OutstandingAmount = -creditCreated, OriginalAmountText = "0", OutstandingAmountText = Format(-creditCreated), IdempotencyKey = key + ":credit", BusinessDate = calendar.GetBusinessDate(now), CreatedAtUtc = now, UpdatedAtUtc = now });
        }
        var balanceAfter = balanceBefore - amount;
        audit.Record(new AuditEventData("SUPPLIER_PAYMENT_POSTED", "cash-financial", "supplier_payment", "SUCCESS", ResourceType: "supplier", ResourceId: supplierId.ToString(),
            Before: AuditEvidence.Fields(("balanceText", Format(balanceBefore)), ("direction", SupplierDirection(balanceBefore).Direction)),
            After: AuditEvidence.Fields(("amountText", Format(amount)), ("allocationCount", result.Count), ("creditCreatedText", Format(creditCreated)), ("balanceText", Format(balanceAfter)), ("direction", SupplierDirection(balanceAfter).Direction), ("accountType", account.Type.ToString()))));
        await db.SaveChangesAsync(cancellationToken); if (tx is not null) await tx.CommitAsync(cancellationToken);
        return new(movement.Id, Format(amount), "POSTED", result, Format(balanceBefore), Format(balanceAfter), SupplierDirection(balanceAfter).Direction, Format(creditCreated));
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
        var creditRow = await db.SupplierPayables.SingleOrDefaultAsync(x => x.SourceDocumentId == "SUPPLIER-CREDIT:" + original.Id.ToString("N"), cancellationToken);
        if (allocations.Count == 0 && creditRow is null) throw new ApplicationConflictException("لا يوجد توزيع محفوظ للدفعة؛ لا يمكن عكسها بأمان.");
        if (creditRow is not null)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM supplier_payables WHERE id = {creditRow.Id} FOR UPDATE", cancellationToken);
            creditRow = await db.SupplierPayables.SingleAsync(x => x.Id == creditRow.Id, cancellationToken);
            // Undo the overpayment credit on the signed balance.
            var creditAmount = Math.Abs(original.Amount) - allocations.Sum(x => x.Amount);
            if (creditAmount > 0) { creditRow.OutstandingAmount += creditAmount; creditRow.OutstandingAmountText = Format(creditRow.OutstandingAmount); creditRow.UpdatedAtUtc = clock.UtcNow; }
        }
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

    public async Task PostReceivedPurchasePayableAsync(Guid purchaseId, Guid supplierId, DateOnly businessDate, decimal amount, CancellationToken cancellationToken = default, decimal immediatePaymentAmount = 0m)
    {
        if (amount <= 0 || amount != decimal.Round(amount, 4, MidpointRounding.ToZero)) throw new ApplicationConflictException("إجمالي الشراء لا يمكن تمثيله بدقة حسابية معتمدة من غير تقريب.");
        if (immediatePaymentAmount < 0 || immediatePaymentAmount > amount) throw new ApplicationConflictException("الدفعة الفورية لا يمكن أن تتجاوز إجمالي الفاتورة.");
        var source = purchaseId.ToString(); if (await db.SupplierPayables.AnyAsync(x => x.SourceDocumentId == source, cancellationToken)) return;
        var supplier = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == supplierId, cancellationToken)
            ?? throw new ApplicationNotFoundException("المورد غير موجود.");
        var balanceBefore = await SupplierSignedBalanceAsync(supplierId, cancellationToken);
        // The limit caps what stays owed after the invoice, so a payment made
        // with the invoice itself (cash/partial) counts before the check.
        var balanceAfter = balanceBefore + amount - immediatePaymentAmount;
        // Optional limit: null = open/unlimited, never blocks.
        if (supplier.MaxPayableLimit.HasValue && balanceAfter > supplier.MaxPayableLimit.Value)
            throw new ApplicationBlockedException($"الفاتورة ستعدّي حد المورد: حدّه {Format(supplier.MaxPayableLimit.Value)} جنيه، رصيده قبل الفاتورة {Format(balanceBefore)} جنيه ({SupplierDirection(balanceBefore).DirectionText})، وسيصبح {Format(balanceAfter)} جنيه. علّق الفاتورة وارفع حد المورد من ملفه.", ["SUPPLIER-PAYABLE-LIMIT"]);
        var value = Format(amount);
        db.SupplierPayables.Add(new SupplierPayable { Id = Guid.NewGuid(), SupplierId = supplierId, SourceDocumentId = source, OriginalAmount = amount, OutstandingAmount = amount, OriginalAmountText = value, OutstandingAmountText = value, IdempotencyKey = "purchase:" + source, BusinessDate = businessDate, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow });
        audit.Record(new AuditEventData("SUPPLIER_PAYABLE_POSTED", "cash-financial", "supplier_payable_post", "SUCCESS", ResourceType: "supplier", ResourceId: supplierId.ToString(), SourceReference: $"Purchase:{purchaseId}",
            Before: AuditEvidence.Fields(("balanceText", Format(balanceBefore)), ("direction", SupplierDirection(balanceBefore).Direction)),
            After: AuditEvidence.Fields(("amountText", value), ("immediatePaymentText", Format(immediatePaymentAmount)), ("balanceText", Format(balanceAfter)), ("direction", SupplierDirection(balanceAfter).Direction), ("maxPayableLimitText", supplier.MaxPayableLimit.HasValue ? Format(supplier.MaxPayableLimit.Value) : null))));
        await db.SaveChangesAsync(cancellationToken);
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


    internal static string TypeLabelAr(FinancialAccountType type) => type switch
    {
        FinancialAccountType.CashDrawer => "درج النقدية",
        FinancialAccountType.Safe => "الخزنة",
        FinancialAccountType.InstaPay => "إنستاباي",
        FinancialAccountType.VodafoneCash => "فودافون كاش",
        FinancialAccountType.Wallet => "محفظة إلكترونية",
        FinancialAccountType.BankAccount => "حساب بنكي",
        FinancialAccountType.CardSettlement => "تسوية بطاقات",
        _ => "أخرى"
    };

    // Signed customer balance: positive = عليه, negative = له, zero = خالص.
    // Aggregated in the database over every receivable/credit row, never a page.
    private async Task<(decimal Owed, decimal Credit, decimal Signed, int ReceivableCount, int CreditCount)> CustomerBalancePartsAsync(Guid customerId, CancellationToken ct)
    {
        var owed = await db.CustomerReceivables.AsNoTracking().Where(x => x.CustomerId == customerId).SumAsync(x => (decimal?)x.OutstandingAmount, ct) ?? 0m;
        var credit = await db.CustomerCreditEntries.AsNoTracking().Where(x => x.CustomerId == customerId).SumAsync(x => (decimal?)x.RemainingAmount, ct) ?? 0m;
        var receivableCount = await db.CustomerReceivables.AsNoTracking().CountAsync(x => x.CustomerId == customerId && x.OutstandingAmount > 0, ct);
        var creditCount = await db.CustomerCreditEntries.AsNoTracking().CountAsync(x => x.CustomerId == customerId && x.RemainingAmount > 0, ct);
        return (owed, credit, owed - credit, receivableCount, creditCount);
    }

    private static (string Direction, string DirectionText) CustomerDirection(decimal signed) =>
        signed > 0 ? ("OWED_BY_CUSTOMER", "عليه") : signed < 0 ? ("OWED_TO_CUSTOMER", "له") : ("SETTLED", "خالص");

    // Signed supplier balance: positive = على الصيدلية للمورد, negative = للمورد رصيد عند الصيدلية.
    private async Task<decimal> SupplierSignedBalanceAsync(Guid supplierId, CancellationToken ct) =>
        await db.SupplierPayables.AsNoTracking().Where(x => x.SupplierId == supplierId).SumAsync(x => (decimal?)x.OutstandingAmount, ct) ?? 0m;

    private static (string Direction, string DirectionText) SupplierDirection(decimal signed) =>
        signed > 0 ? ("OWED_TO_SUPPLIER", "عليه للمورد") : signed < 0 ? ("SUPPLIER_CREDIT", "له عند الصيدلية") : ("SETTLED", "خالص");

    private CustomerCreditEntry AddCustomerCreditEntry(Guid customerId, decimal amount, string sourceModule, string sourceDocumentId, string idempotencyKey, Guid? movementId, DateTimeOffset now)
    {
        var entry = new CustomerCreditEntry
        {
            Id = Guid.NewGuid(), CustomerId = customerId, OriginalAmount = amount, RemainingAmount = amount,
            OriginalAmountText = Format(amount), RemainingAmountText = Format(amount),
            SourceModule = sourceModule, SourceDocumentId = sourceDocumentId, IdempotencyKey = idempotencyKey,
            AccountMovementId = movementId, ActorUserId = user.UserId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.CustomerCreditEntries.Add(entry);
        return entry;
    }

    // Consume the customer's له balance oldest-first. Caller holds the customer row lock.
    private async Task ConsumeCustomerCreditFifoAsync(Guid customerId, decimal amount, string sourceModule, string sourceDocumentId, string idempotencyKeyPrefix, DateTimeOffset now, CancellationToken ct)
    {
        var entries = await db.CustomerCreditEntries
            .Where(x => x.CustomerId == customerId && x.RemainingAmount > 0)
            .OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        foreach (var entry in entries)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customer_credit_entries WHERE id = {entry.Id} FOR UPDATE", ct);
        entries = await db.CustomerCreditEntries
            .Where(x => x.CustomerId == customerId && x.RemainingAmount > 0)
            .OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.Id).ToListAsync(ct);
        var available = entries.Sum(x => x.RemainingAmount);
        if (amount > available)
            throw new ApplicationBlockedException($"رصيد العميل الدائن لا يكفي: المتاح له {Format(available)} جنيه والمطلوب {Format(amount)} جنيه.", ["CUSTOMER-CREDIT-INSUFFICIENT"]);
        var remaining = amount;
        var index = 0;
        foreach (var entry in entries)
        {
            if (remaining <= 0) break;
            var take = Math.Min(remaining, entry.RemainingAmount);
            entry.RemainingAmount -= take;
            entry.RemainingAmountText = Format(entry.RemainingAmount);
            entry.UpdatedAtUtc = now;
            db.CustomerCreditConsumptions.Add(new CustomerCreditConsumption
            {
                Id = Guid.NewGuid(), CustomerCreditEntryId = entry.Id, Amount = take, AmountText = Format(take),
                SourceModule = sourceModule, SourceDocumentId = sourceDocumentId,
                IdempotencyKey = $"{idempotencyKeyPrefix}:consume:{index++}", ActorUserId = user.UserId, CreatedAtUtc = now
            });
            remaining -= take;
        }
    }

    public async Task<CustomerBalanceResponse> GetCustomerBalanceAsync(Guid customerId, CancellationToken cancellationToken = default)
    {
        Require("customers.financial.view");
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId, cancellationToken)
            ?? throw new ApplicationNotFoundException("العميل غير موجود.");
        var parts = await CustomerBalancePartsAsync(customerId, cancellationToken);
        var (direction, directionText) = CustomerDirection(parts.Signed);
        return new CustomerBalanceResponse(customer.Id, customer.NameAr, Format(parts.Signed), direction, directionText,
            Format(parts.Owed), Format(parts.Credit),
            customer.CreditLimit.HasValue ? Format(customer.CreditLimit.Value) : null,
            customer.CreditEligible, customer.IsActive, parts.ReceivableCount, parts.CreditCount);
    }

    public async Task<IReadOnlyList<FinancialAccountOption>> QueryAccountOptionsAsync(Guid? storeLocationId, CancellationToken cancellationToken = default)
    {
        if (!user.HasAnyPermission("cash.expense.record", "cash.income.record", "cash.payment.record", "cash.balances.view", "sales.pos.access", "cash.summary.view"))
            throw new ApplicationForbiddenException();
        var query = db.FinancialAccounts.AsNoTracking().Where(x => x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId));
        if (storeLocationId.HasValue) query = query.Where(x => x.StoreLocationId == storeLocationId.Value);
        var rows = await query.OrderBy(x => x.Type).ThenBy(x => x.Name).Take(200).ToListAsync(cancellationToken);
        return rows.Select(x => new FinancialAccountOption(x.Id, x.StoreLocationId, x.Type, TypeLabelAr(x.Type), x.Name, x.IsDefault)).ToList();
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

    private static FinancialAccountType ToAccountType(SaleTenderMethod method) => method switch { SaleTenderMethod.CashDrawer => FinancialAccountType.CashDrawer, SaleTenderMethod.InstaPay => FinancialAccountType.InstaPay, SaleTenderMethod.Wallet => FinancialAccountType.Wallet, SaleTenderMethod.VodafoneCash => FinancialAccountType.VodafoneCash, SaleTenderMethod.Safe => FinancialAccountType.Safe, _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["allocations"] = ["طريقة الائتمان لا تحتاج حساب تحصيل."] }) };
    private static SaleSettlementResult BuildResult(IReadOnlyList<AccountMovement> movements, CustomerReceivable? receivable, decimal customerCreditUsed = 0m) => new(movements.Select(x => x.Id).ToList(), receivable?.Id, movements.Where(x => x.ExternalReconciliationStatus == ExternalReconciliationStatus.NotApplicable).Sum(x => x.Amount).ToString("0.####", CultureInfo.InvariantCulture), receivable?.OriginalAmountText ?? "0", "0", movements.Any(x => x.ExternalReconciliationStatus == ExternalReconciliationStatus.OperatorAttested) ? "OPERATOR_ATTESTED" : "NOT_APPLICABLE", receivable is not null || movements.Count > 0 || customerCreditUsed > 0 ? "POSTED" : "PENDING", CustomerCreditUsedText: Format(customerCreditUsed));
    private static FinancialAccountResponse Map(FinancialAccount x, decimal balance, uint token) => new(x.Id, x.StoreLocationId, x.Type, x.Name, x.ExternalReferenceMasked, x.Currency, x.IsActive, x.IsDefault, x.AssignedUserId, balance.ToString("0.####", CultureInfo.InvariantCulture), x.UpdatedAtUtc, token, x.RequireCashierShift, x.PaymentFeeMode, Format(x.PaymentFeeValue), x.PaymentFeeMinimum.HasValue ? Format(x.PaymentFeeMinimum.Value) : null, x.PaymentFeeMaximum.HasValue ? Format(x.PaymentFeeMaximum.Value) : null, x.PaymentFeeBearer, x.AllowCustomerFee, TypeLabelAr(x.Type));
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
