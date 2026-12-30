using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.DuplicateCleanup.DTOs;
using PharmaCore.Api.Modules.DuplicateCleanup.Entities;
using PharmaCore.Api.Modules.DuplicateCleanup.Interfaces;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.DuplicateCleanup.Services;

/// <summary>
/// Owner-reviewed duplicate cleanup. The loser is never deleted and historical
/// snapshots/audit rows are never rewritten. A merge is one serializable
/// transaction, guarded by a fresh preview fingerprint and explicit choices.
/// </summary>
public sealed class DuplicateCleanupService(
    PharmaCoreDbContext db,
    ICurrentUserContext currentUser,
    IAuditService audit,
    IClock clock) : IDuplicateCleanupService
{
    private const string ProductType = "Product";
    private const string CustomerType = "Customer";
    private const string SupplierType = "Supplier";

    public async Task<IReadOnlyList<DuplicateCandidateResponse>> GetCandidatesAsync(
        string? entityType, int limit, CancellationToken cancellationToken = default)
    {
        Require("duplicates.review");
        limit = Math.Clamp(limit, 1, 200);
        var types = string.IsNullOrWhiteSpace(entityType)
            ? new[] { ProductType, CustomerType, SupplierType }
            : [NormalizeType(entityType)];
        var mergedLosers = (await db.DuplicateMerges.AsNoTracking()
                .Select(x => new { x.EntityType, x.LoserId }).ToListAsync(cancellationToken))
            .Select(x => (x.EntityType, x.LoserId)).ToHashSet();
        var pairs = new Dictionary<(string Type, Guid Left, Guid Right), PairAccumulator>();

        foreach (var type in types)
        {
            if (!CanReview(type)) continue;
            var seeds = type switch
            {
                ProductType => await ProductSeedsAsync(cancellationToken),
                CustomerType => await CustomerSeedsAsync(cancellationToken),
                _ => await SupplierSeedsAsync(cancellationToken),
            };
            var byKey = new Dictionary<string, List<CandidateSeed>>(StringComparer.Ordinal);
            foreach (var seed in seeds.Where(x => !mergedLosers.Contains((type, x.Summary.Id))))
            {
                foreach (var key in seed.Keys)
                {
                    if (!byKey.TryGetValue(key.Key, out var list)) byKey[key.Key] = list = [];
                    list.Add(seed);
                }
            }
            foreach (var group in byKey.Values.Where(x => x.Count > 1))
            {
                var distinct = group.DistinctBy(x => x.Summary.Id).Take(25).ToList();
                for (var i = 0; i < distinct.Count; i++)
                for (var j = i + 1; j < distinct.Count; j++)
                {
                    var left = distinct[i]; var right = distinct[j];
                    if (string.CompareOrdinal(left.Summary.Id.ToString(), right.Summary.Id.ToString()) > 0)
                        (left, right) = (right, left);
                    var shared = left.Keys.Where(k => right.Keys.Any(r => r.Key == k.Key)).ToList();
                    if (shared.Count == 0) continue;
                    var pairKey = (type, left.Summary.Id, right.Summary.Id);
                    if (!pairs.TryGetValue(pairKey, out var acc))
                        pairs[pairKey] = acc = new PairAccumulator(type, left.Summary, right.Summary);
                    foreach (var signal in shared) acc.Add(signal.SignalAr, signal.Score);
                }
            }
        }

        return pairs.Values
            .Select(x => new DuplicateCandidateResponse(x.Type, x.Left, x.Right,
                Math.Min(100, x.Score), x.Signals.OrderBy(s => s).ToList()))
            .OrderByDescending(x => x.Score).ThenBy(x => x.Left.NameAr).ThenBy(x => x.Right.NameAr)
            .Take(limit).ToList();
    }

    public async Task<DuplicatePreviewResponse> PreviewAsync(
        string entityType, Guid loserId, Guid survivorId, CancellationToken cancellationToken = default)
    {
        var type = NormalizeType(entityType);
        RequireReview(type);
        return (await BuildPreviewAsync(type, loserId, survivorId, cancellationToken)).Response;
    }

    public async Task<DuplicateMergeResponse> MergeAsync(
        DuplicateMergeRequest request, CancellationToken cancellationToken = default)
    {
        var type = NormalizeType(request.EntityType);
        RequireMerge(type);
        var reason = Required(request.Reason, "reason", 3);
        var idempotencyKey = Required(request.IdempotencyKey, "idempotencyKey", 8);
        var previewFingerprint = Required(request.PreviewFingerprint, "previewFingerprint", 16);
        if (request.LoserId == Guid.Empty || request.SurvivorId == Guid.Empty || request.LoserId == request.SurvivorId)
            throw Validation("survivorId", "اختار سجلين مختلفين: واحد يفضل وواحد يندمج فيه.");
        var choices = NormalizeChoices(request.Choices);
        var requestFingerprint = Hash(JsonSerializer.Serialize(new
        {
            type, request.LoserId, request.SurvivorId, reason,
            choices = choices.OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Value),
        }));

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        foreach (var key in new[]
                 {
                     $"duplicate:{type}:{request.LoserId}", $"duplicate:{type}:{request.SurvivorId}",
                     $"duplicate-idempotency:{idempotencyKey}",
                 }.OrderBy(x => x, StringComparer.Ordinal))
            await AdvisoryLockAsync(key, cancellationToken);

        var byKey = await db.DuplicateMerges.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey, cancellationToken);
        if (byKey is not null)
        {
            if (byKey.RequestFingerprint != requestFingerprint)
                throw new ApplicationConflictException("مفتاح عملية الدمج مستخدم قبل كده ببيانات مختلفة.");
            await tx.CommitAsync(cancellationToken);
            return Replay(byKey);
        }
        var existingLoser = await db.DuplicateMerges.AsNoTracking()
            .SingleOrDefaultAsync(x => x.EntityType == type && x.LoserId == request.LoserId, cancellationToken);
        if (existingLoser is not null)
        {
            if (existingLoser.SurvivorId != request.SurvivorId)
                throw new ApplicationConflictException("السجل ده اندمج قبل كده في سجل تاني، ومينفعش يندمج مرة تانية.");
            await tx.CommitAsync(cancellationToken);
            return Replay(existingLoser);
        }
        if (await db.DuplicateMerges.AsNoTracking().AnyAsync(
                x => x.EntityType == type && x.LoserId == request.SurvivorId, cancellationToken))
            throw new ApplicationConflictException("السجل اللي اخترته يفضل كان مندمج قبل كده في سجل تاني؛ اختار السجل النهائي نفسه.");

        await LockMasterRowsAsync(type, request.LoserId, request.SurvivorId, cancellationToken);
        var preview = await BuildPreviewAsync(type, request.LoserId, request.SurvivorId, cancellationToken);
        if (preview.Response.PreviewFingerprint != previewFingerprint)
            throw new ApplicationConflictException("البيانات اتغيرت بعد المعاينة؛ اعمل معاينة جديدة وراجع الأثر قبل الدمج.");
        if (!preview.Response.CanMerge)
            throw new ApplicationConflictException("الدمج موقوف: " + string.Join(" ", preview.Response.BlockersAr));
        foreach (var conflict in preview.Response.Conflicts.Where(x => x.ChoiceRequired))
        {
            if (!choices.TryGetValue(conflict.Key, out var choice) || !IsAllowedChoice(conflict.Key, choice))
                throw Validation($"choices.{conflict.Key}", $"اختار حل التعارض: {conflict.LabelAr}.");
        }

        var counts = type switch
        {
            CustomerType => await MergeCustomerAsync(request.LoserId, request.SurvivorId, choices, cancellationToken),
            SupplierType => await MergeSupplierAsync(request.LoserId, request.SurvivorId, choices, cancellationToken),
            _ => await MergeProductAsync(request.LoserId, request.SurvivorId, choices, cancellationToken),
        };

        var merge = new DuplicateMerge
        {
            Id = Guid.NewGuid(), EntityType = type, LoserId = request.LoserId,
            SurvivorId = request.SurvivorId, IdempotencyKey = idempotencyKey,
            RequestFingerprint = requestFingerprint, Reason = reason,
            BeforeJson = preview.BeforeJson,
            RepointCountsJson = JsonSerializer.Serialize(counts),
            ChoicesJson = JsonSerializer.Serialize(choices),
            CreatedByUserId = currentUser.UserId ?? throw new ApplicationForbiddenException(),
            CreatedAtUtc = clock.UtcNow,
        };
        db.DuplicateMerges.Add(merge);
        audit.Record(new AuditEventData("DUPLICATE_MERGED", "duplicate-cleanup", "duplicate_merge", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: type.ToLowerInvariant(),
            ResourceId: request.LoserId.ToString(), Reason: reason,
            Before: AuditEvidence.Fields(("loserId", request.LoserId), ("survivorId", request.SurvivorId),
                ("loserNameAr", preview.Response.Loser.NameAr), ("survivorNameAr", preview.Response.Survivor.NameAr)),
            After: AuditEvidence.Fields(("mergeId", merge.Id), ("survivorId", request.SurvivorId),
                ("repointCounts", JsonSerializer.Serialize(counts)), ("choices", JsonSerializer.Serialize(choices)))));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new DuplicateMergeResponse(merge.Id, type, request.LoserId, request.SurvivorId,
            false, counts, "تم الدمج من غير حذف التاريخ؛ السجل القديم بقى موقوف ومرتبط بالسجل اللي فضل.");
    }

    // ---------- preview ----------

    private async Task<PreviewData> BuildPreviewAsync(string type, Guid loserId, Guid survivorId, CancellationToken ct)
    {
        if (loserId == Guid.Empty || survivorId == Guid.Empty || loserId == survivorId)
            throw Validation("survivorId", "اختار سجلين مختلفين: واحد يفضل وواحد يندمج فيه.");
        var data = type switch
        {
            CustomerType => await CustomerPreviewAsync(loserId, survivorId, ct),
            SupplierType => await SupplierPreviewAsync(loserId, survivorId, ct),
            _ => await ProductPreviewAsync(loserId, survivorId, ct),
        };
        if (await db.DuplicateMerges.AsNoTracking().AnyAsync(x => x.EntityType == type && x.LoserId == loserId, ct))
            data.Blockers.Add("السجل اللي هيندمج اندمج قبل كده؛ مفيش دمج تاني فوقه.");
        if (await db.DuplicateMerges.AsNoTracking().AnyAsync(x => x.EntityType == type && x.LoserId == survivorId, ct))
            data.Blockers.Add("السجل اللي اخترته يفضل كان مندمج قبل كده؛ اختار السجل النهائي.");
        var fingerprint = Hash(JsonSerializer.Serialize(new
        {
            type, loserId, survivorId, data.Loser, data.Survivor,
            data.Blockers, data.Warnings, data.Impacts, data.Conflicts,
        }));
        var response = new DuplicatePreviewResponse(type, data.Loser, data.Survivor,
            data.Blockers.Count == 0, data.Blockers, data.Warnings, data.Impacts, data.Conflicts, fingerprint);
        var before = JsonSerializer.Serialize(new { response.Loser, response.Survivor, response.Impacts, response.Conflicts });
        return new PreviewData(response, before);
    }

    private async Task<PreviewParts> CustomerPreviewAsync(Guid loserId, Guid survivorId, CancellationToken ct)
    {
        var loser = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == loserId, ct)
            ?? throw new ApplicationNotFoundException("العميل اللي هيندمج غير موجود.");
        var survivor = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == survivorId, ct)
            ?? throw new ApplicationNotFoundException("العميل اللي هيفضل غير موجود.");
        var parts = new PreviewParts(Summary(loser), Summary(survivor));
        if (!survivor.IsActive) parts.Blockers.Add("العميل اللي هيفضل موقوف؛ فعّله الأول أو اختار عميل نشط.");
        if (loser.LegacySourceId is not null || survivor.LegacySourceId is not null)
            parts.Blockers.Add("واحد من العميلين جاي من النظام القديم، وتحديث النسخة القديمة لسه مش بيقرأ روابط الدمج؛ الدمج موقوف عشان التحديث ما يرجّعش السجل الموقوف أو ينقل الحركات غلط.");
        if (IsGenericCash(loser) != IsGenericCash(survivor))
            parts.Blockers.Add("مينفعش دمج عميل نقدي/عابر مع عميل حقيقي له حساب؛ ده هيخلط مبيعات الكاش بحساب العميل.");
        var loserPending = await OpeningCountAsync(FinancialOpeningBalanceTargetType.Customer, loserId, FinancialOpeningBalanceStatus.PendingApproval, ct);
        var survivorPending = await OpeningCountAsync(FinancialOpeningBalanceTargetType.Customer, survivorId, FinancialOpeningBalanceStatus.PendingApproval, ct);
        var loserApproved = await OpeningCountAsync(FinancialOpeningBalanceTargetType.Customer, loserId, FinancialOpeningBalanceStatus.Approved, ct);
        var survivorApproved = await OpeningCountAsync(FinancialOpeningBalanceTargetType.Customer, survivorId, FinancialOpeningBalanceStatus.Approved, ct);
        var loserFinancial = await db.CustomerReceivables.AsNoTracking().CountAsync(x => x.CustomerId == loserId, ct)
            + await db.CustomerCreditEntries.AsNoTracking().CountAsync(x => x.CustomerId == loserId, ct);
        if (loserPending > 0 && (survivorPending > 0 || survivorApproved > 0))
            parts.Blockers.Add("في رصيد افتتاحي لسه مستني اعتماد عند العميلين/العميل اللي هيفضل؛ خلّص اعتماد الأرصدة الأول عشان ما تتجمعش غلط.");
        if (survivorPending > 0 && (loserApproved > 0 || loserFinancial > 0))
            parts.Blockers.Add("العميل اللي هيفضل عنده رصيد افتتاحي مستني اعتماد، والعميل التاني عنده حركات؛ خلّص الرصيد الافتتاحي الأول.");
        if (loserApproved > 0)
            parts.Warnings.Add("الرصيد الافتتاحي المعتمد هيفضل مربوط بالسجل القديم كدليل، لكن الذمم نفسها هتتنقل للعميل اللي هيفضل.");
        parts.Warnings.Add("كود العميل القديم هيفضل محفوظ ومش هيتستخدم لعميل جديد، والحركات القديمة هتفضل بمرجعها الأصلي.");
        if (!loser.IsActive) parts.Warnings.Add("العميل اللي هيندمج موقوف أصلًا؛ الدمج هينقل تاريخه بس.");
        await AddImpact(parts, "receivables", "ذمم العميل", db.CustomerReceivables.AsNoTracking().Where(x => x.CustomerId == loserId), ct);
        await AddImpact(parts, "creditEntries", "رصيد له عند الصيدلية", db.CustomerCreditEntries.AsNoTracking().Where(x => x.CustomerId == loserId), ct);
        await AddImpact(parts, "heldSales", "فواتير بيع معلقة", db.HeldSales.AsNoTracking().Where(x => x.CustomerId == loserId), ct);
        await AddImpact(parts, "sales", "فواتير بيع", db.SaleDocuments.AsNoTracking().Where(x => x.CustomerId == loserId), ct);
        await AddImpact(parts, "returns", "مرتجعات بيع", db.SaleReturns.AsNoTracking().Where(x => x.CustomerId == loserId), ct);
        await AddImpact(parts, "legacySalesEvidence", "دليل مبيعات قديم", db.LegacySalesEvidence.AsNoTracking().Where(x => x.CustomerId == loserId), ct);
        await AddImpact(parts, "legacyFinancialEvidence", "دليل مالي قديم", db.LegacyFinancialEvidence.AsNoTracking().Where(x => x.CustomerId == loserId), ct);
        await AddImpact(parts, "pendingOpening", "رصيد افتتاحي مستني اعتماد", db.FinancialOpeningBalances.AsNoTracking()
            .Where(x => x.TargetType == FinancialOpeningBalanceTargetType.Customer && x.TargetId == loserId && x.Status == FinancialOpeningBalanceStatus.PendingApproval), ct);
        AddContactConflicts(parts, "nameEn", "الاسم بالإنجليزية", loser.NameEn, survivor.NameEn);
        AddContactConflicts(parts, "phone", "التليفون", loser.Phone, survivor.Phone);
        AddContactConflicts(parts, "mobile", "الموبايل", loser.Mobile, survivor.Mobile);
        AddContactConflicts(parts, "telephone", "التليفون الأرضي", loser.Telephone, survivor.Telephone);
        AddContactConflicts(parts, "address", "العنوان", loser.Address, survivor.Address);
        var canSeeMoney = currentUser.HasPermission("customers.financial.view");
        if (loser.CreditEligible != survivor.CreditEligible)
            parts.Conflicts.Add(new("creditEligible", "السماح بالآجل", loser.CreditEligible ? "مسموح" : "مش مسموح",
                survivor.CreditEligible ? "مسموح" : "مش مسموح", true));
        if (loser.CreditLimit != survivor.CreditLimit)
            parts.Conflicts.Add(new("creditLimit", "حد الآجل الأقصى",
                canSeeMoney ? MoneyOrUnlimited(loser.CreditLimit) : "مخفي بدون صلاحية مالية",
                canSeeMoney ? MoneyOrUnlimited(survivor.CreditLimit) : "مخفي بدون صلاحية مالية", true));
        if (canSeeMoney)
        {
            var combined = await CustomerSignedBalanceAsync(loserId, ct) + await CustomerSignedBalanceAsync(survivorId, ct);
            parts.Warnings.Add($"الرصيد بعد الدمج هيبقى {Money(combined)} جنيه {(combined > 0 ? "على العميل" : combined < 0 ? "للعميل" : "خالص")}.");
            var limit = survivor.CreditLimit ?? loser.CreditLimit;
            if (limit.HasValue && combined > limit.Value)
                parts.Warnings.Add("الرصيد بعد الدمج أعلى من حد آجل موجود؛ اختار الحد المناسب في التعارضات قبل الدمج.");
        }
        return parts;
    }

    private async Task<PreviewParts> SupplierPreviewAsync(Guid loserId, Guid survivorId, CancellationToken ct)
    {
        var loser = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == loserId, ct)
            ?? throw new ApplicationNotFoundException("المورد اللي هيندمج غير موجود.");
        var survivor = await db.Suppliers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == survivorId, ct)
            ?? throw new ApplicationNotFoundException("المورد اللي هيفضل غير موجود.");
        var parts = new PreviewParts(Summary(loser), Summary(survivor));
        if (survivor.Lifecycle != SupplierLifecycle.Active)
            parts.Blockers.Add("المورد اللي هيفضل مش نشط؛ فعّله الأول أو اختار مورد نشط.");
        if (loser.LegacySourceId is not null || survivor.LegacySourceId is not null)
            parts.Blockers.Add("واحد من الموردين جاي من النظام القديم، وتحديث النسخة القديمة لسه مش بيقرأ روابط الدمج؛ الدمج موقوف عشان التحديث ما يرجّعش السجل الموقوف أو ينقل الارتباطات غلط.");
        var inFlightPurchases = await db.PurchaseDocuments.AsNoTracking().CountAsync(x =>
            (x.SupplierId == loserId || x.SupplierId == survivorId) && InFlightPurchaseStatuses.Contains(x.Status), ct);
        var inFlightReturns = await db.PurchaseReturnDocuments.AsNoTracking().CountAsync(x =>
            (x.SupplierId == loserId || x.SupplierId == survivorId) && InFlightReturnStatuses.Contains(x.Status), ct);
        if (inFlightPurchases > 0 || inFlightReturns > 0)
            parts.Blockers.Add($"في {inFlightPurchases} فاتورة شراء و{inFlightReturns} مرتجع لسه شغالين/معلقين عند الموردين؛ خلّصهم أو احذف المعلّق قبل الدمج.");
        var loserInvoices = await db.PurchaseDocuments.AsNoTracking().Where(x => x.SupplierId == loserId)
            .Select(x => new { x.StoreLocationId, x.InvoiceNumber, x.SupplierInvoiceNumber }).ToListAsync(ct);
        var survivorInvoices = await db.PurchaseDocuments.AsNoTracking().Where(x => x.SupplierId == survivorId)
            .Select(x => new { x.StoreLocationId, x.InvoiceNumber, x.SupplierInvoiceNumber }).ToListAsync(ct);
        var survivorInternal = survivorInvoices.Select(x => $"{x.StoreLocationId}|{NormCode(x.InvoiceNumber)}").ToHashSet(StringComparer.Ordinal);
        var survivorSupplier = survivorInvoices.Where(x => !string.IsNullOrWhiteSpace(x.SupplierInvoiceNumber))
            .Select(x => $"{x.StoreLocationId}|{NormCode(x.SupplierInvoiceNumber)}").ToHashSet(StringComparer.Ordinal);
        var collisions = loserInvoices.Count(x => survivorInternal.Contains($"{x.StoreLocationId}|{NormCode(x.InvoiceNumber)}"))
            + loserInvoices.Count(x => !string.IsNullOrWhiteSpace(x.SupplierInvoiceNumber)
                && survivorSupplier.Contains($"{x.StoreLocationId}|{NormCode(x.SupplierInvoiceNumber)}"));
        if (collisions > 0)
            parts.Blockers.Add($"في {collisions} رقم فاتورة متكرر بين الموردين في نفس المخزن؛ الدمج موقوف ومش هنغيّر أرقام الفواتير.");
        var loserPending = await OpeningCountAsync(FinancialOpeningBalanceTargetType.Supplier, loserId, FinancialOpeningBalanceStatus.PendingApproval, ct);
        var survivorPending = await OpeningCountAsync(FinancialOpeningBalanceTargetType.Supplier, survivorId, FinancialOpeningBalanceStatus.PendingApproval, ct);
        var loserApproved = await OpeningCountAsync(FinancialOpeningBalanceTargetType.Supplier, loserId, FinancialOpeningBalanceStatus.Approved, ct);
        var survivorApproved = await OpeningCountAsync(FinancialOpeningBalanceTargetType.Supplier, survivorId, FinancialOpeningBalanceStatus.Approved, ct);
        var loserFinancial = await db.SupplierPayables.AsNoTracking().CountAsync(x => x.SupplierId == loserId, ct);
        if (loserPending > 0 && (survivorPending > 0 || survivorApproved > 0))
            parts.Blockers.Add("في رصيد افتتاحي لسه مستني اعتماد عند الموردين/المورد اللي هيفضل؛ خلّص اعتماد الأرصدة الأول.");
        if (survivorPending > 0 && (loserApproved > 0 || loserFinancial > 0))
            parts.Blockers.Add("المورد اللي هيفضل عنده رصيد افتتاحي مستني اعتماد، والمورد التاني عنده مستحقات؛ خلّص الرصيد الافتتاحي الأول.");
        if (loserApproved > 0)
            parts.Warnings.Add("الرصيد الافتتاحي المعتمد هيفضل مربوط بالسجل القديم كدليل، لكن المستحقات نفسها هتتنقل للمورد اللي هيفضل.");
        parts.Warnings.Add("كود المورد القديم هيفضل محفوظ ومش هيتستخدم لمورد جديد، والحركات القديمة هتفضل بمرجعها الأصلي.");
        await AddImpact(parts, "purchaseDocuments", "فواتير شراء", db.PurchaseDocuments.AsNoTracking().Where(x => x.SupplierId == loserId), ct);
        await AddImpact(parts, "purchaseReturns", "مرتجعات شراء", db.PurchaseReturnDocuments.AsNoTracking().Where(x => x.SupplierId == loserId), ct);
        await AddImpact(parts, "payables", "مستحقات المورد", db.SupplierPayables.AsNoTracking().Where(x => x.SupplierId == loserId), ct);
        await AddImpact(parts, "purchaseOrders", "طلبيات نواقص", db.PurchaseOrders.AsNoTracking().Where(x => x.SupplierId == loserId), ct);
        await AddImpact(parts, "preferredShortages", "نواقص مفضّل فيها المورد", db.InventoryShortages.AsNoTracking().Where(x => x.PreferredSupplierId == loserId), ct);
        await AddImpact(parts, "associations", "أصناف مرتبطة بالمورد", db.SupplierProductAssociations.AsNoTracking().Where(x => x.SupplierId == loserId), ct);
        await AddImpact(parts, "legacyPurchaseEvidence", "دليل مشتريات قديم", db.LegacyPurchaseEvidence.AsNoTracking().Where(x => x.SupplierId == loserId), ct);
        await AddImpact(parts, "legacyFinancialEvidence", "دليل مالي قديم", db.LegacyFinancialEvidence.AsNoTracking().Where(x => x.SupplierId == loserId), ct);
        await AddImpact(parts, "pendingOpening", "رصيد افتتاحي مستني اعتماد", db.FinancialOpeningBalances.AsNoTracking()
            .Where(x => x.TargetType == FinancialOpeningBalanceTargetType.Supplier && x.TargetId == loserId && x.Status == FinancialOpeningBalanceStatus.PendingApproval), ct);
        var overlap = await AssociationOverlapAsync(loserId, survivorId, bySupplier: true, ct);
        if (overlap.Count > 0)
        {
            parts.Warnings.Add($"في {overlap.Count} صنف مرتبط بالموردين؛ ارتباط المورد القديم هيفضل محفوظ وموقوف، ومش هنبدّل آخر سعر/خصم إلا باختيارك.");
            if (overlap.Any(x => x.TermsDiffer))
                parts.Conflicts.Add(new("associationTerms", "آخر سعر وخصم للأصناف المشتركة",
                    "شروط المورد اللي هيندمج", "شروط المورد اللي هيفضل", true));
        }
        AddContactConflicts(parts, "nameEn", "الاسم بالإنجليزية", loser.NameEn, survivor.NameEn);
        AddContactConflicts(parts, "phone", "التليفون", loser.Phone, survivor.Phone);
        AddContactConflicts(parts, "mobile", "الموبايل", loser.Mobile, survivor.Mobile);
        AddContactConflicts(parts, "telephone", "التليفون الأرضي", loser.Telephone, survivor.Telephone);
        AddContactConflicts(parts, "address", "العنوان", loser.Address, survivor.Address);
        AddContactConflicts(parts, "companyCode", "كود الشركة", loser.CompanyCode, survivor.CompanyCode);
        var canSeeMoney = currentUser.HasPermission("purchases.financial.view");
        if (loser.MaxPayableLimit != survivor.MaxPayableLimit)
            parts.Conflicts.Add(new("maxPayableLimit", "الحد الأقصى للمستحقات",
                canSeeMoney ? MoneyOrUnlimited(loser.MaxPayableLimit) : "مخفي بدون صلاحية مالية",
                canSeeMoney ? MoneyOrUnlimited(survivor.MaxPayableLimit) : "مخفي بدون صلاحية مالية", true));
        if (canSeeMoney)
        {
            var combined = await SupplierBalanceAsync(loserId, ct) + await SupplierBalanceAsync(survivorId, ct);
            parts.Warnings.Add($"المستحق بعد الدمج هيبقى {Money(combined)} جنيه {(combined > 0 ? "على الصيدلية للمورد" : combined < 0 ? "للمورد عند الصيدلية" : "خالص")}.");
        }
        return parts;
    }

    private async Task<PreviewParts> ProductPreviewAsync(Guid loserId, Guid survivorId, CancellationToken ct)
    {
        var loser = await db.CatalogProducts.AsNoTracking().Include(x => x.ActiveIngredients)
            .SingleOrDefaultAsync(x => x.Id == loserId, ct)
            ?? throw new ApplicationNotFoundException("الصنف اللي هيندمج غير موجود.");
        var survivor = await db.CatalogProducts.AsNoTracking().Include(x => x.ActiveIngredients)
            .SingleOrDefaultAsync(x => x.Id == survivorId, ct)
            ?? throw new ApplicationNotFoundException("الصنف اللي هيفضل غير موجود.");
        var parts = new PreviewParts(await ProductSummaryAsync(loser, ct), await ProductSummaryAsync(survivor, ct));
        if (survivor.Lifecycle != ProductLifecycle.Active)
            parts.Blockers.Add("الصنف اللي هيفضل مش نشط؛ فعّله الأول أو اختار صنف نشط.");
        var openPurchases = await db.PurchaseLines.AsNoTracking().CountAsync(x => x.CatalogProductId == loserId
            && InFlightPurchaseStatuses.Contains(x.PurchaseDocument.Status), ct);
        var heldSales = await db.HeldSaleLines.AsNoTracking().CountAsync(x => x.CatalogProductId == loserId
            && x.HeldSale.Status == HeldSaleStatus.Held, ct);
        var openOrders = await db.PurchaseOrderLines.AsNoTracking().CountAsync(x => x.CatalogProductId == loserId
            && (x.PurchaseOrder.Status == PurchaseOrderStatus.Draft
                || x.PurchaseOrder.Status == PurchaseOrderStatus.Open
                || x.PurchaseOrder.Status == PurchaseOrderStatus.PartiallyReceived), ct);
        var openCounts = await db.StockCountScopeProducts.AsNoTracking().CountAsync(x => x.CatalogProductId == loserId
            && (x.StockCountSession.Status == StockCountSessionStatus.Draft
                || x.StockCountSession.Status == StockCountSessionStatus.InProgress
                || x.StockCountSession.Status == StockCountSessionStatus.Review
                || x.StockCountSession.Status == StockCountSessionStatus.Blocked), ct);
        if (openPurchases + heldSales + openOrders + openCounts > 0)
            parts.Blockers.Add($"في شغل لسه مفتوح على الصنف اللي هيندمج: {openPurchases} سطر شراء، {heldSales} سطر بيع معلّق، {openOrders} سطر طلبية، {openCounts} جرد مفتوح؛ خلّصه الأول.");
        var loserStock = await db.StockIdentities.AsNoTracking().CountAsync(x => x.CatalogProductId == loserId, ct);
        var survivorStock = await db.StockIdentities.AsNoTracking().CountAsync(x => x.CatalogProductId == survivorId, ct);
        var legacyOpening = await db.StockIdentities.AsNoTracking().CountAsync(x =>
            (x.CatalogProductId == loserId || x.CatalogProductId == survivorId)
            && (x.Provenance != "MODERN" || x.OpeningBaselines.Any()), ct);
        if (legacyOpening > 0)
            parts.Blockers.Add("في رصيد افتتاحي/هوية مخزون جاية من النظام القديم؛ الدمج موقوف لحد ما تحديث الرصيد الافتتاحي يقرأ روابط الدمج، عشان الرصيد ما يرجعش أو يتضاعف.");
        if (loser.IsExpiryTracked != survivor.IsExpiryTracked && loserStock + survivorStock > 0)
            parts.Blockers.Add("واحد من الصنفين بيتعامل بالصلاحية والتاني لا، وفي مخزون موجود؛ وحّد إعداد الصلاحية وراجع التشغيلات قبل الدمج.");
        var history = loserStock
            + await db.StockMovements.AsNoTracking().CountAsync(x => x.CatalogProductId == loserId, ct)
            + await db.SaleLines.AsNoTracking().CountAsync(x => x.CatalogProductId == loserId, ct)
            + await db.PurchaseLines.AsNoTracking().CountAsync(x => x.CatalogProductId == loserId, ct);
        var loserPackaging = await ApprovedPackagingSignatureAsync(loserId, ct);
        var survivorPackaging = await ApprovedPackagingSignatureAsync(survivorId, ct);
        if (history > 0 && (loserPackaging is null || survivorPackaging is null || loserPackaging != survivorPackaging))
            parts.Blockers.Add("وحدات الصنفين المعتمدة مش متطابقة، والصنف اللي هيندمج عنده مخزون/حركات؛ الدمج موقوف عشان الكميات ما تتحولش غلط.");
        if (history == 0 && loserPackaging != survivorPackaging)
            parts.Warnings.Add("وحدات الصنفين مختلفة، لكن الصنف اللي هيندمج مالوش مخزون/حركات؛ تعريف وحداته هيفضل محفوظ في تاريخه.");
        parts.Warnings.Add("هويات المخزون والتشغيلات مش هتتدمج في صف واحد؛ هتتنقل زي ما هي للصنف اللي هيفضل عشان التكلفة والصلاحية ما يضيعوش.");
        parts.Warnings.Add("تعريفات الوحدات والأسعار القديمة هتفضل على السجل الموقوف كتاريخ، والأسعار الفعالة القديمة هتتوقف.");
        await AddImpact(parts, "identifiers", "باركود وأكواد", db.ProductIdentifiers.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "stockIdentities", "هويات مخزون وتشغيلات", db.StockIdentities.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "stockMovements", "حركات مخزن", db.StockMovements.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "saleLines", "سطور بيع", db.SaleLines.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "returnLines", "سطور مرتجع بيع", db.SaleReturnLines.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "purchaseLines", "سطور شراء", db.PurchaseLines.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "purchaseOrderLines", "سطور طلبيات", db.PurchaseOrderLines.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "shortages", "نواقص", db.InventoryShortages.AsNoTracking().Where(x => x.ProductId == loserId), ct);
        await AddImpact(parts, "minimumStocks", "حدود نواقص", db.ProductStoreMinimumStocks.AsNoTracking().Where(x => x.ProductId == loserId), ct);
        await AddImpact(parts, "associations", "ارتباطات موردين", db.SupplierProductAssociations.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "labelQueue", "ليبل أسعار", db.ProductLabelPrintQueueItems.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "legacyMappings", "ربط النظام القديم", db.LegacyProductMappings.AsNoTracking().Where(x => x.TargetProductId == loserId), ct);
        await AddImpact(parts, "heldSaleLines", "سطور فواتير بيع معلقة/منتهية", db.HeldSaleLines.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "stockCountItems", "سطور جرد", db.StockCountItems.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        await AddImpact(parts, "stockCountScope", "نطاق جلسات جرد", db.StockCountScopeProducts.AsNoTracking().Where(x => x.CatalogProductId == loserId), ct);
        var identifierCollisions = await IdentifierCollisionCountAsync(loserId, survivorId, ct);
        if (identifierCollisions > 0)
            parts.Warnings.Add($"في {identifierCollisions} باركود/كود مكرر؛ النسخة المكررة هتتعلّم مرفوضة وتفضل محفوظة، والباركود هيشاور للصنف اللي هيفضل.");
        var loserPrices = await db.ProductSalePrices.AsNoTracking()
            .Where(x => x.CatalogProductId == loserId && x.Status == SalePriceStatus.Active).ToListAsync(ct);
        var survivorPrices = await db.ProductSalePrices.AsNoTracking()
            .Where(x => x.CatalogProductId == survivorId && x.Status == SalePriceStatus.Active).ToListAsync(ct);
        if (loserPrices.Any(lp => survivorPrices.All(sp => sp.UnitDefinitionId != lp.UnitDefinitionId || sp.Price != lp.Price)))
            parts.Conflicts.Add(new("prices", "سعر الجمهور الفعال", "أسعار الصنف اللي هيندمج", "أسعار الصنف اللي هيفضل", true));
        var loserKeys = loser.ActiveIngredients.Select(x => x.MatchKey).OrderBy(x => x).ToArray();
        var survivorKeys = survivor.ActiveIngredients.Select(x => x.MatchKey).OrderBy(x => x).ToArray();
        var alternativeDiffers = loser.AlternativeDataStatus != survivor.AlternativeDataStatus
            || loser.DosageFormCode != survivor.DosageFormCode || !loserKeys.SequenceEqual(survivorKeys);
        if (alternativeDiffers && (loser.AlternativeDataStatus == AlternativeDataStatus.Documented
                                   || survivor.AlternativeDataStatus == AlternativeDataStatus.Documented))
            parts.Conflicts.Add(new("alternativeData", "بيانات المادة والتركيز والشكل للبدائل",
                AlternativeLabel(loser), AlternativeLabel(survivor), true));
        AddContactConflicts(parts, "scientificName", "الاسم العلمي المرشح", loser.ScientificNameCandidate, survivor.ScientificNameCandidate);
        var minimumOverlap = await MinimumOverlapAsync(loserId, survivorId, ct);
        if (minimumOverlap > 0)
            parts.Conflicts.Add(new("minimumStock", "حد الناقص لنفس المخزن", "حد الصنف اللي هيندمج",
                "حد الصنف اللي هيفضل (أو الأكبر لو اخترت دمج)", true));
        var shortageOverlap = await ShortageOverlapAsync(loserId, survivorId, ct);
        if (shortageOverlap > 0)
            parts.Conflicts.Add(new("shortages", "نواقص معلقة لنفس المخزن والوحدة", "ناقص الصنف اللي هيندمج",
                "ناقص الصنف اللي هيفضل (أو مجموعهم لو اخترت دمج)", true));
        var associationOverlap = await AssociationOverlapAsync(loserId, survivorId, bySupplier: false, ct);
        if (associationOverlap.Count > 0)
        {
            parts.Warnings.Add($"في {associationOverlap.Count} مورد مرتبط بالصنفين؛ ارتباط الصنف القديم هيفضل محفوظ وموقوف.");
            if (associationOverlap.Any(x => x.TermsDiffer))
                parts.Conflicts.Add(new("associationTerms", "آخر سعر وخصم عند الموردين المشتركين",
                    "شروط الصنف اللي هيندمج", "شروط الصنف اللي هيفضل", true));
        }
        return parts;
    }

    // ---------- merge execution ----------

    private async Task<Dictionary<string, long>> MergeCustomerAsync(
        Guid loserId, Guid survivorId, IReadOnlyDictionary<string, string> choices, CancellationToken ct)
    {
        var loser = await db.Customers.SingleAsync(x => x.Id == loserId, ct);
        var survivor = await db.Customers.SingleAsync(x => x.Id == survivorId, ct);
        ApplyChoice(choices, "nameEn", () => survivor.NameEn = loser.NameEn);
        ApplyChoice(choices, "phone", () => survivor.Phone = loser.Phone);
        ApplyChoice(choices, "mobile", () => survivor.Mobile = loser.Mobile);
        ApplyChoice(choices, "telephone", () => survivor.Telephone = loser.Telephone);
        ApplyChoice(choices, "address", () => survivor.Address = loser.Address);
        survivor.NameEn ??= loser.NameEn; survivor.Phone ??= loser.Phone; survivor.Mobile ??= loser.Mobile;
        survivor.Telephone ??= loser.Telephone; survivor.Address ??= loser.Address;
        ApplyChoice(choices, "creditEligible", () => survivor.CreditEligible = loser.CreditEligible);
        ApplyChoice(choices, "creditLimit", () => survivor.CreditLimit = loser.CreditLimit);
        var counts = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["receivables"] = await db.CustomerReceivables.Where(x => x.CustomerId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, survivorId), ct),
            ["creditEntries"] = await db.CustomerCreditEntries.Where(x => x.CustomerId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, survivorId), ct),
            ["heldSales"] = await db.HeldSales.Where(x => x.CustomerId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, survivorId), ct),
            ["sales"] = await db.SaleDocuments.Where(x => x.CustomerId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, survivorId), ct),
            ["returns"] = await db.SaleReturns.Where(x => x.CustomerId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, survivorId), ct),
            ["legacySalesEvidence"] = await db.LegacySalesEvidence.Where(x => x.CustomerId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, survivorId), ct),
            ["legacyFinancialEvidence"] = await db.LegacyFinancialEvidence.Where(x => x.CustomerId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CustomerId, survivorId), ct),
            ["pendingOpening"] = await db.FinancialOpeningBalances.Where(x =>
                    x.TargetType == FinancialOpeningBalanceTargetType.Customer && x.TargetId == loserId
                    && x.Status == FinancialOpeningBalanceStatus.PendingApproval)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.TargetId, survivorId), ct),
        };
        loser.IsActive = false;
        loser.LegacyLifecycleReviewRequired = false;
        loser.UpdatedByUserId = currentUser.UserId; loser.UpdatedAtUtc = clock.UtcNow;
        survivor.UpdatedByUserId = currentUser.UserId; survivor.UpdatedAtUtc = clock.UtcNow;
        return counts;
    }

    private async Task<Dictionary<string, long>> MergeSupplierAsync(
        Guid loserId, Guid survivorId, IReadOnlyDictionary<string, string> choices, CancellationToken ct)
    {
        var loser = await db.Suppliers.SingleAsync(x => x.Id == loserId, ct);
        var survivor = await db.Suppliers.SingleAsync(x => x.Id == survivorId, ct);
        ApplyChoice(choices, "nameEn", () => survivor.NameEn = loser.NameEn);
        ApplyChoice(choices, "phone", () => survivor.Phone = loser.Phone);
        ApplyChoice(choices, "mobile", () => survivor.Mobile = loser.Mobile);
        ApplyChoice(choices, "telephone", () => survivor.Telephone = loser.Telephone);
        ApplyChoice(choices, "address", () => survivor.Address = loser.Address);
        ApplyChoice(choices, "companyCode", () => survivor.CompanyCode = loser.CompanyCode);
        survivor.NameEn ??= loser.NameEn; survivor.Phone ??= loser.Phone; survivor.Mobile ??= loser.Mobile;
        survivor.Telephone ??= loser.Telephone; survivor.Address ??= loser.Address; survivor.CompanyCode ??= loser.CompanyCode;
        ApplyChoice(choices, "maxPayableLimit", () => survivor.MaxPayableLimit = loser.MaxPayableLimit);
        var counts = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["purchaseDocuments"] = await db.PurchaseDocuments.Where(x => x.SupplierId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SupplierId, survivorId), ct),
            ["purchaseReturns"] = await db.PurchaseReturnDocuments.Where(x => x.SupplierId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SupplierId, survivorId), ct),
            ["payables"] = await db.SupplierPayables.Where(x => x.SupplierId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SupplierId, survivorId), ct),
            ["purchaseOrders"] = await db.PurchaseOrders.Where(x => x.SupplierId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SupplierId, survivorId), ct),
            ["preferredShortages"] = await db.InventoryShortages.Where(x => x.PreferredSupplierId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.PreferredSupplierId, survivorId), ct),
            ["legacyPurchaseEvidence"] = await db.LegacyPurchaseEvidence.Where(x => x.SupplierId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SupplierId, survivorId), ct),
            ["legacyFinancialEvidence"] = await db.LegacyFinancialEvidence.Where(x => x.SupplierId == loserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SupplierId, survivorId), ct),
            ["pendingOpening"] = await db.FinancialOpeningBalances.Where(x =>
                    x.TargetType == FinancialOpeningBalanceTargetType.Supplier && x.TargetId == loserId
                    && x.Status == FinancialOpeningBalanceStatus.PendingApproval)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.TargetId, survivorId), ct),
        };
        counts["associations"] = await MergeAssociationsAsync(loserId, survivorId, bySupplier: true,
            choices.GetValueOrDefault("associationTerms") == "Loser", ct);
        loser.Lifecycle = SupplierLifecycle.Inactive;
        loser.LegacyReviewReason = "اندمج في مورد آخر؛ السجل محفوظ كتاريخ ومرجع.";
        loser.UpdatedByUserId = currentUser.UserId; loser.UpdatedAtUtc = clock.UtcNow;
        survivor.UpdatedByUserId = currentUser.UserId; survivor.UpdatedAtUtc = clock.UtcNow;
        return counts;
    }

    private async Task<Dictionary<string, long>> MergeProductAsync(
        Guid loserId, Guid survivorId, IReadOnlyDictionary<string, string> choices, CancellationToken ct)
    {
        var loser = await db.CatalogProducts.Include(x => x.ActiveIngredients).SingleAsync(x => x.Id == loserId, ct);
        var survivor = await db.CatalogProducts.Include(x => x.ActiveIngredients).SingleAsync(x => x.Id == survivorId, ct);
        ApplyChoice(choices, "scientificName", () => survivor.ScientificNameCandidate = loser.ScientificNameCandidate);
        survivor.ScientificNameCandidate ??= loser.ScientificNameCandidate;
        if (choices.GetValueOrDefault("alternativeData") == "Loser")
        {
            db.ProductActiveIngredients.RemoveRange(survivor.ActiveIngredients);
            await db.SaveChangesAsync(ct);
            survivor.DosageFormCode = loser.DosageFormCode;
            survivor.AlternativeDataStatus = loser.AlternativeDataStatus;
            survivor.AlternativeDataVerifiedByUserId = loser.AlternativeDataVerifiedByUserId;
            survivor.AlternativeDataVerifiedAtUtc = loser.AlternativeDataVerifiedAtUtc;
            foreach (var ingredient in loser.ActiveIngredients)
                db.ProductActiveIngredients.Add(new ProductActiveIngredient
                {
                    Id = Guid.NewGuid(), CatalogProductId = survivorId,
                    IngredientName = ingredient.IngredientName,
                    IngredientNormalized = ingredient.IngredientNormalized,
                    StrengthValue = ingredient.StrengthValue,
                    StrengthUnitCode = ingredient.StrengthUnitCode,
                    StrengthText = ingredient.StrengthText, MatchKey = ingredient.MatchKey,
                    CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow,
                });
        }
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        counts["identifiersRejected"] = await RejectCollidingIdentifiersAsync(loserId, survivorId, ct);
        counts["identifiers"] = await db.ProductIdentifiers.Where(x => x.CatalogProductId == loserId && x.ReviewState != "REJECTED")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId)
                .SetProperty(x => x.UpdatedAtUtc, clock.UtcNow), ct);
        counts["stockIdentities"] = await db.StockIdentities.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId)
                .SetProperty(x => x.UpdatedByUserId, currentUser.UserId)
                .SetProperty(x => x.UpdatedAtUtc, clock.UtcNow), ct);
        counts["stockMovements"] = await db.StockMovements.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["saleLines"] = await db.SaleLines.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["returnLines"] = await db.SaleReturnLines.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["heldSaleLines"] = await db.HeldSaleLines.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["purchaseLines"] = await db.PurchaseLines.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["purchaseOrderLines"] = await db.PurchaseOrderLines.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["stockCountItems"] = await db.StockCountItems.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["stockCountScope"] = await db.StockCountScopeProducts.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["labelQueue"] = await db.ProductLabelPrintQueueItems.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["legacyMappings"] = await db.LegacyProductMappings.Where(x => x.TargetProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TargetProductId, survivorId)
                .SetProperty(x => x.UpdatedAtUtc, clock.UtcNow), ct);
        counts["legacySalesLineEvidence"] = await db.LegacySalesLineEvidence.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["legacyPurchaseLineEvidence"] = await db.LegacyPurchaseLineEvidence.Where(x => x.CatalogProductId == loserId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogProductId, survivorId), ct);
        counts["associations"] = await MergeAssociationsAsync(loserId, survivorId, bySupplier: false,
            choices.GetValueOrDefault("associationTerms") == "Loser", ct);
        counts["minimumStocks"] = await MergeMinimumStocksAsync(loserId, survivorId,
            choices.GetValueOrDefault("minimumStock") ?? "Survivor", ct);
        counts["shortages"] = await MergeShortagesAsync(loserId, survivorId,
            choices.GetValueOrDefault("shortages") ?? "Survivor", ct);
        counts["pricesCopied"] = await MergePricesAsync(loserId, survivorId,
            choices.GetValueOrDefault("prices") == "Loser", ct);
        loser.Lifecycle = ProductLifecycle.Retired;
        loser.LegacyOperationalReviewReason = "اندمج في صنف آخر؛ السجل والوحدات والأسعار القديمة محفوظة كتاريخ.";
        loser.UpdatedByUserId = currentUser.UserId; loser.UpdatedAtUtc = clock.UtcNow;
        survivor.UpdatedByUserId = currentUser.UserId; survivor.UpdatedAtUtc = clock.UtcNow;
        return counts;
    }

    private async Task<long> MergeAssociationsAsync(Guid loserId, Guid survivorId, bool bySupplier,
        bool useLoserTerms, CancellationToken ct)
    {
        var loserRows = bySupplier
            ? await db.SupplierProductAssociations.Where(x => x.SupplierId == loserId).ToListAsync(ct)
            : await db.SupplierProductAssociations.Where(x => x.CatalogProductId == loserId).ToListAsync(ct);
        var survivorRows = bySupplier
            ? await db.SupplierProductAssociations.Where(x => x.SupplierId == survivorId).ToListAsync(ct)
            : await db.SupplierProductAssociations.Where(x => x.CatalogProductId == survivorId).ToListAsync(ct);
        long moved = 0;
        foreach (var row in loserRows)
        {
            var overlap = survivorRows.FirstOrDefault(x => bySupplier
                ? x.CatalogProductId == row.CatalogProductId
                : x.SupplierId == row.SupplierId);
            if (overlap is null)
            {
                if (bySupplier) row.SupplierId = survivorId; else row.CatalogProductId = survivorId;
                row.UpdatedAtUtc = clock.UtcNow;
                moved++;
            }
            else
            {
                if (useLoserTerms)
                {
                    overlap.SupplierProductCode = row.SupplierProductCode ?? overlap.SupplierProductCode;
                    overlap.LastBuyPrice = row.LastBuyPrice; overlap.LastPublicPrice = row.LastPublicPrice;
                    overlap.LastDiscountPercent = row.LastDiscountPercent;
                    overlap.LastTermsAtUtc = row.LastTermsAtUtc; overlap.LastPurchaseLineId = row.LastPurchaseLineId;
                    overlap.IsActive = overlap.IsActive || row.IsActive;
                    overlap.UpdatedAtUtc = clock.UtcNow;
                }
                row.IsActive = false;
                row.LegacyReviewReason = "ارتباط مكرر بعد دمج؛ محفوظ كتاريخ ومش فعال.";
                row.UpdatedAtUtc = clock.UtcNow;
            }
        }
        return moved;
    }

    private async Task<long> MergeMinimumStocksAsync(Guid loserId, Guid survivorId, string choice, CancellationToken ct)
    {
        var loserRows = await db.ProductStoreMinimumStocks.Where(x => x.ProductId == loserId).ToListAsync(ct);
        var survivorRows = await db.ProductStoreMinimumStocks.Where(x => x.ProductId == survivorId).ToListAsync(ct);
        long moved = 0;
        foreach (var row in loserRows)
        {
            var overlap = survivorRows.FirstOrDefault(x => x.StoreId == row.StoreId);
            if (overlap is null)
            {
                row.ProductId = survivorId; row.UpdatedByUserId = currentUser.UserId ?? row.UpdatedByUserId;
                row.UpdatedAtUtc = clock.UtcNow; moved++;
            }
            else if (choice == "Loser")
            {
                overlap.UnitDefinitionId = row.UnitDefinitionId;
                overlap.MinimumNumerator = row.MinimumNumerator; overlap.MinimumDenominator = row.MinimumDenominator;
                overlap.TargetNumerator = row.TargetNumerator; overlap.TargetDenominator = row.TargetDenominator;
                overlap.UpdatedByUserId = currentUser.UserId ?? overlap.UpdatedByUserId; overlap.UpdatedAtUtc = clock.UtcNow;
            }
            else if (choice == "Combine" && overlap.UnitDefinitionId != row.UnitDefinitionId)
            {
                throw new ApplicationConflictException("حد الناقص عند الصنفين بوحدات مختلفة؛ اختيار الدمج مش آمن هنا. اختار حد الصنف اللي هيفضل أو حد الصنف اللي هيندمج.");
            }
            else if (choice == "Combine" && overlap.UnitDefinitionId == row.UnitDefinitionId)
            {
                var loserMin = ReadRational(row.MinimumNumerator, row.MinimumDenominator);
                var survivorMin = ReadRational(overlap.MinimumNumerator, overlap.MinimumDenominator);
                var max = Compare(loserMin, survivorMin) > 0 ? loserMin : survivorMin;
                overlap.MinimumNumerator = max.Numerator.ToString(CultureInfo.InvariantCulture);
                overlap.MinimumDenominator = max.Denominator.ToString(CultureInfo.InvariantCulture);
                var loserTarget = row.TargetNumerator is null ? (ExactRational?)null : ReadRational(row.TargetNumerator, row.TargetDenominator);
                var survivorTarget = overlap.TargetNumerator is null ? (ExactRational?)null : ReadRational(overlap.TargetNumerator, overlap.TargetDenominator);
                var target = loserTarget.HasValue && survivorTarget.HasValue
                    ? (Compare(loserTarget.Value, survivorTarget.Value) > 0 ? loserTarget : survivorTarget)
                    : loserTarget ?? survivorTarget;
                overlap.TargetNumerator = target?.Numerator.ToString(CultureInfo.InvariantCulture);
                overlap.TargetDenominator = target?.Denominator.ToString(CultureInfo.InvariantCulture);
                overlap.UpdatedByUserId = currentUser.UserId ?? overlap.UpdatedByUserId; overlap.UpdatedAtUtc = clock.UtcNow;
            }
            // Overlapping loser minimum stays on the retired product as history.
        }
        return moved;
    }

    private async Task<long> MergeShortagesAsync(Guid loserId, Guid survivorId, string choice, CancellationToken ct)
    {
        var loserRows = await db.InventoryShortages.Where(x => x.ProductId == loserId).ToListAsync(ct);
        var survivorPending = await db.InventoryShortages
            .Where(x => x.ProductId == survivorId && x.Status == InventoryShortageStatus.Pending).ToListAsync(ct);
        long moved = 0;
        foreach (var row in loserRows)
        {
            var overlap = row.Status == InventoryShortageStatus.Pending
                ? survivorPending.FirstOrDefault(x => x.StoreId == row.StoreId && x.UnitDefinitionId == row.UnitDefinitionId)
                : null;
            if (overlap is null)
            {
                row.ProductId = survivorId; row.UpdatedAtUtc = clock.UtcNow; moved++;
                if (row.Status == InventoryShortageStatus.Pending) survivorPending.Add(row);
            }
            else
            {
                if (choice == "Combine")
                {
                    var sum = ReadRational(overlap.RequestedNumerator, overlap.RequestedDenominator)
                        .Add(ReadRational(row.RequestedNumerator, row.RequestedDenominator));
                    overlap.RequestedNumerator = sum.Numerator.ToString(CultureInfo.InvariantCulture);
                    overlap.RequestedDenominator = sum.Denominator.ToString(CultureInfo.InvariantCulture);
                    overlap.UpdatedAtUtc = clock.UtcNow;
                }
                else if (choice == "Loser")
                {
                    overlap.RequestedNumerator = row.RequestedNumerator;
                    overlap.RequestedDenominator = row.RequestedDenominator;
                    overlap.PreferredSupplierId = row.PreferredSupplierId ?? overlap.PreferredSupplierId;
                    overlap.UpdatedAtUtc = clock.UtcNow;
                }
                row.Status = InventoryShortageStatus.Cancelled;
                row.ResolutionReason = "اتلغى بعد دمج صنف مكرر؛ الطلب اتنقل/اتجمع عند الصنف اللي فضل.";
                row.ResolvedByUserId = currentUser.UserId; row.ResolvedAtUtc = clock.UtcNow; row.UpdatedAtUtc = clock.UtcNow;
            }
        }
        return moved;
    }

    private async Task<long> MergePricesAsync(Guid loserId, Guid survivorId, bool useLoserPrices, CancellationToken ct)
    {
        var loserPrices = await db.ProductSalePrices
            .Where(x => x.CatalogProductId == loserId && x.Status == SalePriceStatus.Active).ToListAsync(ct);
        var survivorPrices = await db.ProductSalePrices
            .Where(x => x.CatalogProductId == survivorId && x.Status == SalePriceStatus.Active).ToListAsync(ct);
        long copied = 0;
        foreach (var price in loserPrices)
        {
            price.Status = SalePriceStatus.Retired;
            price.EffectiveToUtc ??= clock.UtcNow;
            if (!useLoserPrices) continue;
            var existing = survivorPrices.FirstOrDefault(x => x.UnitDefinitionId == price.UnitDefinitionId);
            if (existing is not null && existing.Price == price.Price) continue;
            if (existing is not null)
            {
                existing.Status = SalePriceStatus.Retired;
                existing.EffectiveToUtc ??= clock.UtcNow;
            }
            db.ProductSalePrices.Add(new ProductSalePrice
            {
                Id = Guid.NewGuid(), CatalogProductId = survivorId,
                UnitDefinitionId = price.UnitDefinitionId, Price = price.Price,
                PriceKind = price.PriceKind, BaseUnitDefinitionId = price.BaseUnitDefinitionId,
                Currency = price.Currency, Status = SalePriceStatus.Active,
                EffectiveFromUtc = clock.UtcNow, CreatedByUserId = currentUser.UserId,
                CreatedAtUtc = clock.UtcNow,
            });
            copied++;
        }
        return copied;
    }

    private async Task<long> RejectCollidingIdentifiersAsync(Guid loserId, Guid survivorId, CancellationToken ct)
    {
        var loserRows = await db.ProductIdentifiers.Where(x => x.CatalogProductId == loserId).ToListAsync(ct);
        var otherKeys = (await db.ProductIdentifiers.AsNoTracking()
                .Where(x => x.CatalogProductId != loserId && x.ReviewState != "REJECTED")
                .Select(x => new { x.Kind, x.NormalizedValue }).ToListAsync(ct))
            .Select(x => $"{x.Kind}|{x.NormalizedValue}").ToHashSet(StringComparer.Ordinal);
        long rejected = 0;
        foreach (var row in loserRows.Where(x => x.ReviewState != "REJECTED"))
        {
            if (!otherKeys.Contains($"{row.Kind}|{row.NormalizedValue}")) continue;
            row.ReviewState = "REJECTED";
            row.UpdatedAtUtc = clock.UtcNow;
            rejected++;
        }
        return rejected;
    }

    // ---------- candidates / summaries ----------

    private async Task<List<CandidateSeed>> ProductSeedsAsync(CancellationToken ct)
    {
        var products = await db.CatalogProducts.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc)
            .Take(5000).ToListAsync(ct);
        var ids = products.Select(x => x.Id).ToArray();
        var identifiers = ids.Length == 0 ? [] : await db.ProductIdentifiers.AsNoTracking()
            .Where(x => ids.Contains(x.CatalogProductId) && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
            .ToListAsync(ct);
        return products.Select(product =>
        {
            var own = identifiers.Where(x => x.CatalogProductId == product.Id).ToList();
            var code = own.FirstOrDefault(x => x.Kind == "PrintBarcode")?.RawValue
                ?? own.FirstOrDefault(x => x.Kind == "ProductCode")?.RawValue;
            var summary = new DuplicateRecordSummary(product.Id, code, product.NameAr, product.NameEn, null,
                product.Lifecycle.ToString(), product.LegacySourceId, product.UpdatedAtUtc);
            var keys = NameKeys(product.NameAr, product.NameEn);
            if (!string.IsNullOrWhiteSpace(product.ScientificNameCandidate))
                keys.Add(new($"scientific:{NormalizeName(product.ScientificNameCandidate)}", "نفس الاسم العلمي المرشح", 40));
            keys.AddRange(own.Select(x => new CandidateKey($"identifier:{x.Kind}:{x.NormalizedValue}",
                $"نفس الباركود/الكود ({x.RawValue})", 100)));
            return new CandidateSeed(summary, keys);
        }).ToList();
    }

    private async Task<List<CandidateSeed>> CustomerSeedsAsync(CancellationToken ct)
    {
        var rows = await db.Customers.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).Take(5000).ToListAsync(ct);
        return rows.Select(row =>
        {
            var keys = NameKeys(row.NameAr, row.NameEn);
            foreach (var phone in new[] { row.Phone, row.Mobile, row.Telephone })
            {
                var normalized = NormalizePhone(phone);
                if (normalized.Length >= 7) keys.Add(new($"phone:{normalized}", "نفس رقم التليفون", 70));
            }
            return new CandidateSeed(Summary(row), keys);
        }).ToList();
    }

    private async Task<List<CandidateSeed>> SupplierSeedsAsync(CancellationToken ct)
    {
        var rows = await db.Suppliers.AsNoTracking().OrderByDescending(x => x.UpdatedAtUtc).Take(5000).ToListAsync(ct);
        return rows.Select(row =>
        {
            var keys = NameKeys(row.NameAr, row.NameEn);
            foreach (var phone in new[] { row.Phone, row.Mobile, row.Telephone })
            {
                var normalized = NormalizePhone(phone);
                if (normalized.Length >= 7) keys.Add(new($"phone:{normalized}", "نفس رقم التليفون", 70));
            }
            if (!string.IsNullOrWhiteSpace(row.CompanyCode))
                keys.Add(new($"company:{NormCode(row.CompanyCode)}", "نفس كود الشركة", 80));
            return new CandidateSeed(Summary(row), keys);
        }).ToList();
    }

    private async Task<DuplicateRecordSummary> ProductSummaryAsync(CatalogProduct product, CancellationToken ct)
    {
        var code = await db.ProductIdentifiers.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id && x.ReviewState != "REJECTED")
            .OrderByDescending(x => x.Kind == "PrintBarcode").ThenBy(x => x.CreatedAtUtc)
            .Select(x => x.RawValue).FirstOrDefaultAsync(ct);
        return new DuplicateRecordSummary(product.Id, code, product.NameAr, product.NameEn, null,
            product.Lifecycle.ToString(), product.LegacySourceId, product.UpdatedAtUtc);
    }

    private static DuplicateRecordSummary Summary(Customer x) => new(x.Id, x.Code, x.NameAr, x.NameEn,
        x.Mobile ?? x.Phone ?? x.Telephone, x.IsActive ? "Active" : "Inactive", x.LegacySourceId, x.UpdatedAtUtc);
    private static DuplicateRecordSummary Summary(Supplier x) => new(x.Id, x.Code, x.NameAr, x.NameEn,
        x.Mobile ?? x.Phone ?? x.Telephone, x.Lifecycle.ToString(), x.LegacySourceId, x.UpdatedAtUtc);

    // ---------- helpers ----------

    private static readonly PurchaseDocumentStatus[] InFlightPurchaseStatuses =
        [PurchaseDocumentStatus.Draft, PurchaseDocumentStatus.Review, PurchaseDocumentStatus.Approved,
         PurchaseDocumentStatus.Receiving, PurchaseDocumentStatus.PostingFailed, PurchaseDocumentStatus.Held];
    private static readonly PurchaseReturnStatus[] InFlightReturnStatuses =
        [PurchaseReturnStatus.Draft, PurchaseReturnStatus.Posting, PurchaseReturnStatus.PostingFailed,
         PurchaseReturnStatus.FinancialPostingPending];

    private bool CanReview(string type) => currentUser.HasPermission("duplicates.review") && type switch
    {
        ProductType => currentUser.HasPermission("products.catalog.view"),
        CustomerType => currentUser.HasPermission("customers.view"),
        _ => currentUser.HasPermission("suppliers.view"),
    };

    private void RequireReview(string type)
    {
        if (!CanReview(type)) throw new ApplicationForbiddenException();
    }

    private void RequireMerge(string type)
    {
        Require("duplicates.merge");
        RequireReview(type);
        if (type == CustomerType) Require("customers.financial.view");
        if (type == SupplierType) Require("purchases.financial.view");
    }

    private void Require(string permission)
    {
        if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException();
    }

    private async Task LockMasterRowsAsync(string type, Guid loserId, Guid survivorId, CancellationToken ct)
    {
        var (table, idColumn) = type switch
        {
            CustomerType => ("customers", "id"),
            SupplierType => ("suppliers", "\"Id\""),
            _ => ("catalog_products", "id"),
        };
        foreach (var id in new[] { loserId, survivorId }.OrderBy(x => x))
        {
            // Table/column are fixed internal constants, never user input.
            var sql = $"SELECT {idColumn} FROM {table} WHERE {idColumn} = {{0}} FOR UPDATE";
            await db.Database.ExecuteSqlRawAsync(sql, [id], ct);
        }
    }

    private async Task AdvisoryLockAsync(string key, CancellationToken ct)
        => await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);

    private async Task<long> OpeningCountAsync(FinancialOpeningBalanceTargetType type, Guid targetId,
        FinancialOpeningBalanceStatus status, CancellationToken ct)
        => await db.FinancialOpeningBalances.AsNoTracking().LongCountAsync(
            x => x.TargetType == type && x.TargetId == targetId && x.Status == status, ct);

    private async Task<decimal> CustomerSignedBalanceAsync(Guid customerId, CancellationToken ct)
    {
        var owed = await db.CustomerReceivables.AsNoTracking().Where(x => x.CustomerId == customerId)
            .SumAsync(x => (decimal?)x.OutstandingAmount, ct) ?? 0m;
        var credit = await db.CustomerCreditEntries.AsNoTracking().Where(x => x.CustomerId == customerId)
            .SumAsync(x => (decimal?)x.RemainingAmount, ct) ?? 0m;
        return owed - credit;
    }

    private async Task<decimal> SupplierBalanceAsync(Guid supplierId, CancellationToken ct)
        => await db.SupplierPayables.AsNoTracking().Where(x => x.SupplierId == supplierId)
            .SumAsync(x => (decimal?)x.OutstandingAmount, ct) ?? 0m;

    private async Task<string?> ApprovedPackagingSignatureAsync(Guid productId, CancellationToken ct)
    {
        var definition = await db.ProductPackagingDefinitions.AsNoTracking().Include(x => x.Levels)
            .Where(x => x.CatalogProductId == productId && x.Status == PackagingDefinitionStatus.Approved)
            .OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
        if (definition is null) return null;
        return string.Join(";", definition.Levels.OrderBy(x => x.LevelOrder).Select(x =>
            $"{x.LevelOrder}:{x.UnitDefinitionId}:{x.UnitsPerReferenceUnit.ToString(CultureInfo.InvariantCulture)}:{x.Sellable}:{x.Purchasable}"));
    }

    private async Task<int> IdentifierCollisionCountAsync(Guid loserId, Guid survivorId, CancellationToken ct)
    {
        var loserKeys = await db.ProductIdentifiers.AsNoTracking()
            .Where(x => x.CatalogProductId == loserId && x.ReviewState != "REJECTED")
            .Select(x => x.Kind + "|" + x.NormalizedValue).ToListAsync(ct);
        if (loserKeys.Count == 0) return 0;
        var otherKeys = (await db.ProductIdentifiers.AsNoTracking()
                .Where(x => x.CatalogProductId != loserId && x.ReviewState != "REJECTED")
                .Select(x => x.Kind + "|" + x.NormalizedValue).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        return loserKeys.Count(otherKeys.Contains);
    }

    private async Task<int> MinimumOverlapAsync(Guid loserId, Guid survivorId, CancellationToken ct)
    {
        var loserStores = await db.ProductStoreMinimumStocks.AsNoTracking().Where(x => x.ProductId == loserId)
            .Select(x => x.StoreId).ToListAsync(ct);
        if (loserStores.Count == 0) return 0;
        return await db.ProductStoreMinimumStocks.AsNoTracking()
            .CountAsync(x => x.ProductId == survivorId && loserStores.Contains(x.StoreId), ct);
    }

    private async Task<int> ShortageOverlapAsync(Guid loserId, Guid survivorId, CancellationToken ct)
    {
        var loser = await db.InventoryShortages.AsNoTracking()
            .Where(x => x.ProductId == loserId && x.Status == InventoryShortageStatus.Pending)
            .Select(x => new { x.StoreId, x.UnitDefinitionId }).ToListAsync(ct);
        if (loser.Count == 0) return 0;
        var survivor = await db.InventoryShortages.AsNoTracking()
            .Where(x => x.ProductId == survivorId && x.Status == InventoryShortageStatus.Pending)
            .Select(x => new { x.StoreId, x.UnitDefinitionId }).ToListAsync(ct);
        return loser.Count(x => survivor.Any(y => y.StoreId == x.StoreId && y.UnitDefinitionId == x.UnitDefinitionId));
    }

    private async Task<List<AssociationOverlap>> AssociationOverlapAsync(
        Guid loserId, Guid survivorId, bool bySupplier, CancellationToken ct)
    {
        var loserRows = bySupplier
            ? await db.SupplierProductAssociations.AsNoTracking().Where(x => x.SupplierId == loserId).ToListAsync(ct)
            : await db.SupplierProductAssociations.AsNoTracking().Where(x => x.CatalogProductId == loserId).ToListAsync(ct);
        var survivorRows = bySupplier
            ? await db.SupplierProductAssociations.AsNoTracking().Where(x => x.SupplierId == survivorId).ToListAsync(ct)
            : await db.SupplierProductAssociations.AsNoTracking().Where(x => x.CatalogProductId == survivorId).ToListAsync(ct);
        var result = new List<AssociationOverlap>();
        foreach (var row in loserRows)
        {
            var overlap = survivorRows.FirstOrDefault(x => bySupplier
                ? x.CatalogProductId == row.CatalogProductId
                : x.SupplierId == row.SupplierId);
            if (overlap is null) continue;
            result.Add(new AssociationOverlap(
                row.SupplierProductCode != overlap.SupplierProductCode
                || row.LastBuyPrice != overlap.LastBuyPrice
                || row.LastPublicPrice != overlap.LastPublicPrice
                || row.LastDiscountPercent != overlap.LastDiscountPercent));
        }
        return result;
    }

    private static async Task AddImpact<T>(PreviewParts parts, string key, string label,
        IQueryable<T> query, CancellationToken ct)
    {
        var count = await query.LongCountAsync(ct);
        if (count > 0) parts.Impacts.Add(new DuplicateImpactResponse(key, label, count, "هيتنقل للسجل اللي هيفضل."));
    }

    private static void AddContactConflicts(PreviewParts parts, string key, string label,
        string? loserValue, string? survivorValue)
    {
        if (!string.IsNullOrWhiteSpace(loserValue) && !string.IsNullOrWhiteSpace(survivorValue)
            && !string.Equals(loserValue.Trim(), survivorValue.Trim(), StringComparison.OrdinalIgnoreCase))
            parts.Conflicts.Add(new DuplicateConflictResponse(key, label, loserValue, survivorValue, true));
    }

    private static void ApplyChoice(IReadOnlyDictionary<string, string> choices, string key, Action applyLoser)
    {
        if (choices.GetValueOrDefault(key) == "Loser") applyLoser();
    }

    private static bool IsAllowedChoice(string key, string choice) => key switch
    {
        "minimumStock" or "shortages" => choice is "Survivor" or "Loser" or "Combine",
        _ => choice is "Survivor" or "Loser",
    };

    private static Dictionary<string, string> NormalizeChoices(Dictionary<string, string>? choices)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in choices ?? [])
        {
            var normalized = value?.Trim();
            if (string.IsNullOrWhiteSpace(key) || normalized is not ("Survivor" or "Loser" or "Combine"))
                throw Validation("choices", "اختيارات الدمج لازم تكون: اللي هيفضل، أو اللي هيندمج، أو دمج القيمتين في حدود النواقص.");
            result[key.Trim()] = normalized;
        }
        return result;
    }

    private static DuplicateMergeResponse Replay(DuplicateMerge merge)
    {
        var counts = JsonSerializer.Deserialize<Dictionary<string, long>>(merge.RepointCountsJson) ?? [];
        return new DuplicateMergeResponse(merge.Id, merge.EntityType, merge.LoserId, merge.SurvivorId,
            true, counts, "الدمج ده اتنفذ قبل كده؛ رجعنا نفس النتيجة من غير تكرار.");
    }

    private static string NormalizeType(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "product" or "products" or "صنف" or "أصناف" => ProductType,
        "customer" or "customers" or "عميل" or "عملاء" => CustomerType,
        "supplier" or "suppliers" or "مورد" or "موردين" => SupplierType,
        _ => throw Validation("entityType", "نوع السجل لازم يكون صنف أو عميل أو مورد."),
    };

    private static List<CandidateKey> NameKeys(string? nameAr, string? nameEn)
    {
        var keys = new List<CandidateKey>();
        var ar = NormalizeName(nameAr);
        if (ar.Length >= 4) keys.Add(new($"name:{ar}", "نفس الاسم", 50));
        var en = NormalizeName(nameEn);
        if (en.Length >= 4 && en != ar) keys.Add(new($"name:{en}", "نفس الاسم بالإنجليزية", 50));
        return keys;
    }

    internal static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var builder = new StringBuilder();
        var lastSpace = true;
        foreach (var raw in value.Trim().Normalize(NormalizationForm.FormC).ToLowerInvariant())
        {
            var ch = raw switch
            {
                'أ' or 'إ' or 'آ' => 'ا',
                'ة' => 'ه',
                'ى' => 'ي',
                'ؤ' => 'و',
                'ئ' => 'ي',
                'ـ' => '\0',
                _ => raw,
            };
            if (ch == '\0' || char.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
                lastSpace = false;
            }
            else if (!lastSpace)
            {
                builder.Append(' ');
                lastSpace = true;
            }
        }
        return builder.ToString().Trim();
    }

    internal static string NormalizePhone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("0020", StringComparison.Ordinal)) digits = digits[4..];
        else if (digits.StartsWith("20", StringComparison.Ordinal) && digits.Length >= 12) digits = digits[2..];
        return digits.TrimStart('0');
    }

    private static string NormCode(string? value) => (value ?? string.Empty).Trim().ToUpperInvariant();
    private static bool IsGenericCash(Customer customer)
    {
        var text = NormalizeName(customer.Code + " " + customer.NameAr + " " + customer.NameEn);
        return text.Contains("نقدي") || text.Contains("cash") || text.Contains("walk");
    }

    private static string AlternativeLabel(CatalogProduct product)
        => product.AlternativeDataStatus == AlternativeDataStatus.Documented
            ? $"{product.DosageFormCode}: {string.Join(" + ", product.ActiveIngredients.Select(x => x.IngredientName + " " + x.StrengthText))}"
            : "مش موثقة";

    private static ExactRational ReadRational(string? numerator, string? denominator)
        => ExactRational.TryCreate(
            System.Numerics.BigInteger.Parse(numerator ?? "0", CultureInfo.InvariantCulture),
            System.Numerics.BigInteger.Parse(denominator ?? "1", CultureInfo.InvariantCulture), out var value)
            ? value : ExactRational.Zero;

    private static int Compare(ExactRational left, ExactRational right)
        => (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);

    private static string Money(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    private static string MoneyOrUnlimited(decimal? value) => value.HasValue ? Money(value.Value) + " جنيه" : "مفتوح بدون حد";
    private static string Hash(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private static string Required(string? value, string field, int minLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.Length < minLength)
            throw Validation(field, "الحقل ده مطلوب وبطول كافي عشان العملية تبقى واضحة في المراجعة.");
        return trimmed;
    }

    private static ApplicationValidationException Validation(string field, string message)
        => new(new Dictionary<string, string[]> { [field] = [message] });

    private sealed record CandidateKey(string Key, string SignalAr, int Score);
    private sealed record CandidateSeed(DuplicateRecordSummary Summary, List<CandidateKey> Keys);
    private sealed record AssociationOverlap(bool TermsDiffer);
    private sealed record PreviewData(DuplicatePreviewResponse Response, string BeforeJson);

    private sealed class PairAccumulator(string type, DuplicateRecordSummary left, DuplicateRecordSummary right)
    {
        public string Type { get; } = type;
        public DuplicateRecordSummary Left { get; } = left;
        public DuplicateRecordSummary Right { get; } = right;
        public HashSet<string> Signals { get; } = new(StringComparer.Ordinal);
        public int Score { get; private set; }
        public void Add(string signal, int score)
        {
            if (Signals.Add(signal)) Score += score;
        }
    }

    private sealed class PreviewParts(DuplicateRecordSummary loser, DuplicateRecordSummary survivor)
    {
        public DuplicateRecordSummary Loser { get; } = loser;
        public DuplicateRecordSummary Survivor { get; } = survivor;
        public List<string> Blockers { get; } = [];
        public List<string> Warnings { get; } = [];
        public List<DuplicateImpactResponse> Impacts { get; } = [];
        public List<DuplicateConflictResponse> Conflicts { get; } = [];
    }
}
