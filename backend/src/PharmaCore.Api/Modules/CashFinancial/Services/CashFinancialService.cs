using System.Globalization;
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

namespace PharmaCore.Api.Modules.CashFinancial.Services;

public sealed class CashFinancialService(PharmaCoreDbContext db, ICurrentUserContext user, IAuditService audit, IClock clock) : ICashFinancialService
{
    public async Task<CheckoutFinancialContext> GetCheckoutContextAsync(Guid storeLocationId, CancellationToken cancellationToken = default)
    {
        var accounts = await db.FinancialAccounts.AsNoTracking().Where(x => x.StoreLocationId == storeLocationId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId) && (x.Type != FinancialAccountType.CashDrawer || x.IsDefault)).OrderBy(x => x.Type).ThenBy(x => x.Name).Select(x => new CheckoutAccountOption(x.Id, x.Type, x.Name, x.ExternalReferenceMasked, x.IsDefault)).ToListAsync(cancellationToken);
        return new CheckoutFinancialContext(accounts, "EGP", "المبالغ المالية تقبل حتى 4 منازل عشرية، ولا يتم التقريب تلقائيًا.");
    }

    public async Task<PagedResult<FinancialAccountResponse>> QueryAccountsAsync(Guid? storeLocationId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("cash.balances.view"); var p = new PageRequest(page, pageSize); var query = db.FinancialAccounts.AsNoTracking(); if (storeLocationId.HasValue) query = query.Where(x => x.StoreLocationId == storeLocationId.Value); var total = await query.CountAsync(cancellationToken); var items = await query.OrderBy(x => x.StoreLocationId).ThenBy(x => x.Type).ThenBy(x => x.Name).Skip(p.Skip).Take(p.PageSize).ToListAsync(cancellationToken); var ids = items.Select(x => x.Id).ToArray(); var balances = await db.AccountMovements.AsNoTracking().Where(x => ids.Contains(x.AccountId)).GroupBy(x => x.AccountId).Select(g => new { g.Key, Balance = g.Sum(x => x.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Balance, cancellationToken); var tokens = await db.FinancialAccounts.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") }).ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken); return new PagedResult<FinancialAccountResponse>(items.Select(x => Map(x, balances.GetValueOrDefault(x.Id), tokens.GetValueOrDefault(x.Id))).ToList(), p.Page, p.PageSize, total);
    }

    public async Task<FinancialAccountResponse> CreateAccountAsync(CreateFinancialAccountRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.movement.record"); _ = await db.StoreLocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود."); var name = Clean(request.Name) ?? throw Validation("name", "اسم الحساب مطلوب."); if (await db.FinancialAccounts.AnyAsync(x => x.StoreLocationId == request.StoreLocationId && x.Type == request.Type && x.Name == name, cancellationToken)) throw new ApplicationConflictException("اسم الحساب مستخدم في نفس النوع والمخزن."); await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken); if (request.IsDefault) { var old = await db.FinancialAccounts.Where(x => x.StoreLocationId == request.StoreLocationId && x.Type == request.Type && x.IsDefault).ToListAsync(cancellationToken); foreach (var x in old) x.IsDefault = false; } var now = clock.UtcNow; var entity = new FinancialAccount { Id = Guid.NewGuid(), StoreLocationId = request.StoreLocationId, Type = request.Type, Name = name, ExternalReferenceMasked = Clean(request.ExternalReferenceMasked), IsDefault = request.IsDefault, AssignedUserId = request.AssignedUserId, CreatedAtUtc = now, UpdatedAtUtc = now, CreatedByUserId = user.UserId }; db.FinancialAccounts.Add(entity); audit.Record(new AuditEventData("CASH_ACCOUNT_CREATED", "cash-financial", "account_create", "SUCCESS", ResourceType: "financial_account", ResourceId: entity.Id.ToString(), After: AuditEvidence.Fields(("storeLocationId", entity.StoreLocationId), ("type", entity.Type.ToString()), ("name", entity.Name), ("isDefault", entity.IsDefault), ("externalReferenceMasked", entity.ExternalReferenceMasked)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return Map(entity, 0m, db.Entry(entity).Property<uint>("xmin").CurrentValue);
    }

    public async Task<FinancialAccountResponse> UpdateAccountAsync(Guid accountId, UpdateFinancialAccountRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.movement.record"); var entity = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == accountId, cancellationToken) ?? throw new ApplicationNotFoundException("الحساب المالي غير موجود."); db.Entry(entity).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken; if (request.IsDefault == true) { var old = await db.FinancialAccounts.Where(x => x.StoreLocationId == entity.StoreLocationId && x.Type == entity.Type && x.IsDefault && x.Id != entity.Id).ToListAsync(cancellationToken); foreach (var x in old) x.IsDefault = false; } entity.Name = Clean(request.Name) ?? throw Validation("name", "اسم الحساب مطلوب."); entity.IsActive = request.IsActive ?? entity.IsActive; entity.IsDefault = request.IsDefault ?? entity.IsDefault; entity.AssignedUserId = request.AssignedUserId; entity.UpdatedAtUtc = clock.UtcNow; try { await db.SaveChangesAsync(cancellationToken); } catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("الحساب اتعدل من مستخدم آخر. أعد تحميله."); } return Map(entity, await db.AccountMovements.Where(x => x.AccountId == entity.Id).SumAsync(x => x.Amount, cancellationToken), db.Entry(entity).Property<uint>("xmin").CurrentValue);
    }

    public async Task<PagedResult<AccountMovementResponse>> QueryMovementsAsync(Guid? accountId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("cash.summary.view");
        var request = new PageRequest(page, pageSize);
        var query = db.AccountMovements.AsNoTracking().AsQueryable();
        if (accountId.HasValue) query = query.Where(x => x.AccountId == accountId.Value);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Skip(request.Skip).Take(request.PageSize).Select(x => new AccountMovementResponse(x.Id, x.AccountId, x.MovementType, x.AmountText, x.SourceModule, x.SourceDocumentId, x.SourceLineId, x.ExternalReconciliationStatus, x.CreatedAtUtc)).ToListAsync(cancellationToken);
        return new PagedResult<AccountMovementResponse>(items, request.Page, request.PageSize, total);
    }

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
        if (request.CashReceivedText is not null)
        {
            if (cashRows.Count != 1) throw new ApplicationConflictException("المبلغ المستلم يُستخدم فقط مع تحصيل نقدي واحد.");
            var received = ParseNonNegativeMoney(request.CashReceivedText, "cashReceivedText");
            if (received < cashRows[0].Amount) throw new ApplicationConflictException("المبلغ المستلم أقل من قيمة التحصيل النقدي؛ لم تتحول العملية إلى آجل.");
            change = received - cashRows[0].Amount;
        }
        IDbContextTransaction? owned = null; if (db.Database.CurrentTransaction is null) owned = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var existing = await db.AccountMovements.Where(x => x.SourceModule == "Sales" && x.SourceDocumentId == request.SaleId.ToString()).OrderBy(x => x.Id).ToListAsync(cancellationToken);
            var existingReceivable = await db.CustomerReceivables.SingleOrDefaultAsync(x => x.SourceDocumentId == request.SaleId.ToString(), cancellationToken);
            if (existing.Count > 0 || existingReceivable is not null)
            {
                if (existing.Count + (existingReceivable is null ? 0 : 1) != parsed.Count) throw new ApplicationConflictException("نتيجة التسوية موجودة بمحتوى مختلف.");
                await (owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask); return BuildResult(existing, existingReceivable);
            }
            var movementIds = new List<Guid>(); decimal credit = 0m; decimal collected = 0m; var accountRows = new List<(FinancialAccount Account, SaleSettlementAllocation Allocation, decimal Amount, int Index)>();
            foreach (var item in parsed)
            {
                FinancialAccount? account = null;
                if (item.Allocation.Method == SaleTenderMethod.CashDrawer && item.Allocation.AccountId.HasValue) throw new ApplicationBlockedException("البيع النقدي يستخدم درج النقدية الافتراضي فقط.", ["CASH-DEFAULT-ONLY"]);
                if (item.Allocation.Method != SaleTenderMethod.Credit) account = await ResolveAccountAsync(request.StoreLocationId, ToAccountType(item.Allocation.Method), item.Allocation.Method == SaleTenderMethod.CashDrawer ? null : item.Allocation.AccountId, cancellationToken);
                if (account is not null) accountRows.Add((account, item.Allocation, item.Amount, item.Index));
                if (item.Allocation.Method == SaleTenderMethod.Credit) credit += item.Amount; else collected += item.Amount;
            }
            if (credit > 0m)
            {
                if (!request.CustomerId.HasValue) throw new ApplicationBlockedException("البيع الآجل يحتاج عميلًا مسجلًا ومؤهلًا.", ["CUSTOMER-CREDIT-REQUIRED"]);
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM customers WHERE id = {request.CustomerId.Value} FOR UPDATE", cancellationToken);
                var customer = await db.Customers.SingleOrDefaultAsync(x => x.Id == request.CustomerId.Value, cancellationToken) ?? throw new ApplicationNotFoundException("العميل غير موجود."); if (!customer.IsActive || !customer.CreditEligible || !customer.CreditLimit.HasValue) throw new ApplicationBlockedException("العميل غير مؤهل للبيع الآجل أو لا يملك حد ائتمان معتمدًا.", ["CUSTOMER-CREDIT-BLOCKED"]); var prior = await db.CustomerReceivables.Where(x => x.CustomerId == customer.Id).SumAsync(x => x.OutstandingAmount, cancellationToken); if (prior + credit > customer.CreditLimit.Value) throw new ApplicationBlockedException("البيع سيتجاوز حد ائتمان العميل.", ["CUSTOMER-CREDIT-LIMIT"]);
            }
            var now = clock.UtcNow; foreach (var row in accountRows) { var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = row.Account.Id, MovementType = FinancialMovementType.SaleTender, Amount = row.Amount, AmountText = row.Amount.ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "Sales", SourceDocumentId = request.SaleId.ToString(), SourceLineId = row.Index.ToString(CultureInfo.InvariantCulture), IdempotencyKey = $"{request.IdempotencyKey.Trim()}:{row.Index}", OperatorReference = Clean(row.Allocation.OperatorReference), ExternalReconciliationStatus = row.Allocation.Method == SaleTenderMethod.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = now, Account = row.Account }; db.AccountMovements.Add(movement); movementIds.Add(movement.Id); }
            Guid? receivableId = null; if (credit > 0m) { var receivable = new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = request.CustomerId!.Value, SourceDocumentId = request.SaleId.ToString(), OriginalAmount = credit, OutstandingAmount = credit, OriginalAmountText = credit.ToString("0.####", CultureInfo.InvariantCulture), OutstandingAmountText = credit.ToString("0.####", CultureInfo.InvariantCulture), IdempotencyKey = $"{request.IdempotencyKey.Trim()}:credit", CreatedAtUtc = now, UpdatedAtUtc = now }; db.CustomerReceivables.Add(receivable); receivableId = receivable.Id; }
            audit.Record(new AuditEventData("CASH_SALE_SETTLEMENT_POSTED", "cash-financial", "sale_settlement_post", "SUCCESS", ResourceType: "sale", ResourceId: request.SaleId.ToString(), SourceReference: $"Sales:{request.SaleId}", After: AuditEvidence.Fields(("movementCount", movementIds.Count), ("collectedText", collected.ToString("0.####", CultureInfo.InvariantCulture)), ("creditText", credit.ToString("0.####", CultureInfo.InvariantCulture)), ("manualDigitalTransfer", parsed.Any(x => x.Allocation.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet)))));
            await db.SaveChangesAsync(cancellationToken); if (owned is not null) await owned.CommitAsync(cancellationToken); return new SaleSettlementResult(movementIds, receivableId, collected.ToString("0.####", CultureInfo.InvariantCulture), credit.ToString("0.####", CultureInfo.InvariantCulture), change.ToString("0.####", CultureInfo.InvariantCulture), parsed.Any(x => x.Allocation.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet) ? "OPERATOR_ATTESTED" : "NOT_APPLICABLE");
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
            var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account?.Id ?? Guid.Empty, MovementType = FinancialMovementType.SaleRefund, Amount = -amount, AmountText = (-amount).ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "Sales", SourceDocumentId = request.SaleId.ToString(), SourceLineId = request.ReturnId.ToString(), IdempotencyKey = key, ExternalReconciliationStatus = request.Method is SaleTenderMethod.InstaPay or SaleTenderMethod.Wallet ? ExternalReconciliationStatus.OperatorAttested : ExternalReconciliationStatus.NotApplicable, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Account = account! };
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
        var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, MovementType = FinancialMovementType.CustomerCollection, Amount = amount, AmountText = amount.ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = "CUSTOMER:" + request.CustomerId, SourceLineId = null, IdempotencyKey = key, OperatorReference = Clean(request.OperatorReference), ExternalReconciliationStatus = request.Method == FinancialAccountType.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow, Account = account };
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

    private async Task<FinancialAccount> ResolveAccountAsync(Guid storeId, FinancialAccountType type, Guid? accountId, CancellationToken cancellationToken, bool allowStoreFromAccount = false)
    {
        IQueryable<FinancialAccount> query = db.FinancialAccounts.Where(x => x.StoreLocationId == storeId); if (accountId.HasValue) query = query.Where(x => x.Id == accountId.Value); query = query.Where(x => x.Type == type && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId)); var accounts = await query.OrderBy(x => x.Name).ToListAsync(cancellationToken); if (accounts.Count == 0) throw new ApplicationBlockedException("لا يوجد حساب مالي نشط ومصرح به لطريقة الدفع المختارة.", ["CASH-ACCOUNT-MISSING"]); if (accountId is null) { var defaults = accounts.Where(x => x.IsDefault).ToList(); if (defaults.Count != 1) throw new ApplicationBlockedException("لا يوجد حساب افتراضي وحيد لطريقة الدفع في هذا المخزن.", ["CASH-DEFAULT-AMBIGUOUS"]); return defaults[0]; } var result = accounts.SingleOrDefault(); return result ?? throw new ApplicationForbiddenException("الحساب المالي المختار غير مصرح به لهذا المستخدم.");
    }

    private static FinancialAccountType ToAccountType(SaleTenderMethod method) => method switch { SaleTenderMethod.CashDrawer => FinancialAccountType.CashDrawer, SaleTenderMethod.InstaPay => FinancialAccountType.InstaPay, SaleTenderMethod.Wallet => FinancialAccountType.Wallet, _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["allocations"] = ["طريقة الائتمان لا تحتاج حساب تحصيل."] }) };
    private static SaleSettlementResult BuildResult(IReadOnlyList<AccountMovement> movements, CustomerReceivable? receivable) => new(movements.Select(x => x.Id).ToList(), receivable?.Id, movements.Where(x => x.ExternalReconciliationStatus == ExternalReconciliationStatus.NotApplicable).Sum(x => x.Amount).ToString("0.####", CultureInfo.InvariantCulture), receivable?.OriginalAmountText ?? "0", "0", movements.Any(x => x.ExternalReconciliationStatus == ExternalReconciliationStatus.OperatorAttested) ? "OPERATOR_ATTESTED" : "NOT_APPLICABLE", receivable is not null || movements.Count > 0 ? "POSTED" : "PENDING");
    private static FinancialAccountResponse Map(FinancialAccount x, decimal balance, uint token) => new(x.Id, x.StoreLocationId, x.Type, x.Name, x.ExternalReferenceMasked, x.Currency, x.IsActive, x.IsDefault, x.AssignedUserId, balance.ToString("0.####", CultureInfo.InvariantCulture), x.UpdatedAtUtc, token);
    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationForbiddenException(); }
    private static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    private static bool TryMoney(string? value, out decimal result) { result = 0m; return decimal.TryParse(value?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result) && result >= 0m && decimal.GetBits(result)[3] >> 16 <= 4; }
    private static decimal ParsePositiveMoney(string? text, string field) { if (!TryMoney(text, out var result) || result <= 0m) throw Validation(field, "المبلغ يجب أن يكون موجبًا وبدقة لا تتجاوز 4 منازل، من غير تقريب."); return result; }
    private static decimal ParseNonNegativeMoney(string? text, string field) { if (!TryMoney(text, out var result)) throw Validation(field, "المبلغ غير صالح أو يحتوي دقة غير مدعومة."); return result; }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
}
