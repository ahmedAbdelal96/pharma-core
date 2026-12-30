using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Identity.Interfaces;

namespace PharmaCore.Api.Modules.CashFinancial.Services;

public sealed class FinancialDocumentsService(
    PharmaCoreDbContext db,
    ICurrentUserContext user,
    IAuditService audit,
    IClock clock,
    IPharmacyCalendar calendar) : IFinancialDocumentsService
{
    public async Task<FinancialDocumentResponse> PostSalaryExpenseInCurrentTransactionAsync(Guid employeeId, string monthReference, Guid accountId, string amountText, DateOnly businessDate, string idempotencyKey, CancellationToken ct = default)
    {
        Require("cash.expense.post");
        var amount = ParseMoney(amountText, positive: true);
        if (!await db.Employees.AnyAsync(x => x.Id == employeeId, ct)) throw new ApplicationNotFoundException("الموظف غير موجود.");
        var existing = await db.FinancialDocuments.SingleOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null)
        {
            if (existing.Kind != FinancialDocumentKind.Expense || existing.EmployeeId != employeeId || existing.SupportingDocumentReference != monthReference || existing.AccountId != accountId || existing.Amount != amount || existing.BusinessDate != businessDate || existing.Status != FinancialDocumentStatus.Posted)
                throw new ApplicationConflictException("مفتاح دفعة الراتب مستخدم ببيانات مختلفة.");
            return await MapAsync(existing, ct);
        }
        var category = await db.FinancialCategories.SingleOrDefaultAsync(x => x.Kind == FinancialCategoryKind.Expense && x.Code == "SALARIES" && x.IsActive, ct) ?? throw new ApplicationConflictException("تصنيف الرواتب غير متاح. راجع تصنيفات المصروفات.");
        var account = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == accountId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId), ct) ?? throw new ApplicationNotFoundException("الحساب غير موجود أو غير متاح.");
        var now = clock.UtcNow;
        var document = new FinancialDocument { Id = Guid.NewGuid(), DocumentNumber = $"EXP-{Guid.NewGuid():N}"[..24], Kind = FinancialDocumentKind.Expense, CategoryId = category.Id, AccountId = account.Id, BusinessDate = businessDate, Amount = amount, AmountText = Format(amount), Description = "صرف راتب شهري", Beneficiary = await db.Employees.Where(x => x.Id == employeeId).Select(x => x.NameAr).SingleAsync(ct), EmployeeId = employeeId, SupportingDocumentReference = monthReference, Status = FinancialDocumentStatus.Posted, IdempotencyKey = idempotencyKey, CreatedByUserId = user.UserId ?? throw new ApplicationForbiddenException(), PostedByUserId = user.UserId, CreatedAtUtc = now, PostedAtUtc = now };
        var movementId = Guid.NewGuid();
        document.MovementId = movementId;
        var movement = new AccountMovement { Id = movementId, AccountId = account.Id, Account = account, MovementType = FinancialMovementType.Expense, Amount = -amount, AmountText = Format(-amount), SourceModule = "CashFinancial", SourceDocumentId = "FD:" + document.Id.ToString("N"), IdempotencyKey = "financial-document:" + document.Id.ToString("N"), Reason = document.Description, OperatorReference = monthReference, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, ActorUserId = user.UserId, CreatedAtUtc = now, BusinessDate = businessDate, ClassificationCode = category.Code };
        movement.CashierShiftId = await ResolveCashierShiftAsync(account, ct);
        db.FinancialDocuments.Add(document);
        db.AccountMovements.Add(movement);
        audit.Record(new AuditEventData("SALARY_EXPENSE_POSTED", "cash-financial", "salary_expense_post", "SUCCESS", EmployeeId: employeeId, ResourceType: "financial_document", ResourceId: document.Id.ToString(), SourceReference: monthReference, After: AuditEvidence.Fields(("amountText", document.AmountText), ("businessDate", businessDate), ("category", category.Code), ("accountId", account.Id))));
        return Map(document, category.NameAr, account.Name);
    }

    public async Task<PagedResult<FinancialCategoryResponse>> QueryCategoriesAsync(QueryFinancialCategoriesRequest request, CancellationToken ct = default)
    {
        // Combobox data for whoever records expenses/income, not only summary viewers.
        if (!user.HasAnyPermission("cash.summary.view", "cash.expense.record", "cash.income.record", "cash.expense.category.manage"))
            throw new ApplicationForbiddenException();
        var page = new PageRequest(request.Page, request.PageSize);
        var query = db.FinancialCategories.AsNoTracking();
        if (request.Kind.HasValue) query = query.Where(x => x.Kind == request.Kind.Value);
        if (request.IsActive.HasValue) query = query.Where(x => x.IsActive == request.IsActive.Value);
        var search = Clean(request.Search);
        if (search is not null) query = query.Where(x => x.NameAr.Contains(search) || x.Code.Contains(search));
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.Kind).ThenBy(x => x.SortOrder).ThenBy(x => x.NameAr)
            .Skip(page.Skip).Take(page.PageSize).Select(x => Map(x)).ToListAsync(ct);
        return new(items, page.Page, page.PageSize, total);
    }

    public async Task<FinancialCategoryResponse> CreateCategoryAsync(CreateFinancialCategoryRequest request, CancellationToken ct = default)
    {
        Require("cash.expense.category.manage");
        if (!Enum.IsDefined(request.Kind)) throw Validation("kind", "نوع التصنيف غير معروف.");
        var code = string.IsNullOrWhiteSpace(request.Code) ? await GenerateCategoryCodeAsync(request.Kind, ct) : NormalizeCode(request.Code);
        var name = Clean(request.NameAr) ?? throw Validation("nameAr", "اسم التصنيف مطلوب.");
        if (await db.FinancialCategories.AnyAsync(x => x.Kind == request.Kind && x.Code == code, ct))
            throw new ApplicationConflictException("كود التصنيف مستخدم بالفعل.");
        if (request.Kind == FinancialCategoryKind.Expense && request.IsOperatingResult)
            throw Validation("isOperatingResult", "المصروفات التشغيلية تصنف من نوع المستند ولا تحتاج هذا الاختيار.");
        var row = new FinancialCategory { Id = Guid.NewGuid(), Kind = request.Kind, Code = code, NameAr = name,
            IsOperatingResult = request.Kind == FinancialCategoryKind.OtherIncome && request.IsOperatingResult,
            SortOrder = request.SortOrder, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow };
        db.FinancialCategories.Add(row);
        audit.Record(new AuditEventData("FINANCIAL_CATEGORY_CREATED", "cash-financial", "category_create", "SUCCESS",
            ResourceType: "financial_category", ResourceId: row.Id.ToString(), After: AuditEvidence.Fields(("kind", row.Kind.ToString()), ("code", row.Code), ("nameAr", row.NameAr))));
        await db.SaveChangesAsync(ct);
        return Map(row);
    }

    public async Task<FinancialCategoryResponse> UpdateCategoryAsync(Guid id, UpdateFinancialCategoryRequest request, CancellationToken ct = default)
    {
        Require("cash.expense.category.manage");
        var row = await db.FinancialCategories.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("التصنيف غير موجود.");
        if (row.IsOperatingResult != (row.Kind == FinancialCategoryKind.OtherIncome && request.IsOperatingResult)
            && await db.FinancialDocuments.AnyAsync(x => x.CategoryId == id, ct))
            throw new ApplicationConflictException("تصنيف أثره على نتيجة التشغيل لا يتغير بعد ربطه بمستندات؛ أنشئ تصنيفًا جديدًا.");
        if (!request.IsActive && await db.FinancialDocuments.AnyAsync(x => x.CategoryId == id && x.Status != FinancialDocumentStatus.Draft, ct))
            throw new ApplicationConflictException("التصنيف مرتبط بمستند مرحل؛ أوقفه بدل حذفه.");
        if (!request.IsActive && await db.RecurringExpenseDefinitions.AnyAsync(x => x.CategoryId == id && x.IsActive, ct))
            throw new ApplicationConflictException("أوقف التذكيرات الدورية المرتبطة بالتصنيف أولًا.");
        if (row.IsSystem && row.IsActive && !request.IsActive && await db.RecurringExpenseDefinitions.AnyAsync(x => x.CategoryId == id && x.IsActive, ct))
            throw new ApplicationConflictException("أوقف التكرار المرتبط بالتصنيف أولًا.");
        var before = new { row.NameAr, row.IsActive, row.IsOperatingResult, row.SortOrder };
        row.NameAr = Clean(request.NameAr) ?? throw Validation("nameAr", "اسم التصنيف مطلوب.");
        row.IsActive = request.IsActive;
        row.IsOperatingResult = row.Kind == FinancialCategoryKind.OtherIncome && request.IsOperatingResult;
        row.SortOrder = request.SortOrder;
        row.UpdatedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("FINANCIAL_CATEGORY_UPDATED", "cash-financial", "category_update", "SUCCESS", ResourceType: "financial_category", ResourceId: id.ToString(), Before: AuditEvidence.Fields(("nameAr", before.NameAr), ("isActive", before.IsActive), ("isOperatingResult", before.IsOperatingResult), ("sortOrder", before.SortOrder)), After: AuditEvidence.Fields(("nameAr", row.NameAr), ("isActive", row.IsActive), ("isOperatingResult", row.IsOperatingResult), ("sortOrder", row.SortOrder))));
        await db.SaveChangesAsync(ct);
        return Map(row);
    }

    public async Task DeleteCategoryAsync(Guid id, CancellationToken ct = default)
    {
        Require("cash.expense.category.manage");
        var row = await db.FinancialCategories.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("التصنيف غير موجود.");
        if (row.IsSystem || await db.FinancialDocuments.AnyAsync(x => x.CategoryId == id, ct) || await db.RecurringExpenseDefinitions.AnyAsync(x => x.CategoryId == id, ct))
            throw new ApplicationConflictException("التصنيف مستخدم أو افتراضي؛ أوقفه بدل حذفه.");
        db.FinancialCategories.Remove(row);
        audit.Record(new AuditEventData("FINANCIAL_CATEGORY_DELETED", "cash-financial", "category_delete", "SUCCESS", ResourceType: "financial_category", ResourceId: id.ToString()));
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<FinancialDocumentResponse>> QueryDocumentsAsync(QueryFinancialDocumentsRequest request, CancellationToken ct = default)
    {
        Require("cash.summary.view");
        if (request.From.HasValue && request.To.HasValue && request.From > request.To) throw Validation("from", "بداية الفترة يجب أن تسبق نهايتها.");
        var page = request.ToPageRequest();
        var query = db.FinancialDocuments.AsNoTracking().AsQueryable();
        if (request.Kind.HasValue) query = query.Where(x => x.Kind == request.Kind.Value);
        if (request.Status.HasValue) query = query.Where(x => x.Status == request.Status.Value);
        if (request.CategoryId.HasValue) query = query.Where(x => x.CategoryId == request.CategoryId.Value);
        if (request.AccountId.HasValue) query = query.Where(x => x.AccountId == request.AccountId.Value);
        if (request.From.HasValue) query = query.Where(x => x.BusinessDate >= request.From.Value);
        if (request.To.HasValue) query = query.Where(x => x.BusinessDate <= request.To.Value);
        var search = Clean(request.Search);
        if (search is not null) query = query.Where(x => x.DocumentNumber.Contains(search) || x.Description.Contains(search) || (x.Beneficiary != null && x.Beneficiary.Contains(search)) || (x.SupportingDocumentReference != null && x.SupportingDocumentReference.Contains(search)));
        var count = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.BusinessDate).ThenByDescending(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        var categoryIds = rows.Select(x => x.CategoryId).Distinct().ToArray();
        var accountIds = rows.Select(x => x.AccountId).Distinct().ToArray();
        var categories = await db.FinancialCategories.AsNoTracking().Where(x => categoryIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var accounts = await db.FinancialAccounts.AsNoTracking().Where(x => accountIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var items = rows.Select(x => Map(x,
            categories.TryGetValue(x.CategoryId, out var category) ? category.NameAr : "تصنيف غير متاح",
            accounts.TryGetValue(x.AccountId, out var account) ? account.Name : "حساب غير متاح",
            categories.TryGetValue(x.CategoryId, out var c2) ? c2.Code : "",
            accounts.TryGetValue(x.AccountId, out var a2) ? a2.Type : FinancialAccountType.Other)).ToList();
        return new(items, page.Page, page.PageSize, count);
    }

    public async Task<FinancialDocumentResponse> CreateDocumentAsync(CreateFinancialDocumentRequest request, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(request.Kind)) throw Validation("kind", "نوع المستند المالي غير معروف.");
        Require(request.Kind == FinancialDocumentKind.Expense ? "cash.expense.record" : "cash.income.record");
        if (request.PostImmediately)
            Require(request.Kind == FinancialDocumentKind.Expense ? "cash.expense.post" : "cash.income.post");
        var amount = ParseMoney(request.AmountText, positive: true);
        var key = Clean(request.IdempotencyKey) ?? $"financial-document:{Guid.NewGuid():N}";
        var businessDate = request.BusinessDate ?? calendar.GetBusinessDate(clock.UtcNow);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
        var category = await ResolveCategoryAsync(request.Kind, request.CategoryId, request.CategoryCode, ct);
        var description = Clean(request.Description) ?? category.NameAr;
        var existing = await db.FinancialDocuments.SingleOrDefaultAsync(x => x.IdempotencyKey == key, ct);
        if (existing is not null)
        {
            if (existing.Kind != request.Kind || existing.CategoryId != category.Id || existing.AccountId != request.AccountId || existing.BusinessDate != businessDate || existing.Amount != amount)
                throw new ApplicationConflictException("مفتاح الطلب مستخدم ببيانات مختلفة.");
            await tx.CommitAsync(ct);
            return await MapAsync(existing, ct);
        }
        var account = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == request.AccountId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId), ct) ?? throw new ApplicationNotFoundException("الحساب غير موجود أو غير نشط.");
        if (request.EmployeeId.HasValue && !await db.Employees.AnyAsync(x => x.Id == request.EmployeeId, ct)) throw new ApplicationNotFoundException("الموظف غير موجود.");
        var kindPrefix = request.Kind == FinancialDocumentKind.Expense ? "EXP" : "INC";
        var now = clock.UtcNow;
        var row = new FinancialDocument { Id = Guid.NewGuid(), DocumentNumber = $"{kindPrefix}-{Guid.NewGuid():N}"[..24], Kind = request.Kind, CategoryId = category.Id, AccountId = account.Id, BusinessDate = businessDate, Amount = amount, AmountText = Format(amount), Description = description, Beneficiary = Clean(request.Beneficiary), EmployeeId = request.EmployeeId, SupportingDocumentReference = Clean(request.SupportingDocumentReference), IdempotencyKey = key, CreatedByUserId = user.UserId ?? throw new ApplicationForbiddenException(), CreatedAtUtc = now };
        db.FinancialDocuments.Add(row);
        if (request.PostImmediately)
            await PostRowAsync(row, category, account, ct);
        audit.Record(new AuditEventData(request.PostImmediately ? (row.Kind == FinancialDocumentKind.Expense ? "EXPENSE_POSTED" : "OTHER_INCOME_POSTED") : "FINANCIAL_DOCUMENT_CREATED", "cash-financial", request.PostImmediately ? "financial_document_post" : "financial_document_create", "SUCCESS", ResourceType: "financial_document", ResourceId: row.Id.ToString(), SourceReference: row.DocumentNumber,
            After: AuditEvidence.Fields(("kind", row.Kind.ToString()), ("amountText", row.AmountText), ("businessDate", row.BusinessDate), ("categoryId", row.CategoryId), ("categoryCode", category.Code), ("accountId", row.AccountId), ("accountType", account.Type.ToString()), ("status", row.Status.ToString()), ("movementId", row.MovementId))));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(row, category.NameAr, account.Name, category.Code, account.Type);
    }

    private async Task<FinancialCategory> ResolveCategoryAsync(FinancialDocumentKind kind, Guid? categoryId, string? categoryCode, CancellationToken ct)
    {
        var categoryKind = ToCategoryKind(kind);
        if (categoryId.HasValue)
            return await db.FinancialCategories.SingleOrDefaultAsync(x => x.Id == categoryId.Value && x.Kind == categoryKind && x.IsActive, ct)
                ?? throw new ApplicationConflictException("التصنيف غير متاح لنوع المستند.");
        var code = Clean(categoryCode)?.ToUpperInvariant()
            ?? throw Validation("categoryId", "اختر نوع المصروف.");
        return await db.FinancialCategories.SingleOrDefaultAsync(x => x.Code == code && x.Kind == categoryKind && x.IsActive, ct)
            ?? throw new ApplicationConflictException("نوع المصروف غير متاح.");
    }

    private async Task<string> GenerateCategoryCodeAsync(FinancialCategoryKind kind, CancellationToken ct)
    {
        var prefix = kind == FinancialCategoryKind.Expense ? "EXP" : "INC";
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var code = $"{prefix}-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
            if (!await db.FinancialCategories.AnyAsync(x => x.Kind == kind && x.Code == code, ct)) return code;
        }
        throw new ApplicationConflictException("تعذر إنشاء كود تلقائي للتصنيف؛ جرّب مرة أخرى.");
    }

    // Shared posting body: movement + status, caller owns transaction/audit/save.
    private async Task PostRowAsync(FinancialDocument row, FinancialCategory category, FinancialAccount account, CancellationToken ct)
    {
        var movementId = Guid.NewGuid();
        var signedAmount = row.Kind == FinancialDocumentKind.Expense ? -row.Amount : row.Amount;
        var movement = new AccountMovement { Id = movementId, AccountId = account.Id, Account = account, MovementType = row.Kind == FinancialDocumentKind.Expense ? FinancialMovementType.Expense : FinancialMovementType.OtherIncome, Amount = signedAmount, AmountText = Format(signedAmount), SourceModule = "CashFinancial", SourceDocumentId = "FD:" + row.Id.ToString("N"), IdempotencyKey = "financial-document:" + row.Id.ToString("N"), Reason = row.Description, OperatorReference = row.SupportingDocumentReference, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, BusinessDate = row.BusinessDate, ClassificationCode = category.Code };
        movement.CashierShiftId = await ResolveCashierShiftAsync(account, ct);
        db.AccountMovements.Add(movement);
        row.Status = FinancialDocumentStatus.Posted;
        row.MovementId = movementId;
        row.PostedByUserId = user.UserId ?? throw new ApplicationForbiddenException();
        row.PostedAtUtc = clock.UtcNow;
    }

    public async Task<FinancialDocumentResponse> UpdateDraftAsync(Guid id, UpdateFinancialDocumentRequest request, CancellationToken ct = default)
    {
        var row = await db.FinancialDocuments.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("المستند المالي غير موجود.");
        Require(row.Kind == FinancialDocumentKind.Expense ? "cash.expense.record" : "cash.income.record");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM financial_documents WHERE id = {id} FOR UPDATE", ct);
        row = await db.FinancialDocuments.SingleAsync(x => x.Id == id, ct);
        if (row.Status != FinancialDocumentStatus.Draft) throw new ApplicationConflictException("المستند المرحل لا يتعدل؛ استخدم العكس المسبب.");
        var amount = ParseMoney(request.AmountText, positive: true);
        var category = await ResolveCategoryAsync(row.Kind, request.CategoryId ?? row.CategoryId, request.CategoryCode, ct);
        var account = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == request.AccountId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId), ct) ?? throw new ApplicationNotFoundException("الحساب غير موجود أو غير نشط.");
        if (request.EmployeeId.HasValue && !await db.Employees.AnyAsync(x => x.Id == request.EmployeeId, ct)) throw new ApplicationNotFoundException("الموظف غير موجود.");
        row.CategoryId = category.Id;
        row.AccountId = account.Id;
        row.BusinessDate = request.BusinessDate ?? row.BusinessDate;
        row.Amount = amount;
        row.AmountText = Format(amount);
        row.Description = Clean(request.Description) ?? category.NameAr;
        row.Beneficiary = Clean(request.Beneficiary);
        row.EmployeeId = request.EmployeeId;
        row.SupportingDocumentReference = Clean(request.SupportingDocumentReference);
        audit.Record(new AuditEventData("FINANCIAL_DRAFT_UPDATED", "cash-financial", "financial_document_update", "SUCCESS", ResourceType: "financial_document", ResourceId: row.Id.ToString(), SourceReference: row.DocumentNumber, After: AuditEvidence.Fields(("kind", row.Kind.ToString()), ("amountText", row.AmountText), ("businessDate", row.BusinessDate), ("categoryId", row.CategoryId), ("accountId", row.AccountId))));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(row, category.NameAr, account.Name, category.Code, account.Type);
    }

    public async Task<FinancialDocumentResponse> PostDocumentAsync(Guid id, CancellationToken ct = default)
    {
        var row = await db.FinancialDocuments.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("المستند المالي غير موجود.");
        Require(row.Kind == FinancialDocumentKind.Expense ? "cash.expense.post" : "cash.income.post");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM financial_documents WHERE id = {id} FOR UPDATE", ct);
        row = await db.FinancialDocuments.SingleAsync(x => x.Id == id, ct);
        if (row.Status == FinancialDocumentStatus.Posted) { await tx.CommitAsync(ct); return await MapAsync(row, ct); }
        if (row.Status != FinancialDocumentStatus.Draft) throw new ApplicationConflictException("لا يمكن ترحيل المستند في حالته الحالية.");
        var account = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == row.AccountId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId), ct) ?? throw new ApplicationConflictException("الحساب لم يعد متاحًا للترحيل.");
        var category = await db.FinancialCategories.SingleOrDefaultAsync(x => x.Id == row.CategoryId && x.IsActive, ct) ?? throw new ApplicationConflictException("التصنيف لم يعد نشطًا.");
        await PostRowAsync(row, category, account, ct);
        var movementId = row.MovementId!.Value;
        audit.Record(new AuditEventData(row.Kind == FinancialDocumentKind.Expense ? "EXPENSE_POSTED" : "OTHER_INCOME_POSTED", "cash-financial", "financial_document_post", "SUCCESS", ResourceType: "financial_document", ResourceId: row.Id.ToString(), SourceReference: row.DocumentNumber, After: AuditEvidence.Fields(("movementId", movementId), ("amountText", row.AmountText), ("businessDate", row.BusinessDate), ("category", category.Code))));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Map(row, category.NameAr, account.Name, category.Code, account.Type);
    }

    public async Task<FinancialDocumentResponse> ReverseDocumentAsync(Guid id, ReverseFinancialDocumentRequest request, CancellationToken ct = default)
    {
        var row = await db.FinancialDocuments.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("المستند المالي غير موجود.");
        Require(row.Kind == FinancialDocumentKind.Expense ? "cash.expense.reverse" : "cash.income.reverse");
        var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب العكس مطلوب.");
        var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح العكس مطلوب.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM financial_documents WHERE id = {id} FOR UPDATE", ct);
        row = await db.FinancialDocuments.SingleAsync(x => x.Id == id, ct);
        if (row.Status == FinancialDocumentStatus.Reversed)
        {
            if (row.ReversalIdempotencyKey != key || row.ReversalReason != reason) throw new ApplicationConflictException("المستند معكوس بمفتاح أو سبب مختلف.");
            await tx.CommitAsync(ct);
            return await MapAsync(row, ct);
        }
        if (row.Status != FinancialDocumentStatus.Posted || !row.MovementId.HasValue) throw new ApplicationConflictException("لا يمكن عكس مستند غير مرحل.");
        var original = await db.AccountMovements.SingleAsync(x => x.Id == row.MovementId.Value, ct);
        if (await db.AccountMovements.AnyAsync(x => x.ReversesMovementId == original.Id, ct)) throw new ApplicationConflictException("أثر المستند المالي معكوس بالفعل.");
        var reversalId = Guid.NewGuid();
        var originalAccount = await db.FinancialAccounts.SingleAsync(x => x.Id == original.AccountId, ct);
        var reversal = new AccountMovement { Id = reversalId, AccountId = original.AccountId, MovementType = FinancialMovementType.Reversal, Amount = -original.Amount, AmountText = Format(-original.Amount), SourceModule = "CashFinancial", SourceDocumentId = "FD:" + row.Id.ToString("N"), IdempotencyKey = key, ReversesMovementId = original.Id, Reason = reason, ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = clock.UtcNow, BusinessDate = calendar.GetBusinessDate(clock.UtcNow), ClassificationCode = "REVERSAL" };
        reversal.CashierShiftId = await ResolveCashierShiftAsync(originalAccount, ct);
        db.AccountMovements.Add(reversal);
        row.Status = FinancialDocumentStatus.Reversed;
        row.ReversalMovementId = reversalId;
        row.ReversalIdempotencyKey = key;
        row.ReversalReason = reason;
        row.ReversedByUserId = user.UserId;
        row.ReversedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("FINANCIAL_DOCUMENT_REVERSED", "cash-financial", "financial_document_reverse", "SUCCESS", ResourceType: "financial_document", ResourceId: row.Id.ToString(), SourceReference: row.DocumentNumber, Reason: reason, After: AuditEvidence.Fields(("originalMovementId", original.Id), ("reversalMovementId", reversalId))));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await MapAsync(row, ct);
    }

    public async Task<IReadOnlyList<RecurringExpenseResponse>> QueryRecurringExpensesAsync(CancellationToken ct = default)
    {
        Require("cash.summary.view");
        var rows = await db.RecurringExpenseDefinitions.AsNoTracking().OrderByDescending(x => x.IsActive).ThenBy(x => x.Name).Take(200).ToListAsync(ct);
        var ids = rows.Select(x => x.CategoryId).Distinct().ToArray();
        var names = await db.FinancialCategories.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        return rows.Select(x => Map(x, names.GetValueOrDefault(x.CategoryId, "تصنيف غير متاح"))).ToList();
    }

    public async Task<RecurringExpenseResponse> CreateRecurringExpenseAsync(CreateRecurringExpenseRequest request, CancellationToken ct = default)
    {
        Require("cash.recurring.manage");
        if (!Enum.IsDefined(request.Cadence)) throw Validation("cadence", "دورية التذكير غير مدعومة.");
        if (request.Cadence == RecurringExpenseCadence.Weekly && request.DueDay > 7) throw Validation("dueDay", "يوم الأسبوع يجب أن يكون من 1 إلى 7.");
        var name = Clean(request.Name) ?? throw Validation("name", "اسم التذكير مطلوب.");
        var category = await db.FinancialCategories.SingleOrDefaultAsync(x => x.Id == request.CategoryId && x.Kind == FinancialCategoryKind.Expense && x.IsActive, ct) ?? throw new ApplicationConflictException("اختر تصنيف مصروف نشط.");
        if (request.EndsOn.HasValue && request.EndsOn.Value < request.StartsOn) throw Validation("endsOn", "تاريخ النهاية يسبق البداية.");
        decimal? amount = request.ExpectedAmountText is null ? null : ParseMoney(request.ExpectedAmountText, positive: true);
        if (request.SuggestedAccountId.HasValue && !await db.FinancialAccounts.AnyAsync(x => x.Id == request.SuggestedAccountId && x.IsActive, ct)) throw new ApplicationNotFoundException("الحساب المقترح غير موجود أو غير نشط.");
        var now = clock.UtcNow;
        var row = new RecurringExpenseDefinition { Id = Guid.NewGuid(), Name = name, CategoryId = category.Id, SuggestedAccountId = request.SuggestedAccountId, ExpectedAmount = amount, ExpectedAmountText = amount.HasValue ? Format(amount.Value) : null, Cadence = request.Cadence, DueDay = request.DueDay, StartsOn = request.StartsOn, EndsOn = request.EndsOn, CreatedByUserId = user.UserId ?? throw new ApplicationForbiddenException(), CreatedAtUtc = now, UpdatedAtUtc = now };
        db.RecurringExpenseDefinitions.Add(row);
        audit.Record(new AuditEventData("RECURRING_EXPENSE_CREATED", "cash-financial", "recurring_expense_create", "SUCCESS", ResourceType: "recurring_expense", ResourceId: row.Id.ToString(), After: AuditEvidence.Fields(("name", row.Name), ("cadence", row.Cadence.ToString()), ("categoryId", row.CategoryId))));
        await db.SaveChangesAsync(ct);
        return Map(row, category.NameAr);
    }

    public async Task<RecurringExpenseResponse> SetRecurringExpenseActiveAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        Require("cash.recurring.manage");
        var row = await db.RecurringExpenseDefinitions.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new ApplicationNotFoundException("التذكير غير موجود.");
        row.IsActive = isActive;
        row.UpdatedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("RECURRING_EXPENSE_STATUS_CHANGED", "cash-financial", "recurring_expense_status", "SUCCESS", ResourceType: "recurring_expense", ResourceId: id.ToString(), After: AuditEvidence.Fields(("isActive", isActive))));
        await db.SaveChangesAsync(ct);
        var category = await db.FinancialCategories.AsNoTracking().SingleAsync(x => x.Id == row.CategoryId, ct);
        return Map(row, category.NameAr);
    }

    public async Task<IReadOnlyList<RecurringExpenseOccurrenceResponse>> GenerateRecurringRemindersAsync(DateOnly throughDate, CancellationToken ct = default)
    {
        Require("cash.recurring.manage");
        if (throughDate > calendar.GetBusinessDate(clock.UtcNow)) throw Validation("throughDate", "التذكيرات تُنشأ حتى تاريخ الصيدلية الحالي فقط.");
        var definitions = await db.RecurringExpenseDefinitions.Where(x => x.IsActive && x.StartsOn <= throughDate).OrderBy(x => x.Id).ToListAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore-recurring-expense-reminders', 0))", ct);
        var added = new List<RecurringExpenseOccurrence>();
        foreach (var definition in definitions)
        {
            foreach (var (period, dueDate) in DuePeriods(definition, throughDate))
            {
                if (await db.RecurringExpenseOccurrences.AnyAsync(x => x.DefinitionId == definition.Id && x.PeriodKey == period, ct)) continue;
                var occurrence = new RecurringExpenseOccurrence { Id = Guid.NewGuid(), DefinitionId = definition.Id, PeriodKey = period, DueDate = dueDate, Status = RecurringExpenseOccurrenceStatus.Due, CreatedAtUtc = clock.UtcNow };
                db.RecurringExpenseOccurrences.Add(occurrence);
                added.Add(occurrence);
            }
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var all = await db.RecurringExpenseOccurrences.AsNoTracking().Where(x => x.Status == RecurringExpenseOccurrenceStatus.Due || x.CreatedAtUtc >= clock.UtcNow.AddDays(-2)).OrderBy(x => x.DueDate).Take(300).ToListAsync(ct);
        var defIds = all.Select(x => x.DefinitionId).Distinct().ToArray();
        var definitionMap = await db.RecurringExpenseDefinitions.AsNoTracking().Where(x => defIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        return all.Select(x => { var d = definitionMap[x.DefinitionId]; return new RecurringExpenseOccurrenceResponse(x.Id, d.Id, d.Name, x.PeriodKey, x.DueDate, x.Status, x.FinancialDocumentId, d.ExpectedAmountText); }).ToList();
    }

    public async Task<FinancialDocumentResponse> CreateDraftFromOccurrenceAsync(Guid occurrenceId, Guid accountId, string? amountText, CancellationToken ct = default)
    {
        Require("cash.expense.record");
        var occurrence = await db.RecurringExpenseOccurrences.SingleOrDefaultAsync(x => x.Id == occurrenceId, ct) ?? throw new ApplicationNotFoundException("التذكير غير موجود.");
        var definition = await db.RecurringExpenseDefinitions.SingleAsync(x => x.Id == occurrence.DefinitionId, ct);
        if (occurrence.FinancialDocumentId.HasValue) return await MapAsync(await db.FinancialDocuments.SingleAsync(x => x.Id == occurrence.FinancialDocumentId, ct), ct);
        var amount = Clean(amountText) ?? definition.ExpectedAmountText ?? throw new ApplicationConflictException("أدخل مبلغ المصروف الفعلي عند إنشاء المسودة.");
        var account = await db.FinancialAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == accountId && x.IsActive, ct) ?? throw new ApplicationNotFoundException("الحساب غير موجود أو غير نشط.");
        var key = $"recurring-expense:{definition.Id:N}:{occurrence.PeriodKey}";
        var row = new FinancialDocument { Id = Guid.NewGuid(), DocumentNumber = $"EXP-{Guid.NewGuid():N}"[..24], Kind = FinancialDocumentKind.Expense, CategoryId = definition.CategoryId, AccountId = account.Id, BusinessDate = occurrence.DueDate, Amount = ParseMoney(amount, true), AmountText = amount, Description = definition.Name, IdempotencyKey = key, Status = FinancialDocumentStatus.Draft, CreatedByUserId = user.UserId ?? throw new ApplicationForbiddenException(), CreatedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM recurring_expense_occurrences WHERE id = {occurrenceId} FOR UPDATE", ct);
        occurrence = await db.RecurringExpenseOccurrences.SingleAsync(x => x.Id == occurrenceId, ct);
        if (occurrence.FinancialDocumentId.HasValue) { await tx.CommitAsync(ct); return await MapAsync(await db.FinancialDocuments.SingleAsync(x => x.Id == occurrence.FinancialDocumentId, ct), ct); }
        db.FinancialDocuments.Add(row);
        occurrence.Status = RecurringExpenseOccurrenceStatus.DraftCreated;
        occurrence.FinancialDocumentId = row.Id;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var category = await db.FinancialCategories.AsNoTracking().SingleAsync(x => x.Id == row.CategoryId, ct);
        return Map(row, category.NameAr, account.Name);
    }

    private IEnumerable<(string Period, DateOnly DueDate)> DuePeriods(RecurringExpenseDefinition definition, DateOnly through)
    {
        if (definition.Cadence == RecurringExpenseCadence.Monthly)
        {
            var cursor = new DateOnly(definition.StartsOn.Year, definition.StartsOn.Month, 1);
            var last = new DateOnly(through.Year, through.Month, 1);
            while (cursor <= last)
            {
                var due = new DateOnly(cursor.Year, cursor.Month, Math.Min(definition.DueDay, DateTime.DaysInMonth(cursor.Year, cursor.Month)));
                if (due >= definition.StartsOn && due <= through && (!definition.EndsOn.HasValue || due <= definition.EndsOn.Value)) yield return ($"{cursor:yyyy-MM}", due);
                cursor = cursor.AddMonths(1);
            }
        }
        else
        {
            var cursor = definition.StartsOn;
            var wanted = (DayOfWeek)(definition.DueDay % 7);
            cursor = cursor.AddDays(((int)wanted - (int)cursor.DayOfWeek + 7) % 7);
            while (cursor <= through)
            {
                if (!definition.EndsOn.HasValue || cursor <= definition.EndsOn.Value)
                {
                    var week = ISOWeek.GetWeekOfYear(cursor.ToDateTime(TimeOnly.MinValue));
                    var year = ISOWeek.GetYear(cursor.ToDateTime(TimeOnly.MinValue));
                    yield return ($"{year}-W{week:00}", cursor);
                }
                cursor = cursor.AddDays(7);
            }
        }
    }

    private async Task<FinancialDocumentResponse> MapAsync(FinancialDocument row, CancellationToken ct)
    {
        var category = await db.FinancialCategories.AsNoTracking().SingleOrDefaultAsync(x => x.Id == row.CategoryId, ct);
        var account = await db.FinancialAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == row.AccountId, ct);
        return Map(row, category?.NameAr ?? "تصنيف غير متاح", account?.Name ?? "حساب غير متاح", category?.Code ?? "", account?.Type ?? FinancialAccountType.Other);
    }

    private static FinancialCategoryResponse Map(FinancialCategory x) => new(x.Id, x.Kind, x.Code, x.NameAr, x.IsActive, x.IsSystem, x.IsOperatingResult, x.SortOrder);
    private static RecurringExpenseResponse Map(RecurringExpenseDefinition x, string category) => new(x.Id, x.Name, x.CategoryId, category, x.SuggestedAccountId, x.ExpectedAmountText, x.Cadence, x.DueDay, x.StartsOn, x.EndsOn, x.IsActive);
    private static FinancialDocumentResponse Map(FinancialDocument x, string category, string account, string categoryCode = "", FinancialAccountType accountType = FinancialAccountType.Other) => new(x.Id, x.DocumentNumber, x.Kind, x.CategoryId, category, x.AccountId, account, x.BusinessDate, x.AmountText, x.Description, x.Beneficiary, x.EmployeeId, x.SupportingDocumentReference, x.Status, x.MovementId, x.ReversalMovementId, x.IdempotencyKey, x.CreatedByUserId, x.PostedByUserId, x.CreatedAtUtc, x.PostedAtUtc, x.ReversalReason, categoryCode, accountType.ToString(), CashFinancialService.TypeLabelAr(accountType));
    private static FinancialCategoryKind ToCategoryKind(FinancialDocumentKind kind) => kind == FinancialDocumentKind.Expense ? FinancialCategoryKind.Expense : FinancialCategoryKind.OtherIncome;
    private static string NormalizeCode(string raw) { var code = Clean(raw)?.ToUpperInvariant() ?? throw Validation("code", "كود التصنيف مطلوب."); if (code.Length > 80 || code.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))) throw Validation("code", "استخدم حروفًا إنجليزية أو أرقامًا أو شرطة فقط في الكود."); return code; }
    private static decimal ParseMoney(string text, bool positive) { if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) || (positive ? value <= 0 : value < 0) || decimal.GetBits(value)[3] >> 16 > 4) throw Validation("amountText", "المبلغ غير صالح؛ حتى 4 منازل عشرية فقط."); return value; }
    private static string Format(decimal amount) => amount.ToString("0.####", CultureInfo.InvariantCulture);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private async Task<Guid?> ResolveCashierShiftAsync(FinancialAccount account, CancellationToken ct)
    {
        if (account.Type != FinancialAccountType.CashDrawer) return null;
        var active = await db.CashierShifts.Where(x => x.AccountId == account.Id && x.CashierUserId == user.UserId && x.Status == CashierShiftStatus.Open).Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);
        if (active is null && account.RequireCashierShift) throw new ApplicationBlockedException("يلزم فتح وردية على درج النقدية قبل تسجيل الحركة.", ["CASHIER-SHIFT-REQUIRED"]);
        return active;
    }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
}
