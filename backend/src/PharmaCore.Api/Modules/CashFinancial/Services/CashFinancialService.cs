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
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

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
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Skip(request.Skip).Take(request.PageSize).Select(x => new AccountMovementResponse(x.Id, x.AccountId, x.MovementType, x.AmountText, x.SourceModule, x.SourceDocumentId, x.SourceLineId, x.ExternalReconciliationStatus, x.CreatedAtUtc, x.Reason, x.ReversesMovementId, x.TransferGroupId)).ToListAsync(cancellationToken);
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

    public async Task<CashMovementResult> PostCashMovementAsync(CashMovementRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.movement.record");
        var amount = ParsePositiveMoney(request.AmountText, "amountText");
        var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب الحركة مطلوب.");
        var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح الحركة مطلوب.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var prior = await db.AccountMovements.Where(x => x.IdempotencyKey == key || x.IdempotencyKey.StartsWith(key + ":")).OrderBy(x => x.Id).ToListAsync(cancellationToken);
        if (prior.Count > 0) { var expected = request.Operation == CashMovementOperation.Transfer ? 2 : 1; var wrongAccounts = request.Operation == CashMovementOperation.Transfer ? !request.DestinationAccountId.HasValue || !prior.Select(x => x.AccountId).ToHashSet().SetEquals([request.AccountId, request.DestinationAccountId.Value]) : prior.Any(x => x.AccountId != request.AccountId); var expectedType = request.Operation switch { CashMovementOperation.Deposit => FinancialMovementType.CashDeposit, CashMovementOperation.Withdrawal => FinancialMovementType.CashWithdrawal, CashMovementOperation.Expense => FinancialMovementType.Expense, CashMovementOperation.OtherIncome => FinancialMovementType.OtherIncome, _ => FinancialMovementType.InternalTransfer }; var wrongType = prior.Any(x => x.MovementType != expectedType); if (prior.Count != expected || wrongAccounts || wrongType || prior.Any(x => Math.Abs(x.Amount) != amount || x.Reason != reason)) throw new ApplicationConflictException("مفتاح الحركة مستخدم بطلب مختلف."); await tx.CommitAsync(cancellationToken); return new(prior.Select(x => x.Id).ToList(), amount.ToString("0.####", CultureInfo.InvariantCulture), request.Operation.ToString()); }
        var account = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == request.AccountId && x.IsActive && (x.AssignedUserId == null || x.AssignedUserId == user.UserId), cancellationToken) ?? throw new ApplicationNotFoundException("الحساب المالي غير موجود أو غير نشط.");
        var now = clock.UtcNow; var group = request.Operation == CashMovementOperation.Transfer ? Guid.NewGuid() : (Guid?)null;
        var ids = new List<Guid>();
        AccountMovement NewMove(FinancialAccount a, decimal signed, FinancialMovementType type, string suffix) => new() { Id = Guid.NewGuid(), AccountId = a.Id, Account = a, MovementType = type, Amount = signed, AmountText = signed.ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = key, IdempotencyKey = key + suffix, Reason = reason, OperatorReference = Clean(request.OperatorReference), TransferGroupId = group, ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = now };
        switch (request.Operation)
        {
            case CashMovementOperation.Transfer:
                if (!request.DestinationAccountId.HasValue || request.DestinationAccountId == account.Id) throw Validation("destinationAccountId", "اختر حسابًا مختلفًا للتحويل.");
                var destination = await db.FinancialAccounts.SingleOrDefaultAsync(x => x.Id == request.DestinationAccountId && x.IsActive, cancellationToken) ?? throw new ApplicationNotFoundException("حساب الوجهة غير موجود أو غير نشط.");
                if (destination.StoreLocationId != account.StoreLocationId || destination.Currency != account.Currency) throw new ApplicationConflictException("التحويل متاح بين حسابات نفس المخزن والعملة فقط.");
                var outMove = NewMove(account, -amount, FinancialMovementType.InternalTransfer, ":out"); var inMove = NewMove(destination, amount, FinancialMovementType.InternalTransfer, ":in"); db.AccountMovements.AddRange(outMove, inMove); ids.AddRange([outMove.Id, inMove.Id]); break;
            case CashMovementOperation.Deposit: Add(account, amount, FinancialMovementType.CashDeposit); break;
            case CashMovementOperation.Withdrawal: Add(account, -amount, FinancialMovementType.CashWithdrawal); break;
            case CashMovementOperation.Expense: Add(account, -amount, FinancialMovementType.Expense); break;
            case CashMovementOperation.OtherIncome: Add(account, amount, FinancialMovementType.OtherIncome); break;
            default: throw Validation("operation", "نوع الحركة غير مدعوم.");
        }
        void Add(FinancialAccount a, decimal signed, FinancialMovementType type) { var m = NewMove(a, signed, type, ""); db.AccountMovements.Add(m); ids.Add(m.Id); }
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
        var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = FinancialMovementType.SupplierPayment, Amount = -amount, AmountText = (-amount).ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = "SUPPLIER:" + supplierId, IdempotencyKey = key, OperatorReference = Clean(request.OperatorReference), ExternalReconciliationStatus = request.Method == FinancialAccountType.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow };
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
            ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = now };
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
        if (decision == "approve") { if (row.CreatedByUserId == user.UserId) throw new ApplicationForbiddenException("يلزم اعتماد الرصيد بواسطة مستخدم آخر."); await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken); var hasActivity = row.TargetType switch { FinancialOpeningBalanceTargetType.CashAccount => await db.AccountMovements.AnyAsync(x => x.AccountId == row.TargetId, cancellationToken), FinancialOpeningBalanceTargetType.Customer => await db.CustomerReceivables.AnyAsync(x => x.CustomerId == row.TargetId, cancellationToken), FinancialOpeningBalanceTargetType.Supplier => await db.SupplierPayables.AnyAsync(x => x.SupplierId == row.TargetId, cancellationToken), _ => true }; if (hasActivity) throw new ApplicationConflictException("ظهرت حركات تشغيلية بعد تسجيل الطلب؛ لا يمكن اعتماد رصيد افتتاحي فوقها."); row.Status = FinancialOpeningBalanceStatus.Approved; row.ApprovedByUserId = user.UserId; row.ApprovedAtUtc = clock.UtcNow; row.ReviewNote = Clean(request.ReviewNote); if (row.Amount > 0) { if (row.TargetType == FinancialOpeningBalanceTargetType.CashAccount) { var account = await db.FinancialAccounts.SingleAsync(x => x.Id == row.TargetId, cancellationToken); var movement = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = FinancialMovementType.OpeningBalance, Amount = row.Amount, AmountText = row.AmountText, SourceModule = "CashFinancial", SourceDocumentId = "OPENING:" + row.Id, IdempotencyKey = "opening:" + row.Id, Reason = row.Reason, ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = clock.UtcNow }; db.AccountMovements.Add(movement); row.PostedMovementId = movement.Id; } else if (row.TargetType == FinancialOpeningBalanceTargetType.Customer) { var r = new CustomerReceivable { Id = Guid.NewGuid(), CustomerId = row.TargetId, SourceDocumentId = "OPENING:" + row.Id, OriginalAmount = row.Amount, OutstandingAmount = row.Amount, OriginalAmountText = row.AmountText, OutstandingAmountText = row.AmountText, IdempotencyKey = "opening:" + row.Id, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow }; db.CustomerReceivables.Add(r); } else { var p = new SupplierPayable { Id = Guid.NewGuid(), SupplierId = row.TargetId, SourceDocumentId = "OPENING:" + row.Id, OriginalAmount = row.Amount, OutstandingAmount = row.Amount, OriginalAmountText = row.AmountText, OutstandingAmountText = row.AmountText, IdempotencyKey = "opening:" + row.Id, BusinessDate = row.EffectiveDate, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow }; db.SupplierPayables.Add(p); } } audit.Record(new AuditEventData("FINANCIAL_OPENING_BALANCE_APPROVED", "cash-financial", "opening_balance_approve", "SUCCESS", ResourceType: "financial_opening_balance", ResourceId: row.Id.ToString(), Reason: row.Reason, After: AuditEvidence.Fields(("targetType", row.TargetType.ToString()), ("targetId", row.TargetId), ("amountText", row.AmountText), ("effectiveDate", row.EffectiveDate)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); }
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
        foreach (var item in targets) { var move = new AccountMovement { Id = Guid.NewGuid(), AccountId = item.AccountId, MovementType = FinancialMovementType.Reversal, Amount = -item.Amount, AmountText = (-item.Amount).ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = item.Id.ToString(), IdempotencyKey = key + ":reverse:" + index++, ReversesMovementId = item.Id, TransferGroupId = item.TransferGroupId, Reason = reason, ActorUserId = user.UserId, ExternalReconciliationStatus = ExternalReconciliationStatus.NotApplicable, CreatedAtUtc = now }; db.AccountMovements.Add(move); reversed.Add(move); }
        audit.Record(new AuditEventData("CASH_MOVEMENT_REVERSED", "cash-financial", "cash_movement_reverse", "SUCCESS", ResourceType: "account_movement", ResourceId: movementId.ToString(), Reason: reason, After: AuditEvidence.Fields(("reversalCount", reversed.Count)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return new(reversed.Select(x => x.Id).ToList(), reversed.Sum(x => Math.Abs(x.Amount)).ToString("0.####", CultureInfo.InvariantCulture), "Reversal");
    }

    public async Task<SupplierSettlementResult> RefundSupplierAsync(Guid supplierId, SupplierRefundRequest request, CancellationToken cancellationToken = default)
    {
        Require("cash.refund"); var amount = ParsePositiveMoney(request.AmountText, "amountText"); var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح الرد مطلوب."); await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var prior = await db.AccountMovements.SingleOrDefaultAsync(x => x.IdempotencyKey == key && x.MovementType == FinancialMovementType.SupplierRefund, cancellationToken); if (prior is not null) { await tx.CommitAsync(cancellationToken); return new(prior.Id, Math.Abs(prior.Amount).ToString("0.####", CultureInfo.InvariantCulture), "POSTED", []); }
        var credits = await db.SupplierPayables.Where(x => x.SupplierId == supplierId && x.OutstandingAmount < 0).OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken); foreach (var row in credits) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM supplier_payables WHERE id = {row.Id} FOR UPDATE", cancellationToken); credits = await db.SupplierPayables.Where(x => x.SupplierId == supplierId && x.OutstandingAmount < 0).OrderBy(x => x.BusinessDate).ThenBy(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        var allocations = new List<(SupplierPayable Row, decimal Amount)>(); if (request.Allocations is { Count: > 0 }) foreach (var requested in request.Allocations) { var row = credits.SingleOrDefault(x => x.Id == requested.SupplierPayableId) ?? throw new ApplicationConflictException("المستند لا يحتوي رصيد رد مستحق للمورد."); var part = ParsePositiveMoney(requested.AmountText, "allocations.amountText"); if (part > -row.OutstandingAmount) throw new ApplicationConflictException("قيمة الرد تتجاوز رصيد المورد الدائن."); allocations.Add((row, part)); } else { var left = amount; foreach (var row in credits) { var part = Math.Min(left, -row.OutstandingAmount); if (part > 0) allocations.Add((row, part)); left -= part; if (left == 0) break; } }
        if (allocations.Sum(x => x.Amount) != amount) throw new ApplicationConflictException("رصيد الرد المتاح لا يكفي للمبلغ المطلوب."); var account = await ResolveAccountAsync(request.StoreLocationId, request.Method, request.AccountId, cancellationToken); var move = new AccountMovement { Id = Guid.NewGuid(), AccountId = account.Id, Account = account, MovementType = FinancialMovementType.SupplierRefund, Amount = amount, AmountText = amount.ToString("0.####", CultureInfo.InvariantCulture), SourceModule = "CashFinancial", SourceDocumentId = "SUPPLIER:" + supplierId, IdempotencyKey = key, OperatorReference = Clean(request.OperatorReference), ExternalReconciliationStatus = request.Method == FinancialAccountType.CashDrawer ? ExternalReconciliationStatus.NotApplicable : ExternalReconciliationStatus.OperatorAttested, ActorUserId = user.UserId, CreatedAtUtc = clock.UtcNow }; db.AccountMovements.Add(move); var result = new List<SupplierPaymentAllocationResponse>(); foreach (var (row, part) in allocations) { row.OutstandingAmount += part; row.OutstandingAmountText = row.OutstandingAmount.ToString("0.####", CultureInfo.InvariantCulture); row.UpdatedAtUtc = clock.UtcNow; db.SupplierPaymentAllocations.Add(new SupplierPaymentAllocation { Id = Guid.NewGuid(), AccountMovementId = move.Id, SupplierPayableId = row.Id, Amount = part, AmountText = part.ToString("0.####", CultureInfo.InvariantCulture), CreatedAtUtc = clock.UtcNow }); result.Add(new(row.Id, part.ToString("0.####", CultureInfo.InvariantCulture), row.SourceDocumentId, null, row.BusinessDate)); } audit.Record(new AuditEventData("SUPPLIER_REFUND_POSTED", "cash-financial", "supplier_refund", "SUCCESS", ResourceType: "supplier", ResourceId: supplierId.ToString(), After: AuditEvidence.Fields(("amountText", amount.ToString("0.####", CultureInfo.InvariantCulture)), ("allocationCount", result.Count)))); await db.SaveChangesAsync(cancellationToken); await tx.CommitAsync(cancellationToken); return new(move.Id, amount.ToString("0.####", CultureInfo.InvariantCulture), "POSTED", result);
    }

    private static FinancialOpeningBalanceResponse MapOpening(FinancialOpeningBalance x) => new(x.Id,x.TargetType,x.TargetId,x.AmountText,x.EffectiveDate,x.Reason,System.Text.Json.JsonSerializer.Deserialize<IReadOnlyList<Guid>>(x.SourceEvidenceIdsJson) ?? [],x.Status,x.CreatedByUserId,x.ApprovedByUserId,x.CreatedAtUtc,x.ApprovedAtUtc,x.ReviewNote);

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
