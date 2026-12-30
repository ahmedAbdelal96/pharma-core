using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Inventory.Services;

/// <summary>
/// Purchase-expectation safety, FEFO sale allocation and the random/full
/// stock-count product flow. Kept as a partial of InventoryCoreService so it
/// shares the exact posting core, cost layers, locks and audit boundary.
/// </summary>
public sealed partial class InventoryCoreService
{
    private sealed record PurchaseExpectation(
        Guid CatalogProductId,
        Guid StoreLocationId,
        Guid UnitDefinitionId,
        DateOnly? ExpiryDate,
        bool ExpirySpecified,
        string? BatchReference,
        bool BatchSpecified,
        BatchIdentityStatus? BatchIdentityStatus,
        bool IsExpiryTracked);

    private static PurchaseExpectation BuildPurchaseExpectation(
        Guid productId, Guid storeId, Guid unitId, DateOnly? lineExpiry, string? lineBatch, bool isExpiryTracked)
    {
        var batch = Clean(lineBatch);
        BatchIdentityStatus? status = batch is not null
            ? BatchIdentityStatus.Verified
            : lineExpiry.HasValue ? BatchIdentityStatus.ExpiryOnly : null;
        return new PurchaseExpectation(
            productId, storeId, unitId,
            lineExpiry, lineExpiry.HasValue,
            batch, batch is not null,
            status, isExpiryTracked);
    }

    private static void CrossCheckCallerExpectation(
        PurchaseExpectation expected,
        Guid? callerProductId, Guid? callerStoreId,
        DateOnly? callerExpiry, bool callerExpirySpecified,
        string? callerBatch, bool callerBatchSpecified)
    {
        if (callerProductId.HasValue && callerProductId.Value != expected.CatalogProductId)
            throw new ApplicationConflictException("الصنف المتوقع من المستدعي لا يطابق صنف سطر الشراء.");
        if (callerStoreId.HasValue && callerStoreId.Value != expected.StoreLocationId)
            throw new ApplicationConflictException("المخزن المتوقع من المستدعي لا يطابق مخزن فاتورة الشراء.");
        if (callerExpirySpecified && expected.ExpirySpecified && callerExpiry != expected.ExpiryDate)
            throw new ApplicationConflictException("تاريخ الصلاحية المتوقع من المستدعي لا يطابق سطر الشراء.");
        if (callerBatchSpecified && expected.BatchSpecified
            && !string.Equals(Clean(callerBatch), expected.BatchReference, StringComparison.Ordinal))
            throw new ApplicationConflictException("التشغيلة المتوقعة من المستدعي لا تطابق سطر الشراء.");
    }

    private async Task<bool> IsExpiryTrackedAsync(Guid productId, CancellationToken cancellationToken)
        => await dbContext.CatalogProducts.AsNoTracking()
            .Where(item => item.Id == productId)
            .Select(item => item.IsExpiryTracked)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<PurchaseExpectation> ResolvePurchaseReceiptExpectationAsync(
        InventoryPurchaseReceiptPostingRequest request, ExactRational paid, ExactRational bonus, CancellationToken cancellationToken)
    {
        var purchase = await dbContext.PurchaseDocuments.AsNoTracking()
            .Include(item => item.Lines)
            .SingleOrDefaultAsync(item => item.Id == request.PurchaseDocumentId, cancellationToken)
            ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");
        if (purchase.Status is not (PurchaseDocumentStatus.Approved or PurchaseDocumentStatus.Receiving or PurchaseDocumentStatus.PostingFailed or PurchaseDocumentStatus.Posted))
            throw new ApplicationConflictException("فاتورة الشراء ليست في حالة تسمح بترحيل الاستلام.");
        var line = purchase.Lines.SingleOrDefault(item => item.Id == request.PurchaseLineId)
            ?? throw new ApplicationConflictException("سطر الشراء لا يتبع فاتورة الشراء.");
        if (line.UnitDefinitionId != request.UnitDefinitionId)
            throw new ApplicationConflictException("وحدة الاستلام لا تطابق وحدة سطر الشراء.");

        var receipt = await dbContext.GoodsReceipts.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.ReceiptId && item.PurchaseDocumentId == purchase.Id, cancellationToken)
            ?? throw new ApplicationConflictException("محضر الاستلام لا يتبع فاتورة الشراء.");
        var receiptLine = await dbContext.GoodsReceiptLines.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.ReceiptLineId && item.GoodsReceiptId == receipt.Id && item.PurchaseLineId == line.Id, cancellationToken)
            ?? throw new ApplicationConflictException("سطر الاستلام لا يطابق محضر الاستلام وسطر الشراء.");
        if (receiptLine.StockIdentityId != request.StockIdentityId || receiptLine.UnitDefinitionId != request.UnitDefinitionId)
            throw new ApplicationConflictException("هوية أو وحدة سطر الاستلام لا تطابق طلب الترحيل.");
        if (!ExactRational.TryParseDecimal(receiptLine.QuantityText, out var receiptQuantity) || !receiptQuantity.Equals(paid))
            throw new ApplicationConflictException("كمية سطر الاستلام لا تطابق كمية طلب الترحيل.");
        var receiptBonus = string.IsNullOrWhiteSpace(receiptLine.BonusQuantityText)
            ? ExactRational.Zero
            : ExactRational.TryParseDecimal(receiptLine.BonusQuantityText, out var parsedReceiptBonus) ? parsedReceiptBonus : throw new ApplicationDataIntegrityException("كمية بونص سطر الاستلام غير صالحة.");
        if (!receiptBonus.Equals(bonus))
            throw new ApplicationConflictException("كمية بونص سطر الاستلام لا تطابق طلب الترحيل.");

        var expected = BuildPurchaseExpectation(line.CatalogProductId, purchase.StoreLocationId, line.UnitDefinitionId,
            line.ExpiryDate, line.BatchReference, await IsExpiryTrackedAsync(line.CatalogProductId, cancellationToken));
        CrossCheckCallerExpectation(expected, request.ExpectedCatalogProductId, request.ExpectedStoreLocationId,
            request.ExpectedExpiryDate, request.ExpectedExpirySpecified, request.ExpectedBatchReference, request.ExpectedBatchSpecified);
        return expected;
    }

    private async Task<PurchaseExpectation> ResolvePurchaseReturnExpectationAsync(
        InventoryPurchaseReturnPostingRequest request, CancellationToken cancellationToken)
    {
        if (!ExactRational.TryParseDecimal(request.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative)
            throw Validation("quantityText", "كمية مرتجع الشراء يجب أن تكون موجبة.");
        var document = await dbContext.PurchaseReturnDocuments.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.PurchaseReturnDocumentId, cancellationToken)
            ?? throw new ApplicationNotFoundException("مستند مرتجع الشراء غير موجود.");
        var returnLine = await dbContext.PurchaseReturnLines.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.ReturnLineId && item.PurchaseReturnDocumentId == document.Id, cancellationToken)
            ?? throw new ApplicationConflictException("سطر مرتجع الشراء لا يتبع المستند.");
        if (returnLine.OriginalReceiptLineId != request.OriginalReceiptLineId
            || returnLine.OriginalInventoryMovementId != request.OriginalMovementId
            || returnLine.StockIdentityId != request.StockIdentityId
            || returnLine.UnitDefinitionId != request.UnitDefinitionId)
            throw new ApplicationConflictException("سطر مرتجع الشراء لا يطابق طلب الترحيل أو الاستلام الأصلي.");
        if (!ExactRational.TryParseDecimal(returnLine.QuantityText, out var returnQuantity) || !returnQuantity.Equals(quantity))
            throw new ApplicationConflictException("كمية سطر مرتجع الشراء لا تطابق طلب الترحيل.");

        var receiptLine = await dbContext.GoodsReceiptLines.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == request.OriginalReceiptLineId, cancellationToken)
            ?? throw new ApplicationConflictException("سطر الاستلام الأصلي غير موجود.");
        if (receiptLine.PurchaseLineId != returnLine.OriginalPurchaseLineId
            || receiptLine.StockIdentityId != request.StockIdentityId
            || receiptLine.UnitDefinitionId != request.UnitDefinitionId
            || (receiptLine.InventoryMovementId.HasValue && receiptLine.InventoryMovementId.Value != request.OriginalMovementId))
            throw new ApplicationConflictException("سطر الاستلام الأصلي لا يطابق مرتجع الشراء.");

        var purchaseLine = await dbContext.PurchaseLines.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == returnLine.OriginalPurchaseLineId && item.PurchaseDocumentId == document.PurchaseDocumentId, cancellationToken)
            ?? throw new ApplicationConflictException("سطر الشراء الأصلي لا يتبع فاتورة مرتجع الشراء.");

        var expected = BuildPurchaseExpectation(purchaseLine.CatalogProductId, document.StoreLocationId, purchaseLine.UnitDefinitionId,
            purchaseLine.ExpiryDate, purchaseLine.BatchReference, await IsExpiryTrackedAsync(purchaseLine.CatalogProductId, cancellationToken));
        CrossCheckCallerExpectation(expected, request.ExpectedCatalogProductId, request.ExpectedStoreLocationId,
            request.ExpectedExpiryDate, request.ExpectedExpirySpecified, request.ExpectedBatchReference, request.ExpectedBatchSpecified);
        return expected;
    }

    // ------------------------------------------------------------------ FEFO

    public async Task<InventoryFefoSaleResult> PostFefoSaleAsync(InventoryFefoSalePostingRequest request, CancellationToken cancellationToken = default)
        => (await PostFefoSalesAsync([request], cancellationToken))[0];

    public async Task<IReadOnlyList<InventoryFefoSaleResult>> PostFefoSalesAsync(
        IReadOnlyCollection<InventoryFefoSalePostingRequest> requests, CancellationToken cancellationToken = default)
    {
        var pending = requests.ToList();
        if (pending.Count == 0) return [];
        if (pending.Select(item => item.SaleLineId).Distinct().Count() != pending.Count
            || pending.Select(item => item.IdempotencyKey.Trim()).Distinct(StringComparer.Ordinal).Count() != pending.Count)
            throw Validation("saleLineId", "سطور بيع FEFO ومفاتيح إعادة المحاولة يجب أن تكون فريدة داخل الطلب.");

        var parsed = pending.Select(request =>
        {
            if (request.CatalogProductId == Guid.Empty || request.StoreLocationId == Guid.Empty || request.UnitDefinitionId == Guid.Empty
                || string.IsNullOrWhiteSpace(request.IdempotencyKey) || string.IsNullOrWhiteSpace(request.Reason))
                throw Validation("fefo", "طلب بيع FEFO ناقص الصنف أو المخزن أو الوحدة أو مفتاح إعادة المحاولة.");
            if (!ExactRational.TryParseDecimal(request.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative)
                throw Validation("quantityText", "كمية البيع يجب أن تكون موجبة ودقيقة.");
            return (Request: request, Quantity: quantity);
        }).ToList();

        var ownTransaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            : null;
        try
        {
            // Serialize FEFO/count work per (store, product), then lock stock
            // rows in id order. Sales keep running during a count; the count
            // fingerprint detects the change instead of blocking the till.
            foreach (var pair in parsed.Select(item => (item.Request.StoreLocationId, item.Request.CatalogProductId)).Distinct().OrderBy(item => item.StoreLocationId).ThenBy(item => item.CatalogProductId))
                await LockProductStockAsync(pair.StoreLocationId, pair.CatalogProductId, cancellationToken);

            var productIds = parsed.Select(item => item.Request.CatalogProductId).Distinct().ToArray();
            var storeIds = parsed.Select(item => item.Request.StoreLocationId).Distinct().ToArray();
            var snapshots = await packagingReader.GetApprovedSnapshotsAsync(productIds, cancellationToken);
            var expiryTracked = await dbContext.CatalogProducts.AsNoTracking()
                .Where(item => productIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.IsExpiryTracked, cancellationToken);
            var stores = await dbContext.StoreLocations.AsNoTracking()
                .Where(item => storeIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, cancellationToken);
            foreach (var storeId in storeIds)
            {
                if (!stores.TryGetValue(storeId, out var store)) throw new ApplicationNotFoundException("مخزن البيع غير موجود.");
                if (store.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("مخزن البيع غير نشط.", ["INV-D09"]);
            }

            var plans = parsed.Select(item =>
            {
                var snapshot = snapshots.GetValueOrDefault(item.Request.CatalogProductId)
                    ?? throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد للصنف.", ["INV-D06"]);
                if (snapshot.DefinitionId != item.Request.PackagingDefinitionId || snapshot.VersionNumber != item.Request.PackagingVersionNumber)
                    throw new ApplicationConflictException("تعريف العبوة المعتمد اتغير قبل ترحيل البيع؛ أعد تحميل بيانات الصنف.");
                var levels = PackagingLevels(snapshot);
                if (!levels.TryGetValue(item.Request.UnitDefinitionId, out var saleLevel))
                    throw new ApplicationBlockedException("وحدة البيع ليست ضمن تعريف العبوة المعتمد للصنف.", ["INV-D06"]);
                var reference = ReferenceLevel(snapshot);
                var referenceQuantity = item.Quantity.Multiply(reference.Factor).Divide(saleLevel.Factor);
                return new FefoPlan(item.Request, item.Quantity, referenceQuantity, snapshot, levels, reference, saleLevel);
            }).ToList();

            // Idempotent replay: slices already posted under this key return
            // as-is; only genuinely new lines allocate from current stock.
            var results = new InventoryFefoSaleResult?[plans.Count];
            var newPlans = new List<(int Index, FefoPlan Plan)>();
            for (var index = 0; index < plans.Count; index++)
            {
                var replay = await TryBuildFefoReplayAsync(plans[index], cancellationToken);
                if (replay is not null) results[index] = replay;
                else newPlans.Add((index, plans[index]));
            }

            if (newPlans.Count > 0)
            {
                var pairs = newPlans.Select(item => (item.Plan.Request.StoreLocationId, item.Plan.Request.CatalogProductId)).Distinct().ToList();
                var candidateIds = new List<Guid>();
                foreach (var pair in pairs)
                {
                    candidateIds.AddRange(await dbContext.StockIdentities.AsNoTracking()
                        .Where(item => item.StoreLocationId == pair.StoreLocationId && item.CatalogProductId == pair.CatalogProductId && item.Provenance == "MODERN")
                        .Select(item => item.Id).ToListAsync(cancellationToken));
                }
                candidateIds = candidateIds.Distinct().OrderBy(item => item).ToList();
                if (candidateIds.Count > 0)
                {
                    var orderedIds = candidateIds.ToArray();
                    await dbContext.Database.ExecuteSqlInterpolatedAsync(
                        $"SELECT id FROM stock_identities WHERE id = ANY({orderedIds}) ORDER BY id FOR UPDATE", cancellationToken);
                    await dbContext.Database.ExecuteSqlInterpolatedAsync(
                        $"SELECT id FROM stock_balances WHERE stock_identity_id = ANY({orderedIds}) ORDER BY stock_identity_id FOR UPDATE", cancellationToken);
                }
                var identities = candidateIds.Count == 0
                    ? new Dictionary<Guid, StockIdentity>()
                    : await dbContext.StockIdentities.Include(item => item.StoreLocation)
                        .Where(item => candidateIds.Contains(item.Id))
                        .ToDictionaryAsync(item => item.Id, cancellationToken);
                var balances = candidateIds.Count == 0
                    ? new Dictionary<Guid, StockBalance>()
                    : await dbContext.StockBalances.Where(item => candidateIds.Contains(item.StockIdentityId))
                        .ToDictionaryAsync(item => item.StockIdentityId, cancellationToken);
                var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);

                foreach (var (index, plan) in newPlans)
                {
                    var request = plan.Request;
                    var tracked = expiryTracked.GetValueOrDefault(request.CatalogProductId, true);
                    var candidates = new List<InventoryFefoAllocator.Candidate>();
                    var identityById = new Dictionary<Guid, StockIdentity>();
                    foreach (var identity in identities.Values.Where(item => item.StoreLocationId == request.StoreLocationId && item.CatalogProductId == request.CatalogProductId))
                    {
                        if (!balances.TryGetValue(identity.Id, out var balance)) continue;
                        if (!plan.Levels.TryGetValue(identity.UnitDefinitionId, out var identityLevel)) continue;
                        var balanceExact = ReadExact(balance.ExactQuantityNumerator, balance.ExactQuantityDenominator, balance.Quantity);
                        var availableReference = balanceExact.Multiply(plan.Reference.Factor).Divide(identityLevel.Factor);
                        candidates.Add(new InventoryFefoAllocator.Candidate(identity.Id, identity.ExpiryDate, identity.BatchIdentityStatus, identity.BatchReference, availableReference));
                        identityById[identity.Id] = identity;
                    }

                    if (request.PreferredStockIdentityId.HasValue)
                    {
                        var preferred = candidates.SingleOrDefault(item => item.StockIdentityId == request.PreferredStockIdentityId.Value);
                        if (preferred is null || !InventoryFefoAllocator.IsSellable(preferred, tracked, businessDate))
                            throw new ApplicationConflictException("موضع المخزون المختار غير قابل للبيع لهذا الصنف والمخزن (منتهي أو غير مثبت الصلاحية/التشغيلة أو بلا رصيد).");
                    }

                    var allocation = InventoryFefoAllocator.Allocate(candidates, plan.ReferenceQuantity, tracked, businessDate, request.PreferredStockIdentityId);
                    if (!allocation.IsSufficient)
                    {
                        var availableSale = allocation.AvailableReferenceQuantity.Multiply(plan.SaleLevel.Factor).Divide(plan.Reference.Factor);
                        throw new ApplicationConflictException(
                            $"الرصيد القابل للبيع غير كافٍ بطريقة FEFO: المتاح {ExactText(availableSale)} والمطلوب {ExactText(plan.Quantity)} بوحدة البيع؛ لم يُرحَّل أي جزء.");
                    }

                    var allocations = new List<InventoryFefoAllocationResult>();
                    foreach (var slice in allocation.Slices)
                    {
                        var identity = identityById[slice.Candidate.StockIdentityId];
                        var identityLevel = plan.Levels[identity.UnitDefinitionId];
                        var sliceIdentityQuantity = slice.ReferenceQuantity.Multiply(identityLevel.Factor).Divide(plan.Reference.Factor);
                        var sliceSaleQuantity = slice.ReferenceQuantity.Multiply(plan.SaleLevel.Factor).Divide(plan.Reference.Factor);
                        var movement = await PostMovementCoreAsync(new PostStockMovementRequest
                        {
                            StockIdentityId = identity.Id,
                            UnitDefinitionId = identity.UnitDefinitionId,
                            MovementType = StockMovementType.Sale,
                            QuantityText = ExactText(sliceSaleQuantity),
                            SourceModule = "Sales",
                            SourceDocumentId = request.SaleId.ToString(),
                            SourceLineId = request.SaleLineId.ToString(),
                            PostingVersion = request.PostingVersion,
                            IdempotencyKey = $"{request.IdempotencyKey.Trim()}:{identity.Id:N}",
                            Reason = request.Reason,
                            ExpectedCatalogProductId = request.CatalogProductId,
                            ExpectedStoreLocationId = request.StoreLocationId,
                            ExpectedUnitDefinitionId = identity.UnitDefinitionId,
                            ExpectedPackagingDefinitionId = request.PackagingDefinitionId,
                            ExpectedPackagingVersionNumber = request.PackagingVersionNumber
                        }, allowFirstPurchaseReceipt: false, cancellationToken,
                            useExistingTransaction: true, deferSave: true,
                            packagingSnapshots: snapshots,
                            lockedIdentities: identities,
                            lockedBalances: balances,
                            existingMovements: new Dictionary<string, StockMovement>(),
                            exactIdentityQuantity: sliceIdentityQuantity,
                            movementUnitDefinitionId: request.UnitDefinitionId,
                            expiryTrackedByProduct: expiryTracked);
                        allocations.Add(new InventoryFefoAllocationResult(
                            identity.Id, movement.Id, identity.UnitDefinitionId, identity.ExpiryDate, identity.BatchReference,
                            identity.BatchIdentityStatus, ExactText(sliceSaleQuantity),
                            sliceSaleQuantity.Numerator.ToString(CultureInfo.InvariantCulture),
                            sliceSaleQuantity.Denominator.ToString(CultureInfo.InvariantCulture),
                            slice.ReferenceQuantity.Numerator.ToString(CultureInfo.InvariantCulture),
                            slice.ReferenceQuantity.Denominator.ToString(CultureInfo.InvariantCulture),
                            movement.CostStatus, movement.CostAmountText,
                            movement.BalanceBeforeQuantityText, movement.BalanceAfterQuantityText));
                    }

                    results[index] = new InventoryFefoSaleResult(request.SaleId, request.SaleLineId, request.CatalogProductId, request.StoreLocationId,
                        allocations, ExactText(plan.Quantity),
                        plan.Quantity.Numerator.ToString(CultureInfo.InvariantCulture),
                        plan.Quantity.Denominator.ToString(CultureInfo.InvariantCulture), false);
                }
                await SaveAsync(cancellationToken);
            }

            if (ownTransaction is not null) await ownTransaction.CommitAsync(cancellationToken);
            return results.Select(item => item!).ToList();
        }
        catch
        {
            if (ownTransaction is not null) await ownTransaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            if (ownTransaction is not null) await ownTransaction.DisposeAsync();
        }
    }

    private sealed record PackagingLevelInfo(Guid UnitDefinitionId, string UnitNameAr, int LevelOrder, ExactRational Factor);

    private sealed record FefoPlan(
        InventoryFefoSalePostingRequest Request,
        ExactRational Quantity,
        ExactRational ReferenceQuantity,
        ProductPackagingSnapshotResponse Snapshot,
        IReadOnlyDictionary<Guid, PackagingLevelInfo> Levels,
        PackagingLevelInfo Reference,
        PackagingLevelInfo SaleLevel);

    private static IReadOnlyDictionary<Guid, PackagingLevelInfo> PackagingLevels(ProductPackagingSnapshotResponse snapshot)
    {
        var levels = new Dictionary<Guid, PackagingLevelInfo>();
        foreach (var level in snapshot.Levels)
        {
            if (!ExactRational.TryParseDecimal(level.UnitsPerReferenceUnit, out var factor) || factor.IsZero || factor.IsNegative)
                throw new ApplicationBlockedException("معامل وحدة في تعريف العبوة المعتمد غير صالح.", ["INV-D06"]);
            levels[level.Unit.Id] = new PackagingLevelInfo(level.Unit.Id, level.Unit.NameAr, level.LevelOrder, factor);
        }
        if (levels.Count == 0) throw new ApplicationBlockedException("تعريف العبوة المعتمد لا يحتوي على وحدات.", ["INV-D06"]);
        return levels;
    }

    private static PackagingLevelInfo ReferenceLevel(ProductPackagingSnapshotResponse snapshot)
        => PackagingLevels(snapshot).Values.OrderBy(level => level.LevelOrder).ThenBy(level => level.UnitDefinitionId).First();

    private async Task LockProductStockAsync(Guid storeId, Guid productId, CancellationToken cancellationToken)
        => await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"stock:{storeId:N}:{productId:N}"}, 0))", cancellationToken);

    private static string ExactText(ExactRational value)
        => value.TryToDecimal(out var dec) ? ExactRational.FormatDecimal(dec)
            : value.Numerator.ToString(CultureInfo.InvariantCulture) + "/" + value.Denominator.ToString(CultureInfo.InvariantCulture);

    private async Task<InventoryFefoSaleResult?> TryBuildFefoReplayAsync(FefoPlan plan, CancellationToken cancellationToken)
    {
        var request = plan.Request;
        var prefix = request.IdempotencyKey.Trim() + ":";
        var movements = await dbContext.StockMovements.AsNoTracking()
            .Where(item => item.IdempotencyKey.StartsWith(prefix)
                && item.SourceModule == "Sales"
                && item.SourceDocumentId == request.SaleId.ToString()
                && item.SourceLineId == request.SaleLineId.ToString()
                && item.MovementType == StockMovementType.Sale
                && item.State == StockMovementState.Posted)
            .ToListAsync(cancellationToken);
        movements = movements.Where(item => string.Equals(item.IdempotencyKey, prefix + item.StockIdentityId.ToString("N"), StringComparison.Ordinal)).ToList();
        if (movements.Count == 0) return null;

        var identityIds = movements.Select(item => item.StockIdentityId).Distinct().ToArray();
        var identities = await dbContext.StockIdentities.AsNoTracking()
            .Where(item => identityIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var allocations = new List<InventoryFefoAllocationResult>();
        var totalReference = ExactRational.Zero;
        foreach (var movement in movements.OrderBy(item => identities.GetValueOrDefault(item.StockIdentityId)?.ExpiryDate ?? DateOnly.MaxValue).ThenBy(item => item.Id))
        {
            if (!identities.TryGetValue(movement.StockIdentityId, out var identity)
                || identity.CatalogProductId != request.CatalogProductId
                || identity.StoreLocationId != request.StoreLocationId
                || movement.CatalogProductId != request.CatalogProductId
                || movement.StoreLocationId != request.StoreLocationId
                || !plan.Levels.TryGetValue(identity.UnitDefinitionId, out var identityLevel))
                throw new ApplicationConflictException("مفتاح بيع FEFO مستخدم بطلب مختلف.");
            var effect = ReadExact(movement.ExactQuantityNumerator, movement.ExactQuantityDenominator, movement.Quantity);
            var identityQuantity = effect.IsNegative ? effect.Multiply(ExactRational.FromDecimal(-1m)) : effect;
            var referenceQuantity = identityQuantity.Multiply(plan.Reference.Factor).Divide(identityLevel.Factor);
            var saleQuantity = referenceQuantity.Multiply(plan.SaleLevel.Factor).Divide(plan.Reference.Factor);
            totalReference = totalReference.Add(referenceQuantity);
            allocations.Add(new InventoryFefoAllocationResult(
                identity.Id, movement.Id, identity.UnitDefinitionId, identity.ExpiryDate, identity.BatchReference,
                identity.BatchIdentityStatus, ExactText(saleQuantity),
                saleQuantity.Numerator.ToString(CultureInfo.InvariantCulture),
                saleQuantity.Denominator.ToString(CultureInfo.InvariantCulture),
                referenceQuantity.Numerator.ToString(CultureInfo.InvariantCulture),
                referenceQuantity.Denominator.ToString(CultureInfo.InvariantCulture),
                movement.CostStatus, movement.CostAmount?.ToString("0.0000", CultureInfo.InvariantCulture),
                FormatQuantity(movement.BalanceBeforeExactNumerator, movement.BalanceBeforeExactDenominator, null),
                FormatQuantity(movement.BalanceAfterExactNumerator, movement.BalanceAfterExactDenominator, null)));
        }
        if (!totalReference.Equals(plan.ReferenceQuantity))
            throw new ApplicationConflictException("مفتاح بيع FEFO مستخدم بكمية مختلفة.");
        return new InventoryFefoSaleResult(request.SaleId, request.SaleLineId, request.CatalogProductId, request.StoreLocationId,
            allocations, ExactText(plan.Quantity),
            plan.Quantity.Numerator.ToString(CultureInfo.InvariantCulture),
            plan.Quantity.Denominator.ToString(CultureInfo.InvariantCulture), true);
    }

    // ------------------------------------------------------------ stock count

    private sealed record CountDimension(DateOnly? ExpiryDate, BatchIdentityStatus BatchIdentityStatus, string? BatchReference);

    private sealed class CountIdentityState
    {
        public required StockIdentity Identity { get; init; }
        public StockBalance? Balance { get; set; }
        public ExactRational? BalanceExact { get; set; }
        public PackagingLevelInfo? Level { get; init; }
        public CountDimension Dimension => new(Identity.ExpiryDate, Identity.BatchIdentityStatus, Clean(Identity.BatchReference));
    }

    private sealed class CountProductContext
    {
        public required StockCountSession Session { get; init; }
        public required Guid ProductId { get; init; }
        public required string ProductNameAr { get; init; }
        public required bool IsExpiryTracked { get; init; }
        public ProductPackagingSnapshotResponse? Snapshot { get; init; }
        public IReadOnlyDictionary<Guid, PackagingLevelInfo> Levels { get; init; } = new Dictionary<Guid, PackagingLevelInfo>();
        public PackagingLevelInfo? Reference { get; init; }
        public required List<CountIdentityState> Identities { get; init; }
        public required string Fingerprint { get; init; }
        public required bool IsInFullScope { get; init; }
    }

    private void RequireAny(params string[] permissions)
    {
        if (!permissions.Any(permission => currentUser.HasPermission(permission)))
            throw new ApplicationForbiddenException("لا تملك الصلاحية المطلوبة لإدارة مخزون الصيدلية.");
    }

    private static string HashText(string text)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private async Task<CountProductContext> LoadCountProductContextAsync(
        StockCountSession session, Guid productId, bool tracked, CancellationToken cancellationToken)
    {
        var product = await dbContext.CatalogProducts.AsNoTracking()
            .Where(item => item.Id == productId)
            .Select(item => new { item.NameAr, item.IsExpiryTracked })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var snapshot = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken);
        var levels = snapshot is null ? new Dictionary<Guid, PackagingLevelInfo>() : PackagingLevels(snapshot);
        var reference = levels.Count == 0 ? null : levels.Values.OrderBy(level => level.LevelOrder).ThenBy(level => level.UnitDefinitionId).First();

        var identityQuery = tracked
            ? dbContext.StockIdentities.Include(item => item.StoreLocation)
            : dbContext.StockIdentities.AsNoTracking().Include(item => item.StoreLocation);
        var identities = await identityQuery
            .Where(item => item.StoreLocationId == session.StoreLocationId && item.CatalogProductId == productId && item.Provenance == "MODERN")
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        var identityIds = identities.Select(item => item.Id).ToArray();
        var balanceQuery = tracked ? dbContext.StockBalances : dbContext.StockBalances.AsNoTracking();
        var balances = identityIds.Length == 0
            ? new Dictionary<Guid, StockBalance>()
            : await balanceQuery.Where(item => identityIds.Contains(item.StockIdentityId))
                .ToDictionaryAsync(item => item.StockIdentityId, cancellationToken);

        var states = identities.Select(identity =>
        {
            var balance = balances.GetValueOrDefault(identity.Id);
            return new CountIdentityState
            {
                Identity = identity,
                Balance = balance,
                BalanceExact = balance is null ? null : ReadExact(balance.ExactQuantityNumerator, balance.ExactQuantityDenominator, balance.Quantity),
                Level = levels.GetValueOrDefault(identity.UnitDefinitionId)
            };
        }).ToList();

        var fingerprintSource = new StringBuilder();
        fingerprintSource.Append("count-v1|").Append(session.Id.ToString("N")).Append('|')
            .Append(session.StoreLocationId.ToString("N")).Append('|').Append(productId.ToString("N")).Append('|')
            .Append(product.IsExpiryTracked ? '1' : '0').Append('|')
            .Append(snapshot?.DefinitionId.ToString("N") ?? "none").Append('/').Append(snapshot?.VersionNumber.ToString(CultureInfo.InvariantCulture) ?? "0");
        foreach (var state in states.OrderBy(item => item.Identity.Id))
        {
            fingerprintSource.Append('|').Append(state.Identity.Id.ToString("N")).Append(',')
                .Append(state.Identity.UnitDefinitionId.ToString("N")).Append(',')
                .Append(state.Identity.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "null").Append(',')
                .Append(state.Identity.BatchIdentityStatus).Append(',')
                .Append(Clean(state.Identity.BatchReference) ?? "null").Append(',')
                .Append(state.BalanceExact.HasValue ? ExactText(state.BalanceExact.Value) : "unestablished").Append(',')
                .Append(state.Balance?.Status.ToString() ?? "none");
        }

        var isInFullScope = session.Kind != StockCountKind.Full
            || await dbContext.StockCountScopeProducts.AsNoTracking()
                .AnyAsync(item => item.StockCountSessionId == session.Id && item.CatalogProductId == productId, cancellationToken);

        return new CountProductContext
        {
            Session = session,
            ProductId = productId,
            ProductNameAr = product.NameAr,
            IsExpiryTracked = product.IsExpiryTracked,
            Snapshot = snapshot,
            Levels = levels,
            Reference = reference,
            Identities = states,
            Fingerprint = HashText(fingerprintSource.ToString()),
            IsInFullScope = isInFullScope
        };
    }

    private ExactRational? ReferenceQuantity(CountProductContext context, CountIdentityState state)
    {
        if (context.Reference is null || state.Level is null || !state.BalanceExact.HasValue) return null;
        return state.BalanceExact.Value.Multiply(context.Reference.Factor).Divide(state.Level.Factor);
    }

    private async Task<StockCountProductResponse> BuildCountProductResponseAsync(CountProductContext context, CancellationToken cancellationToken)
    {
        var unitNames = context.Levels.ToDictionary(item => item.Key, item => item.Value.UnitNameAr);
        var missingUnitIds = context.Identities.Select(item => item.Identity.UnitDefinitionId).Where(id => !unitNames.ContainsKey(id)).Distinct().ToArray();
        if (missingUnitIds.Length > 0)
        {
            var extra = await dbContext.UnitDefinitions.AsNoTracking().Where(item => missingUnitIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.NameAr, cancellationToken);
            foreach (var pair in extra) unitNames[pair.Key] = pair.Value;
        }

        var lines = new List<StockCountProductLineResponse>();
        var total = ExactRational.Zero;
        var totalKnown = context.Reference is not null;
        var hasUnestablished = false;
        foreach (var group in context.Identities.GroupBy(item => item.Dimension)
                     .OrderBy(group => group.Key.ExpiryDate.HasValue ? 0 : 1)
                     .ThenBy(group => group.Key.ExpiryDate)
                     .ThenBy(group => group.Key.BatchReference ?? string.Empty, StringComparer.Ordinal)
                     .ThenBy(group => group.Key.BatchIdentityStatus.ToString(), StringComparer.Ordinal))
        {
            var groupTotal = ExactRational.Zero;
            var groupKnown = context.Reference is not null;
            var groupUnestablished = false;
            var breakdown = new List<StockCountIdentityBreakdownResponse>();
            foreach (var state in group.OrderBy(item => item.Identity.Id))
            {
                var referenceQuantity = ReferenceQuantity(context, state);
                if (referenceQuantity.HasValue) groupTotal = groupTotal.Add(referenceQuantity.Value);
                else { groupKnown = false; groupUnestablished = true; }
                breakdown.Add(new StockCountIdentityBreakdownResponse(
                    state.Identity.Id, state.Identity.UnitDefinitionId, unitNames.GetValueOrDefault(state.Identity.UnitDefinitionId),
                    state.BalanceExact.HasValue ? ExactText(state.BalanceExact.Value) : null,
                    state.BalanceExact?.Numerator.ToString(CultureInfo.InvariantCulture),
                    state.BalanceExact?.Denominator.ToString(CultureInfo.InvariantCulture),
                    state.Balance is not null,
                    state.Balance?.Status ?? InventoryStockStatus.NotEstablished));
            }
            if (groupKnown) total = total.Add(groupTotal);
            else { totalKnown = false; hasUnestablished = true; }
            lines.Add(new StockCountProductLineResponse(
                group.Select(item => item.Identity.Id).OrderBy(item => item).ToList(),
                group.Key.ExpiryDate, group.Key.BatchReference, group.Key.BatchIdentityStatus,
                groupKnown ? ExactText(groupTotal) : "0",
                groupKnown ? groupTotal.Numerator.ToString(CultureInfo.InvariantCulture) : null,
                groupKnown ? groupTotal.Denominator.ToString(CultureInfo.InvariantCulture) : null,
                groupUnestablished, breakdown));
        }
        if (context.Identities.Count == 0 && context.Reference is not null) totalKnown = true;

        var primaryIdentifiers = await PrimaryIdentifiersAsync([context.ProductId], cancellationToken);
        var storeNameAr = await dbContext.StoreLocations.AsNoTracking()
            .Where(item => item.Id == context.Session.StoreLocationId)
            .Select(item => item.NameAr).SingleOrDefaultAsync(cancellationToken);
        var lastItem = await dbContext.StockCountItems.AsNoTracking()
            .Where(item => item.StockCountSessionId == context.Session.Id && item.CatalogProductId == context.ProductId && item.Status == StockCountItemStatus.Posted)
            .OrderByDescending(item => item.CountedAtUtc).ThenByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return new StockCountProductResponse(
            context.Session.Id, context.Session.Kind, context.Session.Status, context.Session.StoreLocationId,
            context.ProductId, context.ProductNameAr, context.IsExpiryTracked,
            context.Snapshot?.DefinitionId, context.Snapshot?.VersionNumber,
            context.Reference?.UnitDefinitionId, context.Reference?.UnitNameAr,
            context.Levels.Values.OrderBy(level => level.LevelOrder).ThenBy(level => level.UnitDefinitionId)
                .Select(level => new StockCountUnitResponse(level.UnitDefinitionId, level.UnitNameAr, level.LevelOrder,
                    ExactText(level.Factor), context.Reference is not null && level.UnitDefinitionId == context.Reference.UnitDefinitionId)).ToList(),
            lines,
            totalKnown ? ExactText(total) : null,
            totalKnown ? total.Numerator.ToString(CultureInfo.InvariantCulture) : null,
            totalKnown ? total.Denominator.ToString(CultureInfo.InvariantCulture) : null,
            hasUnestablished,
            context.Fingerprint,
            context.IsInFullScope,
            lastItem is null ? null : new StockCountLastItemResponse(lastItem.Id, lastItem.CountedByUserId, lastItem.CountedAtUtc,
                ExactText(ReadExact(lastItem.BeforeExactNumerator, lastItem.BeforeExactDenominator, null)),
                ExactText(ReadExact(lastItem.AfterExactNumerator, lastItem.AfterExactDenominator, null)),
                await dbContext.UserAccounts.AsNoTracking()
                    .Where(item => item.Id == lastItem.CountedByUserId)
                    .Select(item => item.DisplayName).SingleOrDefaultAsync(cancellationToken)),
            primaryIdentifiers.GetValueOrDefault(context.ProductId),
            storeNameAr);
    }

    public async Task<StockCountProductResponse> GetCountProductAsync(Guid sessionId, Guid catalogProductId, CancellationToken cancellationToken = default)
    {
        RequireAny("inventory.count.view", "inventory.count.perform");
        var session = await dbContext.StockCountSessions.AsNoTracking().SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken)
            ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
        var context = await LoadCountProductContextAsync(session, catalogProductId, tracked: false, cancellationToken);
        if (session.Kind == StockCountKind.Full && !context.IsInFullScope)
            throw new ApplicationConflictException("الصنف ليس ضمن نطاق الجرد الكامل لهذه الجلسة (النطاق اتثبت عند بدء الجرد).");
        return await BuildCountProductResponseAsync(context, cancellationToken);
    }

    /// <summary>
    /// Merges the singular stockIdentityId alias sent by the count screen
    /// with sourceStockIdentityIds[]. The merged identities are validated
    /// against this product/store below and identify the whole
    /// expiry/batch dimension line.
    /// </summary>
    private static IReadOnlyList<Guid> EffectiveSourceIds(PostStockCountProductLineRequest line)
    {
        var ids = new List<Guid>(line.SourceStockIdentityIds);
        if (line.StockIdentityId.HasValue && line.StockIdentityId.Value != Guid.Empty
            && !ids.Contains(line.StockIdentityId.Value))
            ids.Add(line.StockIdentityId.Value);
        return ids;
    }

    /// <summary>Primary identifier = first approved identifier (Kind, then
    /// value), matching ProductsCatalog's PrimaryIdentifier semantics.</summary>
    private async Task<IReadOnlyDictionary<Guid, string>> PrimaryIdentifiersAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken)
    {
        if (productIds.Count == 0) return new Dictionary<Guid, string>();
        var identifiers = await dbContext.ProductIdentifiers.AsNoTracking()
            .Where(item => productIds.Contains(item.CatalogProductId))
            .OrderBy(item => item.CatalogProductId).ThenBy(item => item.Kind).ThenBy(item => item.RawValue)
            .Select(item => new { item.CatalogProductId, item.RawValue })
            .ToListAsync(cancellationToken);
        var result = new Dictionary<Guid, string>();
        foreach (var identifier in identifiers)
            result.TryAdd(identifier.CatalogProductId, identifier.RawValue);
        return result;
    }

    private async Task<StockCountProgressResponse> CountProgressAsync(
        StockCountSession session, CancellationToken cancellationToken)
    {
        var scopeCount = session.Kind == StockCountKind.Full
            ? await dbContext.StockCountScopeProducts.AsNoTracking()
                .CountAsync(item => item.StockCountSessionId == session.Id, cancellationToken)
            : 0;
        var countedCount = await dbContext.StockCountItems.AsNoTracking()
            .Where(item => item.StockCountSessionId == session.Id && item.Status == StockCountItemStatus.Posted)
            .Select(item => item.CatalogProductId).Distinct().CountAsync(cancellationToken);
        return BuildProgress(session.Kind, scopeCount, countedCount);
    }

    private static StockCountProgressResponse BuildProgress(StockCountKind kind, int scopeCount, int countedCount)
    {
        // Random count has no fixed scope: total grows with counted products.
        var total = kind == StockCountKind.Full ? scopeCount : countedCount;
        return new StockCountProgressResponse(total, countedCount, Math.Max(total - countedCount, 0));
    }

    private static string CountRequestFingerprint(Guid sessionId, Guid productId, PostStockCountProductRequest request)
    {
        var source = new StringBuilder();
        source.Append("count-post-v1|").Append(sessionId.ToString("N")).Append('|').Append(productId.ToString("N"))
            .Append('|').Append(request.ExpectedFingerprint.Trim()).Append('|').Append(Clean(request.Reason) ?? string.Empty);
        foreach (var line in request.Lines.OrderBy(line => string.Join(",", EffectiveSourceIds(line).OrderBy(id => id)))
                     .ThenBy(line => line.ExpiryDate).ThenBy(line => Clean(line.BatchReference) ?? string.Empty, StringComparer.Ordinal))
        {
            source.Append("|line:").Append(string.Join(",", EffectiveSourceIds(line).OrderBy(id => id).Select(id => id.ToString("N"))))
                .Append(',').Append(line.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "null")
                .Append(',').Append(Clean(line.BatchReference) ?? "null");
            foreach (var component in line.Components.OrderBy(item => item.UnitDefinitionId))
                source.Append(',').Append(component.UnitDefinitionId.ToString("N")).Append('=').Append(component.QuantityText.Trim());
        }
        return HashText(source.ToString());
    }

    public async Task<StockCountProductPostResponse> PostCountProductAsync(
        Guid sessionId, Guid catalogProductId, PostStockCountProductRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.perform");
        if (!currentUser.UserId.HasValue) throw new ApplicationForbiddenException("يلزم مستخدم مسجل لتنفيذ الجرد.");
        var idempotencyKey = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح إعادة المحاولة مطلوب.");
        if (string.IsNullOrWhiteSpace(request.ExpectedFingerprint)) throw Validation("expectedFingerprint", "بصمة الرصيد المتوقع مطلوبة؛ أعد قراءة الصنف قبل الحفظ.");
        if (request.Lines.Count > 500) throw Validation("lines", "عدد سطور جرد الصنف أكبر من الحد المسموح.");
        var requestFingerprint = CountRequestFingerprint(sessionId, catalogProductId, request);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_count_sessions WHERE id = {sessionId} FOR UPDATE", cancellationToken);
                var session = await dbContext.StockCountSessions.SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken)
                    ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
                if (session.Status is not (StockCountSessionStatus.Draft or StockCountSessionStatus.InProgress))
                    throw new ApplicationConflictException("جلسة الجرد ليست مفتوحة لحفظ أصناف جديدة.");

                var existingItem = await dbContext.StockCountItems.AsNoTracking()
                    .SingleOrDefaultAsync(item => item.IdempotencyKey == idempotencyKey, cancellationToken);
                if (existingItem is not null)
                {
                    if (existingItem.StockCountSessionId != sessionId || existingItem.CatalogProductId != catalogProductId
                        || !string.Equals(existingItem.RequestFingerprint, requestFingerprint, StringComparison.Ordinal))
                        throw new ApplicationConflictException("مفتاح حفظ الجرد مستخدم بطلب مختلف.");
                    var replay = await BuildCountPostResponseAsync(existingItem, idempotentReplay: true, cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return replay;
                }

                await LockProductStockAsync(session.StoreLocationId, catalogProductId, cancellationToken);
                var identityIds = await dbContext.StockIdentities.AsNoTracking()
                    .Where(item => item.StoreLocationId == session.StoreLocationId && item.CatalogProductId == catalogProductId && item.Provenance == "MODERN")
                    .Select(item => item.Id).OrderBy(item => item).ToListAsync(cancellationToken);
                if (identityIds.Count > 0)
                {
                    var orderedIds = identityIds.ToArray();
                    await dbContext.Database.ExecuteSqlInterpolatedAsync(
                        $"SELECT id FROM stock_identities WHERE id = ANY({orderedIds}) ORDER BY id FOR UPDATE", cancellationToken);
                    await dbContext.Database.ExecuteSqlInterpolatedAsync(
                        $"SELECT id FROM stock_balances WHERE stock_identity_id = ANY({orderedIds}) ORDER BY stock_identity_id FOR UPDATE", cancellationToken);
                }

                var context = await LoadCountProductContextAsync(session, catalogProductId, tracked: true, cancellationToken);
                if (session.Kind == StockCountKind.Full && !context.IsInFullScope)
                    throw new ApplicationConflictException("الصنف ليس ضمن نطاق الجرد الكامل لهذه الجلسة (النطاق اتثبت عند بدء الجرد).");
                if (!string.Equals(context.Fingerprint, request.ExpectedFingerprint.Trim(), StringComparison.Ordinal))
                    throw new StockCountConflictException(await BuildCountProductResponseAsync(context, cancellationToken));

                var response = await PostCountProductCoreAsync(context, request, idempotencyKey, requestFingerprint, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return response;
            }
            catch (ApplicationConflictException) when (attempt == 0)
            {
                // A concurrent identical save may have won the unique
                // idempotency key; retry once to return its result instead
                // of duplicating the count effect.
                await transaction.RollbackAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                var winner = await dbContext.StockCountItems.AsNoTracking()
                    .SingleOrDefaultAsync(item => item.IdempotencyKey == idempotencyKey, cancellationToken);
                if (winner is null || winner.StockCountSessionId != sessionId || winner.CatalogProductId != catalogProductId
                    || !string.Equals(winner.RequestFingerprint, requestFingerprint, StringComparison.Ordinal))
                    throw;
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }
        throw new ApplicationConflictException("حدث تعارض متزامن أثناء حفظ الجرد؛ أعد قراءة الصنف وحاول مرة أخرى.");
    }

    private sealed record CountLinePlan(
        PostStockCountProductLineRequest Request,
        CountDimension? SourceDimension,
        CountDimension? TargetDimension,
        ExactRational BeforeReference,
        ExactRational CountedReference,
        string ComponentsJson);

    private async Task<StockCountProductPostResponse> PostCountProductCoreAsync(
        CountProductContext context, PostStockCountProductRequest request,
        string idempotencyKey, string requestFingerprint, CancellationToken cancellationToken)
    {
        var session = context.Session;
        var now = clock.UtcNow;
        var stateById = context.Identities.ToDictionary(item => item.Identity.Id);
        var dimensionStates = context.Identities.GroupBy(item => item.Dimension)
            .ToDictionary(group => group.Key, group => group.ToList());

        ExactRational DimensionTotal(CountDimension dimension)
        {
            var total = ExactRational.Zero;
            foreach (var state in dimensionStates.GetValueOrDefault(dimension) ?? [])
            {
                var reference = ReferenceQuantity(context, state);
                if (reference.HasValue) total = total.Add(reference.Value);
                else if (state.BalanceExact.HasValue && !state.BalanceExact.Value.IsZero)
                    throw new ApplicationBlockedException("يوجد رصيد بوحدة خارج تعريف العبوة المعتمد؛ لا يمكن جرد الصنف قبل تصحيح العبوة.", ["INV-D06"]);
            }
            return total;
        }

        bool DimensionNeedsRepresentation(CountDimension dimension)
        {
            var states = dimensionStates.GetValueOrDefault(dimension) ?? [];
            return states.Any(state => !state.BalanceExact.HasValue)
                || !DimensionTotal(dimension).IsZero;
        }

        // Parse and validate request lines.
        var seenSourceIds = new HashSet<Guid>();
        var linePlans = new List<CountLinePlan>();
        var desiredByDimension = new Dictionary<CountDimension, ExactRational>();
        var representedDimensions = new HashSet<CountDimension>();
        foreach (var line in request.Lines)
        {
            if (line.Components.Count > 20) throw Validation("components", "عدد مكونات الوحدات في سطر الجرد أكبر من الحد المسموح.");
            var counted = ExactRational.Zero;
            var componentEvidence = new List<object>();
            foreach (var component in line.Components)
            {
                if (!ExactRational.TryParseDecimal(component.QuantityText, out var componentQuantity) || componentQuantity.IsNegative)
                    throw Validation("components", "كمية مكوّن الجرد يجب أن تكون رقمًا عشريًا نصيًا غير سالب.");
                if (context.Reference is null || !context.Levels.TryGetValue(component.UnitDefinitionId, out var level))
                    throw Validation("components", "وحدة مكوّن الجرد ليست ضمن تعريف العبوة المعتمد للصنف.");
                counted = counted.Add(componentQuantity.Multiply(context.Reference.Factor).Divide(level.Factor));
                componentEvidence.Add(new
                {
                    unitDefinitionId = component.UnitDefinitionId,
                    unitNameAr = level.UnitNameAr,
                    quantityText = component.QuantityText.Trim()
                });
            }
            if (counted.IsNegative) throw Validation("components", "الكمية المعدودة لا يمكن أن تكون سالبة.");

            CountDimension? sourceDimension = null;
            var effectiveSourceIds = EffectiveSourceIds(line);
            foreach (var sourceId in effectiveSourceIds)
            {
                if (!seenSourceIds.Add(sourceId)) throw Validation("sourceStockIdentityIds", "هوية مخزون مكررة في سطور الجرد.");
                if (!stateById.TryGetValue(sourceId, out var state))
                    throw Validation("sourceStockIdentityIds", "هوية مخزون في سطر الجرد لا تخص هذا الصنف والمخزن.");
                if (sourceDimension is null) sourceDimension = state.Dimension;
                else if (!sourceDimension.Equals(state.Dimension))
                    throw Validation("sourceStockIdentityIds", "سطر الجرد الواحد يجمع صلاحية/تشغيلة واحدة فقط.");
            }
            if (sourceDimension is not null)
            {
                if (!representedDimensions.Add(sourceDimension))
                    throw Validation("lines", "سطر صلاحية/تشغيلة متوقع مكرر في طلب الجرد.");
                // The line identifies its whole expiry/batch dimension: the
                // singular stockIdentityId alias (first identity) is enough,
                // the remaining identities of the dimension are implied.
                var allIds = (dimensionStates.GetValueOrDefault(sourceDimension) ?? []).Select(item => item.Identity.Id).ToHashSet();
                if (!effectiveSourceIds.All(allIds.Contains))
                    throw Validation("sourceStockIdentityIds", "هوية مخزون في سطر الجرد لا تخص صلاحية/تشغيلة هذا السطر.");
            }

            var batch = Clean(line.BatchReference);
            CountDimension? targetDimension = null;
            if (!counted.IsZero || line.ExpiryDate.HasValue || batch is not null)
            {
                if (!InventoryStockIdentityClassifier.TryClassify(context.IsExpiryTracked, line.ExpiryDate, batch, out var status))
                    throw Validation("expiryDate", "الصنف ده بيتعامل بتاريخ صلاحية؛ أدخل تاريخ الصلاحية الفعلي لكل سطر معدود.");
                targetDimension = new CountDimension(line.ExpiryDate, status, batch);
                if (desiredByDimension.ContainsKey(targetDimension))
                    throw Validation("lines", "سطرا جرد بنفس الصلاحية والتشغيلة؛ اجمعهما في سطر واحد.");
                desiredByDimension[targetDimension] = counted;
            }
            else if (sourceDimension is not null)
            {
                // Zeroed expected line: desired total for that dimension is 0
                // unless another line re-creates the same dimension.
                targetDimension = sourceDimension;
                desiredByDimension.TryAdd(targetDimension, ExactRational.Zero);
            }

            linePlans.Add(new CountLinePlan(line, sourceDimension, targetDimension,
                sourceDimension is null ? ExactRational.Zero : DimensionTotal(sourceDimension),
                counted, JsonSerializer.Serialize(componentEvidence)));
        }

        foreach (var dimension in dimensionStates.Keys)
        {
            if (DimensionNeedsRepresentation(dimension) && !representedDimensions.Contains(dimension))
                throw Validation("lines", $"سطر الصلاحية {dimension.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "بدون تاريخ"} غير موجود في طلب الجرد؛ اكتب كميته الفعلية أو صفر.");
        }
        if (context.Reference is null && (linePlans.Any(plan => !plan.CountedReference.IsZero) || context.Identities.Any(state => state.BalanceExact.HasValue && !state.BalanceExact.Value.IsZero)))
            throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد للصنف؛ لا يمكن ترحيل جرد بكمية قبل اعتماد العبوة.", ["INV-D06"]);

        var beforeTotal = dimensionStates.Keys.Aggregate(ExactRational.Zero, (sum, dimension) => sum.Add(DimensionTotal(dimension)));
        var afterTotal = desiredByDimension.Values.Aggregate(ExactRational.Zero, (sum, value) => sum.Add(value));

        var item = new StockCountItem
        {
            Id = Guid.NewGuid(),
            StockCountSessionId = session.Id,
            CatalogProductId = context.ProductId,
            Status = StockCountItemStatus.Posted,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = requestFingerprint,
            ExpectedFingerprint = context.Fingerprint,
            BeforeExactNumerator = beforeTotal.Numerator.ToString(CultureInfo.InvariantCulture),
            BeforeExactDenominator = beforeTotal.Denominator.ToString(CultureInfo.InvariantCulture),
            AfterExactNumerator = afterTotal.Numerator.ToString(CultureInfo.InvariantCulture),
            AfterExactDenominator = afterTotal.Denominator.ToString(CultureInfo.InvariantCulture),
            PackagingSnapshotJson = context.Snapshot is null ? "{}" : JsonSerializer.Serialize(new
            {
                definitionId = context.Snapshot.DefinitionId,
                versionNumber = context.Snapshot.VersionNumber,
                levels = context.Levels.Values.OrderBy(level => level.LevelOrder).Select(level => new
                {
                    unitDefinitionId = level.UnitDefinitionId,
                    unitNameAr = level.UnitNameAr,
                    levelOrder = level.LevelOrder,
                    unitsPerReferenceUnit = ExactText(level.Factor)
                })
            }),
            CountedByUserId = currentUser.UserId!.Value,
            CountedAtUtc = now
        };
        dbContext.StockCountItems.Add(item);

        // Preferred target identity per desired dimension (existing reference
        // unit first, otherwise the largest existing unit, otherwise a new
        // reference-unit identity for a newly found expiry/batch).
        var storeLocation = await dbContext.StoreLocations.SingleOrDefaultAsync(store => store.Id == session.StoreLocationId, cancellationToken)
            ?? throw new ApplicationNotFoundException("مخزن الجرد غير موجود.");
        var targetIdentityByDimension = new Dictionary<CountDimension, CountIdentityState>();
        CountIdentityState TargetState(CountDimension dimension)
        {
            if (targetIdentityByDimension.TryGetValue(dimension, out var existing)) return existing;
            var states = dimensionStates.GetValueOrDefault(dimension) ?? [];
            var preferred = states
                .OrderBy(state => context.Reference is not null && state.Identity.UnitDefinitionId == context.Reference.UnitDefinitionId ? 0 : 1)
                .ThenBy(state => state.Level?.LevelOrder ?? int.MaxValue)
                .ThenBy(state => state.Identity.Id)
                .FirstOrDefault();
            if (preferred is null)
            {
                if (context.Reference is null)
                    throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد لإنشاء موضع مخزون جديد من الجرد.", ["INV-D06"]);
                var identity = new StockIdentity
                {
                    Id = Guid.NewGuid(),
                    CatalogProductId = context.ProductId,
                    StoreLocationId = session.StoreLocationId,
                    UnitDefinitionId = context.Reference.UnitDefinitionId,
                    ExpiryDate = dimension.ExpiryDate,
                    BatchIdentityStatus = dimension.BatchIdentityStatus,
                    BatchReference = dimension.BatchReference,
                    StockIdentityKey = BuildIdentityKey(context.ProductId, session.StoreLocationId, context.Reference.UnitDefinitionId, dimension.ExpiryDate, dimension.BatchIdentityStatus, dimension.BatchReference),
                    Provenance = "MODERN",
                    CreatedByUserId = currentUser.UserId,
                    UpdatedByUserId = currentUser.UserId,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now,
                    StoreLocation = storeLocation
                };
                dbContext.StockIdentities.Add(identity);
                preferred = new CountIdentityState { Identity = identity, Balance = null, BalanceExact = null, Level = context.Reference };
                context.Identities.Add(preferred);
                stateById[identity.Id] = preferred;
            }
            targetIdentityByDimension[dimension] = preferred;
            return preferred;
        }

        var itemLines = new List<StockCountItemLine>();
        foreach (var plan in linePlans)
        {
            var itemLine = new StockCountItemLine
            {
                Id = Guid.NewGuid(),
                StockCountItemId = item.Id,
                SourceStockIdentityId = EffectiveSourceIds(plan.Request).FirstOrDefault() is var first && first != Guid.Empty ? first : null,
                TargetStockIdentityId = plan.TargetDimension is null ? null : TargetState(plan.TargetDimension).Identity.Id,
                BeforeExpiryDate = plan.SourceDimension?.ExpiryDate,
                AfterExpiryDate = plan.TargetDimension?.ExpiryDate ?? plan.Request.ExpiryDate,
                BatchReference = plan.TargetDimension?.BatchReference ?? Clean(plan.Request.BatchReference),
                BeforeExactNumerator = plan.BeforeReference.Numerator.ToString(CultureInfo.InvariantCulture),
                BeforeExactDenominator = plan.BeforeReference.Denominator.ToString(CultureInfo.InvariantCulture),
                AfterExactNumerator = plan.CountedReference.Numerator.ToString(CultureInfo.InvariantCulture),
                AfterExactDenominator = plan.CountedReference.Denominator.ToString(CultureInfo.InvariantCulture),
                ComponentsJson = plan.ComponentsJson,
                StockCountItem = item
            };
            itemLines.Add(itemLine);
            dbContext.StockCountItemLines.Add(itemLine);
        }
        var lineIdByDimension = new Dictionary<CountDimension, Guid>();
        for (var i = 0; i < linePlans.Count; i++)
        {
            if (linePlans[i].TargetDimension is not null) lineIdByDimension.TryAdd(linePlans[i].TargetDimension!, itemLines[i].Id);
            if (linePlans[i].SourceDimension is not null) lineIdByDimension.TryAdd(linePlans[i].SourceDimension!, itemLines[i].Id);
        }

        // Net change per dimension, then pair surpluses with deficits so an
        // expiry correction transfers cost instead of destroying it.
        var dimensions = dimensionStates.Keys.Union(desiredByDimension.Keys)
            .OrderBy(dimension => dimension.ExpiryDate.HasValue ? 0 : 1)
            .ThenBy(dimension => dimension.ExpiryDate)
            .ThenBy(dimension => dimension.BatchReference ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(dimension => dimension.BatchIdentityStatus.ToString(), StringComparer.Ordinal)
            .ToList();
        var drainQueue = new Queue<(CountIdentityState State, CountDimension Dimension, ExactRational AmountReference)>();
        var addQueue = new Queue<(CountIdentityState State, CountDimension Dimension, ExactRational AmountReference)>();
        foreach (var dimension in dimensions)
        {
            var current = dimensionStates.ContainsKey(dimension) ? DimensionTotal(dimension) : ExactRational.Zero;
            var desired = desiredByDimension.GetValueOrDefault(dimension, ExactRational.Zero);
            var net = desired.Subtract(current);
            if (net.IsZero) continue;
            if (net.IsNegative)
            {
                var remaining = net.Multiply(ExactRational.FromDecimal(-1m));
                var states = (dimensionStates.GetValueOrDefault(dimension) ?? [])
                    .Where(state => state.BalanceExact.HasValue && !state.BalanceExact.Value.IsZero && !state.BalanceExact.Value.IsNegative)
                    .OrderBy(state => context.Reference is not null && state.Identity.UnitDefinitionId == context.Reference.UnitDefinitionId ? 1 : 0)
                    .ThenBy(state => state.Identity.Id)
                    .ToList();
                foreach (var state in states)
                {
                    if (remaining.IsZero) break;
                    var available = ReferenceQuantity(context, state) ?? ExactRational.Zero;
                    var take = CompareExact(available, remaining) <= 0 ? available : remaining;
                    if (take.IsZero) continue;
                    drainQueue.Enqueue((state, dimension, take));
                    remaining = remaining.Subtract(take);
                }
                if (!remaining.IsZero)
                    throw new ApplicationDataIntegrityException("رصيد سطر الجرد لا يكفي لتغطية الفرق المحسوب.");
            }
            else
            {
                addQueue.Enqueue((TargetState(dimension), dimension, net));
            }
        }

        var runningBalance = context.Identities.ToDictionary(
            state => state.Identity.Id,
            state => state.BalanceExact ?? ExactRational.Zero);
        var movements = new List<StockMovement>();
        var sequence = 0;

        StockMovement NewCountMovement(CountIdentityState state, CountDimension dimension, ExactRational deltaReference)
        {
            if (context.Reference is null || state.Level is null)
                throw new ApplicationBlockedException("وحدة موضع المخزون خارج تعريف العبوة المعتمد؛ لا يمكن ترحيل فرق الجرد.", ["INV-D06"]);
            var deltaIdentity = deltaReference.Multiply(state.Level.Factor).Divide(context.Reference.Factor);
            var before = runningBalance[state.Identity.Id];
            var after = before.Add(deltaIdentity);
            if (after.IsNegative) throw new ApplicationConflictException("نتيجة الجرد ستنتج رصيدًا سالبًا لموضع مخزون.");
            runningBalance[state.Identity.Id] = after;
            var movement = new StockMovement
            {
                Id = Guid.NewGuid(),
                StockIdentityId = state.Identity.Id,
                CatalogProductId = context.ProductId,
                StoreLocationId = session.StoreLocationId,
                UnitDefinitionId = state.Identity.UnitDefinitionId,
                PackagingDefinitionId = context.Snapshot?.DefinitionId,
                PackagingVersionNumber = context.Snapshot?.VersionNumber,
                ConversionOutcome = deltaIdentity.TryToPostgresDecimal(out _) ? "EXACT" : "EXACT_RATIONAL",
                Quantity = ToOperationalDecimal(deltaIdentity),
                ExactQuantityNumerator = deltaIdentity.Numerator.ToString(CultureInfo.InvariantCulture),
                ExactQuantityDenominator = deltaIdentity.Denominator.ToString(CultureInfo.InvariantCulture),
                RequestedQuantityText = ExactText(deltaReference),
                LossReason = InventoryLossReason.CountCorrection,
                MovementType = StockMovementType.Adjustment,
                State = StockMovementState.Posted,
                SourceModule = "Inventory",
                SourceDocumentId = session.Id.ToString(),
                SourceLineId = lineIdByDimension.GetValueOrDefault(dimension, item.Id).ToString(),
                PostingVersion = 1,
                IdempotencyKey = $"count-item:{item.Id:N}:{sequence++}",
                Reason = Clean(request.Reason) ?? Clean(session.Reason) ?? "جرد مخزون",
                CorrelationId = Guid.NewGuid().ToString("N"),
                ActorUserId = currentUser.UserId,
                BalanceBeforeExactNumerator = before.Numerator.ToString(CultureInfo.InvariantCulture),
                BalanceBeforeExactDenominator = before.Denominator.ToString(CultureInfo.InvariantCulture),
                BalanceAfterExactNumerator = after.Numerator.ToString(CultureInfo.InvariantCulture),
                BalanceAfterExactDenominator = after.Denominator.ToString(CultureInfo.InvariantCulture),
                StockCountItemId = item.Id,
                EffectiveAtUtc = now,
                CreatedAtUtc = now,
                PostedAtUtc = now,
                StockIdentity = state.Identity
            };
            movements.Add(movement);
            dbContext.StockMovements.Add(movement);
            return movement;
        }

        ExactRational IdentityQuantity(CountIdentityState state, ExactRational referenceQuantity)
            => referenceQuantity.Multiply(state.Level!.Factor).Divide(context.Reference!.Factor);

        while (drainQueue.Count > 0 && addQueue.Count > 0)
        {
            var drain = drainQueue.Dequeue();
            var add = addQueue.Dequeue();
            var paired = CompareExact(drain.AmountReference, add.AmountReference) <= 0 ? drain.AmountReference : add.AmountReference;
            var outbound = NewCountMovement(drain.State, drain.Dimension, paired.Multiply(ExactRational.FromDecimal(-1m)));
            var inbound = NewCountMovement(add.State, add.Dimension, paired);
            await RecordCountCostTransferAsync(outbound, inbound, drain.State.Identity.Id, add.State.Identity.Id,
                IdentityQuantity(drain.State, paired), IdentityQuantity(add.State, paired), now, cancellationToken);
            if (CompareExact(drain.AmountReference, paired) > 0)
                drainQueue.Enqueue((drain.State, drain.Dimension, drain.AmountReference.Subtract(paired)));
            if (CompareExact(add.AmountReference, paired) > 0)
                addQueue.Enqueue((add.State, add.Dimension, add.AmountReference.Subtract(paired)));
        }
        while (drainQueue.Count > 0)
        {
            var drain = drainQueue.Dequeue();
            var movement = NewCountMovement(drain.State, drain.Dimension, drain.AmountReference.Multiply(ExactRational.FromDecimal(-1m)));
            await RecordCostReleaseAsync(movement, drain.State.Identity.Id, IdentityQuantity(drain.State, drain.AmountReference),
                InventoryCostMovementKind.Adjustment, now, cancellationToken);
        }
        while (addQueue.Count > 0)
        {
            var add = addQueue.Dequeue();
            var movement = NewCountMovement(add.State, add.Dimension, add.AmountReference);
            RecordUnknownAdjustmentCost(movement, add.State.Identity.Id, IdentityQuantity(add.State, add.AmountReference), now);
        }

        foreach (var state in context.Identities)
        {
            var final = runningBalance[state.Identity.Id];
            var touched = movements.Any(movement => movement.StockIdentityId == state.Identity.Id);
            if (!touched && state.Balance is not null) continue;
            if (!touched && final.IsZero) continue;
            if (state.Balance is null)
            {
                state.Balance = new StockBalance
                {
                    Id = Guid.NewGuid(),
                    StockIdentityId = state.Identity.Id,
                    EvidenceSource = "STOCK_COUNT_ESTABLISHED",
                    AsOfUtc = now,
                    UpdatedAtUtc = now
                };
                dbContext.StockBalances.Add(state.Balance);
            }
            ApplyBalance(state.Balance, final, now);
            if (state.Balance.EvidenceSource == "POSTED_MOVEMENTS" && touched)
                state.Balance.EvidenceSource = "STOCK_COUNT_POSTED";
        }

        var previousItems = await dbContext.StockCountItems
            .Where(existing => existing.StockCountSessionId == session.Id && existing.CatalogProductId == context.ProductId
                && existing.Status == StockCountItemStatus.Posted && existing.Id != item.Id)
            .ToListAsync(cancellationToken);
        foreach (var previous in previousItems) previous.Status = StockCountItemStatus.Superseded;

        session.Status = StockCountSessionStatus.InProgress;
        session.UpdatedAtUtc = now;
        var variance = afterTotal.Subtract(beforeTotal);
        auditService.Record(new AuditEventData("INVENTORY_COUNT_ITEM_POSTED", "inventory", "count_item_post", "SUCCESS",
            ResourceType: "stock_count_item", ResourceId: item.Id.ToString(),
            Reason: Clean(request.Reason) ?? Clean(session.Reason),
            SourceReference: $"count-session:{session.Id:N}",
            Before: Evidence(("catalogProductId", context.ProductId), ("exactNumerator", beforeTotal.Numerator.ToString()), ("exactDenominator", beforeTotal.Denominator.ToString())),
            After: Evidence(("catalogProductId", context.ProductId), ("exactNumerator", afterTotal.Numerator.ToString()), ("exactDenominator", afterTotal.Denominator.ToString()),
                ("varianceNumerator", variance.Numerator.ToString()), ("varianceDenominator", variance.Denominator.ToString()),
                ("kind", session.Kind.ToString()), ("movementCount", movements.Count), ("countedByUserId", currentUser.UserId))));

        await SaveAsync(cancellationToken);
        return await BuildCountPostResponseAsync(item, idempotentReplay: false, cancellationToken);
    }

    private async Task<StockCountProductPostResponse> BuildCountPostResponseAsync(
        StockCountItem item, bool idempotentReplay, CancellationToken cancellationToken)
    {
        var lines = await dbContext.StockCountItemLines.AsNoTracking()
            .Where(line => line.StockCountItemId == item.Id)
            .OrderBy(line => line.Id)
            .ToListAsync(cancellationToken);
        var movements = await dbContext.StockMovements.AsNoTracking()
            .Include(movement => movement.StockIdentity)
            .Where(movement => movement.StockCountItemId == item.Id)
            .OrderBy(movement => movement.CreatedAtUtc).ThenBy(movement => movement.Id)
            .ToListAsync(cancellationToken);
        var session = await dbContext.StockCountSessions.AsNoTracking()
            .SingleAsync(existing => existing.Id == item.StockCountSessionId, cancellationToken);
        var context = await LoadCountProductContextAsync(session, item.CatalogProductId, tracked: false, cancellationToken);
        var countedByName = await dbContext.UserAccounts.AsNoTracking()
            .Where(user => user.Id == item.CountedByUserId)
            .Select(user => user.DisplayName).SingleOrDefaultAsync(cancellationToken);
        var progress = await CountProgressAsync(session, cancellationToken);
        var before = ReadExact(item.BeforeExactNumerator, item.BeforeExactDenominator, null);
        var after = ReadExact(item.AfterExactNumerator, item.AfterExactDenominator, null);
        var variance = after.Subtract(before);
        return new StockCountProductPostResponse(
            item.Id, item.StockCountSessionId, item.CatalogProductId, idempotentReplay,
            ExactText(before), before.Numerator.ToString(CultureInfo.InvariantCulture), before.Denominator.ToString(CultureInfo.InvariantCulture),
            ExactText(after), after.Numerator.ToString(CultureInfo.InvariantCulture), after.Denominator.ToString(CultureInfo.InvariantCulture),
            ExactText(variance), item.CountedByUserId, item.CountedAtUtc,
            lines.Select(line => new StockCountPostedLineResponse(
                line.Id, line.SourceStockIdentityId, line.TargetStockIdentityId, line.BeforeExpiryDate, line.AfterExpiryDate, line.BatchReference,
                ExactText(ReadExact(line.BeforeExactNumerator, line.BeforeExactDenominator, null)), line.BeforeExactNumerator, line.BeforeExactDenominator,
                ExactText(ReadExact(line.AfterExactNumerator, line.AfterExactDenominator, null)), line.AfterExactNumerator, line.AfterExactDenominator,
                line.ComponentsJson)).ToList(),
            movements.Select(movement => new StockCountPostedMovementResponse(
                movement.Id, movement.StockIdentityId, movement.StockIdentity?.ExpiryDate, movement.StockIdentity?.BatchReference,
                FormatQuantity(movement.ExactQuantityNumerator, movement.ExactQuantityDenominator, movement.Quantity) ?? "0",
                movement.ExactQuantityNumerator ?? "0", movement.ExactQuantityDenominator ?? "1",
                FormatQuantity(movement.BalanceBeforeExactNumerator, movement.BalanceBeforeExactDenominator, null) ?? "0",
                FormatQuantity(movement.BalanceAfterExactNumerator, movement.BalanceAfterExactDenominator, null) ?? "0",
                movement.CostStatus, movement.CostAmount?.ToString("0.0000", CultureInfo.InvariantCulture))).ToList(),
            await BuildCountProductResponseAsync(context, cancellationToken),
            countedByName,
            progress);
    }

    public async Task<StockCountSessionResponse> CompleteCountSessionAsync(
        Guid sessionId, CompleteStockCountSessionRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.perform");
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_count_sessions WHERE id = {sessionId} FOR UPDATE", cancellationToken);
            var session = await dbContext.StockCountSessions.SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken)
                ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
            var scopeCount = await dbContext.StockCountScopeProducts.CountAsync(item => item.StockCountSessionId == sessionId, cancellationToken);
            var countedCount = await dbContext.StockCountItems
                .Where(item => item.StockCountSessionId == sessionId && item.Status == StockCountItemStatus.Posted)
                .Select(item => item.CatalogProductId).Distinct().CountAsync(cancellationToken);
            if (session.Status == StockCountSessionStatus.Posted)
            {
                await transaction.CommitAsync(cancellationToken);
                return MapCount(session, [], 0, 1, 25, GetConcurrencyToken(session), scopeCount, countedCount);
            }
            if (session.Status is not (StockCountSessionStatus.Draft or StockCountSessionStatus.InProgress or StockCountSessionStatus.Review))
                throw new ApplicationConflictException("لا يمكن إكمال جلسة الجرد في حالتها الحالية.");
            var pendingLegacyLines = await dbContext.StockCountLines
                .CountAsync(item => item.StockCountSessionId == sessionId && item.ReviewState != "POSTED", cancellationToken);
            if (pendingLegacyLines > 0)
                throw new ApplicationConflictException("الجلسة تحتوي سطور جرد قديمة غير مرحّلة؛ اعتمدها من مسار المراجعة أولًا.");
            if (session.Kind == StockCountKind.Full && countedCount < scopeCount)
                throw new ApplicationConflictException($"الجرد الكامل لم يكتمل: اتجرد {countedCount} من {scopeCount} صنف؛ الأصناف المحفوظة مرحّلة بالفعل والجلسة تظل مفتوحة.");
            if (session.Kind == StockCountKind.Random && countedCount == 0)
                throw new ApplicationConflictException("الجرد العشوائي لا يحتوي على صنف محفوظ بعد.");

            var now = clock.UtcNow;
            session.Status = StockCountSessionStatus.Posted;
            session.CompletedByUserId = currentUser.UserId;
            session.CompletedAtUtc = now;
            session.ApprovedByUserId = currentUser.UserId;
            session.UpdatedAtUtc = now;
            auditService.Record(new AuditEventData("INVENTORY_COUNT_SESSION_COMPLETED", "inventory", "count_session_complete", "SUCCESS",
                ResourceType: "stock_count_session", ResourceId: session.Id.ToString(), Reason: Clean(request.Reason) ?? Clean(session.Reason),
                After: Evidence(("kind", session.Kind.ToString()), ("scopeProductCount", scopeCount), ("countedProductCount", countedCount), ("completedByUserId", currentUser.UserId))));
            await SaveAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MapCount(session, [], 0, 1, 25, GetConcurrencyToken(session), scopeCount, countedCount);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    /// <summary>
    /// Cost transfer for a count expiry/batch correction. Quantities are in
    /// each identity's own unit, so a strip-unit position can move its cost
    /// into a box-unit position without rounding.
    /// </summary>
    private async Task RecordCountCostTransferAsync(
        StockMovement outbound, StockMovement inbound,
        Guid sourceIdentityId, Guid destinationIdentityId,
        ExactRational sourceQuantity, ExactRational destinationQuantity,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        var layers = await dbContext.InventoryCostLayers
            .Where(layer => layer.StockIdentityId == sourceIdentityId && !layer.RemainingQuantityNumerator.StartsWith("-"))
            .OrderBy(layer => layer.EffectiveAtUtc).ThenBy(layer => layer.SourceStockMovementId).ThenBy(layer => layer.Id)
            .ToListAsync(cancellationToken);
        var remainingSource = sourceQuantity;
        var movedValue = 0m;
        var hasUnknown = false;
        foreach (var sourceLayer in layers)
        {
            if (remainingSource.IsZero) break;
            var available = ReadExact(sourceLayer.RemainingQuantityNumerator, sourceLayer.RemainingQuantityDenominator, null);
            if (available.IsZero) continue;
            var takeSource = CompareExact(available, remainingSource) <= 0 ? available : remainingSource;
            var takeDestination = destinationQuantity.Multiply(takeSource).Divide(sourceQuantity);
            decimal? value = null;
            if (sourceLayer.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero && sourceLayer.RemainingValue.HasValue)
            {
                value = InventoryCostMath.AllocateLayerValue(sourceLayer.RemainingValue.Value, sourceLayer.UnitCostScale12, takeSource, available);
                sourceLayer.RemainingValue -= value.Value;
                movedValue += value.Value;
            }
            else hasUnknown = true;
            var nextSource = available.Subtract(takeSource);
            sourceLayer.RemainingQuantityNumerator = nextSource.Numerator.ToString(CultureInfo.InvariantCulture);
            sourceLayer.RemainingQuantityDenominator = nextSource.Denominator.ToString(CultureInfo.InvariantCulture);

            var outCostMovement = new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = outbound.Id, StockIdentityId = sourceIdentityId, CostLayerId = sourceLayer.Id,
                Kind = InventoryCostMovementKind.TransferOut, Status = sourceLayer.Status,
                QuantityNumerator = takeSource.Multiply(ExactRational.FromDecimal(-1m)).Numerator.ToString(CultureInfo.InvariantCulture),
                QuantityDenominator = takeSource.Denominator.ToString(CultureInfo.InvariantCulture),
                Amount = value.HasValue ? -value.Value : null,
                IdempotencyKey = $"cost:counttransferout:{outbound.Id:N}:{sourceLayer.Id:N}",
                EffectiveAtUtc = outbound.EffectiveAtUtc, CreatedAtUtc = now
            };
            var destinationLayerId = Guid.NewGuid();
            dbContext.InventoryCostLayers.Add(new InventoryCostLayer
            {
                Id = destinationLayerId, StockIdentityId = destinationIdentityId, SourceStockMovementId = inbound.Id,
                ParentCostLayerId = sourceLayer.Id, SourceDocumentId = inbound.SourceDocumentId, SourceLineId = inbound.SourceLineId,
                Status = sourceLayer.Status, Currency = sourceLayer.Currency,
                SourceAmount = value, OriginalValue = value, RemainingValue = value, UnitCostScale12 = value.HasValue && !takeDestination.IsZero ? InventoryCostMath.DivideToUnitCostScale12(value.Value, takeDestination) : null,
                OriginalQuantityNumerator = takeDestination.Numerator.ToString(CultureInfo.InvariantCulture),
                OriginalQuantityDenominator = takeDestination.Denominator.ToString(CultureInfo.InvariantCulture),
                RemainingQuantityNumerator = takeDestination.Numerator.ToString(CultureInfo.InvariantCulture),
                RemainingQuantityDenominator = takeDestination.Denominator.ToString(CultureInfo.InvariantCulture),
                EffectiveAtUtc = inbound.EffectiveAtUtc, CreatedAtUtc = now
            });
            dbContext.InventoryCostMovements.Add(outCostMovement);
            dbContext.InventoryCostMovements.Add(new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = inbound.Id, StockIdentityId = destinationIdentityId, CostLayerId = destinationLayerId,
                OriginalCostMovementId = outCostMovement.Id, Kind = InventoryCostMovementKind.TransferIn, Status = sourceLayer.Status,
                QuantityNumerator = takeDestination.Numerator.ToString(CultureInfo.InvariantCulture),
                QuantityDenominator = takeDestination.Denominator.ToString(CultureInfo.InvariantCulture),
                Amount = value,
                IdempotencyKey = $"cost:counttransferin:{inbound.Id:N}:{sourceLayer.Id:N}",
                EffectiveAtUtc = inbound.EffectiveAtUtc, CreatedAtUtc = now
            });
            remainingSource = remainingSource.Subtract(takeSource);
        }

        if (!remainingSource.IsZero)
        {
            // Balance existed without a matching cost layer (for example an
            // unreviewed opening). Preserve the destination quantity with an
            // explicit unknown-cost layer instead of inventing a value.
            hasUnknown = true;
            var remainingDestination = destinationQuantity.Multiply(remainingSource).Divide(sourceQuantity);
            var unknownLayerId = Guid.NewGuid();
            dbContext.InventoryCostLayers.Add(new InventoryCostLayer
            {
                Id = unknownLayerId, StockIdentityId = destinationIdentityId, SourceStockMovementId = inbound.Id,
                SourceDocumentId = inbound.SourceDocumentId, SourceLineId = inbound.SourceLineId,
                Status = InventoryCostStatus.Unknown, Currency = "EGP",
                OriginalQuantityNumerator = remainingDestination.Numerator.ToString(CultureInfo.InvariantCulture),
                OriginalQuantityDenominator = remainingDestination.Denominator.ToString(CultureInfo.InvariantCulture),
                RemainingQuantityNumerator = remainingDestination.Numerator.ToString(CultureInfo.InvariantCulture),
                RemainingQuantityDenominator = remainingDestination.Denominator.ToString(CultureInfo.InvariantCulture),
                EffectiveAtUtc = inbound.EffectiveAtUtc, CreatedAtUtc = now
            });
            dbContext.InventoryCostMovements.Add(new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = inbound.Id, StockIdentityId = destinationIdentityId, CostLayerId = unknownLayerId,
                Kind = InventoryCostMovementKind.TransferIn, Status = InventoryCostStatus.Unknown,
                QuantityNumerator = remainingDestination.Numerator.ToString(CultureInfo.InvariantCulture),
                QuantityDenominator = remainingDestination.Denominator.ToString(CultureInfo.InvariantCulture),
                IdempotencyKey = $"cost:counttransferin:{inbound.Id:N}:unknown",
                EffectiveAtUtc = inbound.EffectiveAtUtc, CreatedAtUtc = now
            });
        }

        var complete = remainingSource.IsZero && !hasUnknown;
        var status = complete
            ? movedValue == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified
            : movedValue > 0m ? InventoryCostStatus.Partial : InventoryCostStatus.Unknown;
        outbound.CostStatus = status;
        inbound.CostStatus = status;
        outbound.CostAmount = movedValue;
        inbound.CostAmount = movedValue;
    }
}
