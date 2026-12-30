using System.Globalization;
using System.Data;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Inventory.Services;

public sealed partial class InventoryCoreService(
    PharmaCoreDbContext dbContext,
    IProductsCatalogReader productsReader,
    IProductPackagingReader packagingReader,
    ICurrentUserContext currentUser,
    IAuditService auditService,
    IClock clock,
    IPharmacyCalendar pharmacyCalendar) : IInventoryCoreService
{
    private static readonly IReadOnlyList<string> OpeningDecisionCodes =
        ["INV-D03", "INV-D04", "INV-D06", "INV-D09", "INV-D12"];

    private static readonly IReadOnlyList<string> PostingDecisionCodes =
        ["INV-D03", "INV-D04", "INV-D06", "INV-D07", "INV-D08", "INV-D09", "INV-D11", "INV-D12"];

    public async Task<InventoryCostReviewPage> QueryOpeningCostReviewAsync(QueryInventoryCostReviewRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.cost.review");
        if (request.ExpiryFrom.HasValue && request.ExpiryTo.HasValue && request.ExpiryFrom > request.ExpiryTo)
            throw Validation("expiry", "فترة الصلاحية لازم تكون صحيحة.");
        var query = from layer in dbContext.InventoryCostLayers.AsNoTracking()
                    join identity in dbContext.StockIdentities.AsNoTracking() on layer.StockIdentityId equals identity.Id
                    join product in dbContext.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                    join store in dbContext.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                    join unit in dbContext.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                    where layer.ParentCostLayerId == null && layer.Status == InventoryCostStatus.Unknown
                    select new { layer, identity, product, store, unit };
        if (request.StoreId.HasValue) query = query.Where(x => x.identity.StoreLocationId == request.StoreId.Value);
        if (request.ExpiryFrom.HasValue) query = query.Where(x => x.identity.ExpiryDate >= request.ExpiryFrom.Value);
        if (request.ExpiryTo.HasValue) query = query.Where(x => x.identity.ExpiryDate <= request.ExpiryTo.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(x => x.product.NameAr.Contains(term) || (x.product.NameEn != null && x.product.NameEn.Contains(term))
                || x.layer.SourceDocumentId.Contains(term) || (x.layer.SourceLineId != null && x.layer.SourceLineId.Contains(term)));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = request.ToPageRequest();
        var rows = await query.OrderBy(x => x.product.NameAr).ThenBy(x => x.store.NameAr).ThenBy(x => x.identity.ExpiryDate).ThenBy(x => x.layer.Id)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(x => new InventoryCostReviewRow(x.layer.Id, x.identity.Id, x.product.Id, x.product.NameAr,
                x.store.Id, x.store.NameAr, x.unit.Id, x.unit.NameAr, x.layer.OriginalQuantityNumerator,
                x.layer.OriginalQuantityDenominator, x.layer.RemainingQuantityNumerator, x.layer.RemainingQuantityDenominator,
                x.identity.ExpiryDate, x.layer.SourceDocumentId, x.layer.SourceLineId, x.layer.Status.ToString(),
                EF.Property<uint>(x.layer, "xmin"), dbContext.InventoryCostMovements.Count(m => m.CostLayerId == x.layer.Id && m.Kind == InventoryCostMovementKind.OpeningCostApproval)))
            .ToListAsync(cancellationToken);
        return new InventoryCostReviewPage(rows, page.Page, page.PageSize, total);
    }

    public async Task<InventoryCostApprovalHistoryPage> QueryOpeningCostApprovalHistoryAsync(QueryInventoryCostReviewRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.cost.review");
        var query = from movement in dbContext.InventoryCostMovements.AsNoTracking()
                    join layer in dbContext.InventoryCostLayers.AsNoTracking() on movement.CostLayerId equals layer.Id
                    join identity in dbContext.StockIdentities.AsNoTracking() on layer.StockIdentityId equals identity.Id
                    join product in dbContext.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                    join store in dbContext.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                    join unit in dbContext.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                    join actor in dbContext.UserAccounts.AsNoTracking() on movement.ActorUserId equals actor.Id into actorRows
                    from actor in actorRows.DefaultIfEmpty()
                    where movement.Kind == InventoryCostMovementKind.OpeningCostApproval
                    select new { movement, layer, product, store, unit, actor };
        if (request.StoreId.HasValue) query = query.Where(x => x.store.Id == request.StoreId.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            query = query.Where(x => x.product.NameAr.Contains(term) || x.movement.SourceEvidenceReference!.Contains(term) || x.movement.Reason!.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = request.ToPageRequest();
        var selected = await query.OrderByDescending(x => x.movement.CreatedAtUtc).ThenBy(x => x.movement.Id).Skip(page.Skip).Take(page.PageSize)
            .Select(x => new { Id = x.movement.Id, LayerId = x.layer.Id, ProductName = x.product.NameAr, StoreName = x.store.NameAr, UnitName = x.unit.NameAr,
                x.movement.QuantityNumerator, x.movement.QuantityDenominator, Amount = x.movement.Amount!.Value, x.movement.Status,
                ActorName = x.actor == null ? null : x.actor.DisplayName, x.movement.Reason, x.movement.SourceEvidenceReference, x.movement.CreatedAtUtc })
            .ToListAsync(cancellationToken);
        var rows = selected.Select(x => new InventoryCostApprovalHistoryRow(x.Id, x.LayerId, x.ProductName, x.StoreName, x.UnitName,
            x.QuantityNumerator, x.QuantityDenominator, x.Amount.ToString("0.0000", CultureInfo.InvariantCulture), x.Status.ToString(),
            x.ActorName, x.Reason!, x.SourceEvidenceReference!, x.CreatedAtUtc)).ToArray();
        return new InventoryCostApprovalHistoryPage(rows, page.Page, page.PageSize, total);
    }

    public async Task<InventoryCostReviewResult> ApproveOpeningCostAsync(Guid costLayerId, ApproveOpeningCostRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.cost.review");
        if (!decimal.TryParse(request.AcquisitionAmountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            || amount < 0m || decimal.Round(amount, 4, MidpointRounding.AwayFromZero) != amount)
            throw Validation("acquisitionAmountText", "اكتب تكلفة مؤكدة بأربع خانات عشرية كحد أقصى، أو صفر مؤكد.");
        if (string.IsNullOrWhiteSpace(request.Reason) || string.IsNullOrWhiteSpace(request.SourceEvidenceReference) || string.IsNullOrWhiteSpace(request.IdempotencyKey))
            throw Validation("review", "سبب الاعتماد ومرجع المستند ومفتاح العملية مطلوبين.");

        var identityId = await dbContext.InventoryCostLayers.AsNoTracking().Where(x => x.Id == costLayerId)
            .Select(x => (Guid?)x.StockIdentityId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationNotFoundException("طبقة التكلفة غير موجودة.");
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({request.IdempotencyKey.Trim()}, 0))", cancellationToken);
        var prior = await dbContext.InventoryCostMovements.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey.Trim(), cancellationToken);
        if (prior is not null)
        {
            if (prior.CostLayerId != costLayerId || prior.Kind != InventoryCostMovementKind.OpeningCostApproval || prior.Amount != amount
                || !string.Equals(prior.Reason, request.Reason.Trim(), StringComparison.Ordinal)
                || !string.Equals(prior.SourceEvidenceReference, request.SourceEvidenceReference.Trim(), StringComparison.Ordinal))
                throw new ApplicationConflictException("مفتاح العملية مستخدم لاعتماد مختلف.");
            await transaction.CommitAsync(cancellationToken);
            return new InventoryCostReviewResult(costLayerId, prior.Status.ToString(), "تم اعتماد التكلفة بالفعل.", prior.Amount?.ToString("0.0000", CultureInfo.InvariantCulture));
        }
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_identities WHERE id = {identityId} FOR UPDATE", cancellationToken);
        var root = await dbContext.InventoryCostLayers.SingleOrDefaultAsync(x => x.Id == costLayerId, cancellationToken)
            ?? throw new ApplicationNotFoundException("طبقة التكلفة غير موجودة.");
        if (root.ParentCostLayerId.HasValue) throw new ApplicationConflictException("اعتماد التكلفة يبدأ من طبقة رصيد البداية الأصلية.");
        if (root.Status != InventoryCostStatus.Unknown) throw new ApplicationConflictException("طبقة التكلفة لم تعد مجهولة؛ حدّث قائمة المراجعة.");
        if (GetConcurrencyToken(root) != request.ConcurrencyToken) throw new ApplicationConflictException("بيانات التكلفة اتغيرت. حدّث القائمة قبل الاعتماد.");
        StockMovement? sourceMovement = null;
        OpeningStockBaseline? sourceBaseline = null;
        if (root.SourceStockMovementId.HasValue)
        {
            sourceMovement = await dbContext.StockMovements.SingleOrDefaultAsync(x => x.Id == root.SourceStockMovementId.Value, cancellationToken)
                ?? throw new ApplicationDataIntegrityException("حركة رصيد البداية المرتبطة بطبقة التكلفة غير موجودة.");
            if (sourceMovement.MovementType != StockMovementType.Opening || sourceMovement.State != StockMovementState.Posted)
                throw new ApplicationConflictException("اعتماد التكلفة متاح لطبقات رصيد البداية المرحلة فقط.");
        }
        else if (root.SourceOpeningBaselineId.HasValue)
        {
            sourceBaseline = await dbContext.OpeningStockBaselines.SingleOrDefaultAsync(item => item.Id == root.SourceOpeningBaselineId.Value, cancellationToken)
                ?? throw new ApplicationDataIntegrityException("رصيد البداية المرتبط بطبقة التكلفة غير موجود.");
            if (sourceBaseline.Status != OpeningBaselineStatus.Activated || sourceBaseline.StockIdentityId != root.StockIdentityId)
                throw new ApplicationConflictException("اعتماد التكلفة متاح لأرصدة البداية المستوردة والمفعلة فقط.");
        }
        else throw new ApplicationDataIntegrityException("طبقة التكلفة لا تحتوي على مصدر رصيد بداية صالح.");

        var family = new List<InventoryCostLayer> { root };
        var knownIds = new HashSet<Guid> { root.Id };
        while (true)
        {
            var parentIds = family.Select(x => x.Id).ToArray();
            var children = await dbContext.InventoryCostLayers.Where(x => x.ParentCostLayerId.HasValue && parentIds.Contains(x.ParentCostLayerId.Value))
                .Where(x => !knownIds.Contains(x.Id)).ToListAsync(cancellationToken);
            if (children.Count == 0) break;
            family.AddRange(children);
            foreach (var child in children) knownIds.Add(child.Id);
        }
        var affectedIdentityIds = family.Select(x => x.StockIdentityId).Distinct().Order().ToArray();
        if (affectedIdentityIds.Length > 1)
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_identities WHERE id = ANY({affectedIdentityIds}) ORDER BY id FOR UPDATE", cancellationToken);
        foreach (var layer in family.Where(x => x.Id != root.Id)) await dbContext.Entry(layer).ReloadAsync(cancellationToken);
        var units = await dbContext.StockIdentities.AsNoTracking().Where(x => affectedIdentityIds.Contains(x.Id))
            .Select(x => new { x.Id, x.UnitDefinitionId }).ToDictionaryAsync(x => x.Id, x => x.UnitDefinitionId, cancellationToken);
        var unitIds = family.Select(x => units[x.StockIdentityId]).Distinct().ToArray();
        if (unitIds.Length != 1) throw new ApplicationBlockedException("تعذر اعتماد طبقات منقولة بوحدات مختلفة قبل إثبات تحويل وحداتها.", ["COST-UNIT-REVIEW"]);

        var rootQuantity = ReadExact(root.OriginalQuantityNumerator, root.OriginalQuantityDenominator, null);
        if (rootQuantity.Numerator <= 0) throw new ApplicationDataIntegrityException("كمية طبقة رصيد البداية غير صالحة.");
        var unitCost = InventoryCostMath.DivideToUnitCostScale12(amount, rootQuantity);
        foreach (var layer in family)
        {
            var originalQuantity = ReadExact(layer.OriginalQuantityNumerator, layer.OriginalQuantityDenominator, null);
            var remainingQuantity = ReadExact(layer.RemainingQuantityNumerator, layer.RemainingQuantityDenominator, null);
            var originalValue = InventoryCostMath.RoundCostProduct(unitCost, originalQuantity);
            var remainingValue = remainingQuantity.IsZero ? 0m : InventoryCostMath.RoundCostProduct(unitCost, remainingQuantity);
            remainingValue = Math.Min(originalValue, remainingValue);
            layer.Status = amount == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified;
            layer.Currency = "EGP";
            layer.SourceAmount = originalValue;
            layer.OriginalValue = originalValue;
            layer.RemainingValue = remainingValue;
            layer.UnitCostScale12 = unitCost;
        }
        var costEvent = new InventoryCostMovement
        {
            Id = Guid.NewGuid(), StockMovementId = sourceMovement?.Id, SourceOpeningBaselineId = sourceBaseline?.Id, StockIdentityId = root.StockIdentityId, CostLayerId = root.Id,
            ActorUserId = currentUser.UserId, Kind = InventoryCostMovementKind.OpeningCostApproval,
            Status = amount == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified,
            QuantityNumerator = root.OriginalQuantityNumerator, QuantityDenominator = root.OriginalQuantityDenominator,
            Amount = amount, IdempotencyKey = request.IdempotencyKey.Trim(), Reason = request.Reason.Trim(),
            SourceEvidenceReference = request.SourceEvidenceReference.Trim(), EffectiveAtUtc = clock.UtcNow, CreatedAtUtc = clock.UtcNow
        };
        dbContext.InventoryCostMovements.Add(costEvent);
        foreach (var childLayer in family.Where(item => item.Id != root.Id))
        {
            dbContext.InventoryCostMovements.Add(new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = childLayer.SourceStockMovementId,
                SourceOpeningBaselineId = childLayer.SourceOpeningBaselineId,
                StockIdentityId = childLayer.StockIdentityId, CostLayerId = childLayer.Id,
                OriginalCostMovementId = costEvent.Id, ActorUserId = currentUser.UserId,
                Kind = InventoryCostMovementKind.OpeningCostApproval, Status = costEvent.Status,
                QuantityNumerator = childLayer.OriginalQuantityNumerator, QuantityDenominator = childLayer.OriginalQuantityDenominator,
                Amount = childLayer.OriginalValue,
                IdempotencyKey = $"cost:opening-cost-approval:{costLayerId:N}:{childLayer.Id:N}",
                Reason = request.Reason.Trim(), SourceEvidenceReference = request.SourceEvidenceReference.Trim(),
                EffectiveAtUtc = costEvent.EffectiveAtUtc, CreatedAtUtc = costEvent.CreatedAtUtc
            });
        }
        auditService.Record(new AuditEventData("INVENTORY_OPENING_COST_APPROVED", "inventory", "opening_cost_approve", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: "inventory_cost_layer", ResourceId: root.Id.ToString(), Reason: request.Reason.Trim(),
            SourceReference: request.SourceEvidenceReference.Trim(), Before: Evidence(("status", InventoryCostStatus.Unknown.ToString())),
            After: Evidence(("status", costEvent.Status.ToString()), ("approvedAmount", amount), ("affectedLayers", family.Count))));
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new InventoryCostReviewResult(root.Id, costEvent.Status.ToString(), "تم اعتماد تكلفة رصيد البداية بدون تغيير كمية المخزون.", amount.ToString("0.0000", CultureInfo.InvariantCulture));
    }

    public async Task<BulkInventoryCostReviewResult> ApproveOpeningCostsAsync(BulkApproveOpeningCostRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.cost.review");
        if (request.Items.Count is < 1 or > 100 || request.Items.Select(x => x.CostLayerId).Distinct().Count() != request.Items.Count)
            throw Validation("items", "اختار من 1 إلى 100 رصيد مختلف للمراجعة الجماعية.");
        var results = new List<InventoryCostReviewResult>(request.Items.Count);
        foreach (var item in request.Items)
        {
            try { results.Add(await ApproveOpeningCostAsync(item.CostLayerId, item.Approval, cancellationToken)); }
            catch (Exception ex) when (ex is ApplicationValidationException or ApplicationConflictException or ApplicationBlockedException or ApplicationNotFoundException)
            {
                results.Add(new InventoryCostReviewResult(item.CostLayerId, "NeedsReview", ex.Message, null));
            }
        }
        var approved = results.Count(x => x.Status is nameof(InventoryCostStatus.Verified) or nameof(InventoryCostStatus.VerifiedZero));
        return new BulkInventoryCostReviewResult(results, approved, results.Count - approved);
    }

    public async Task<OpeningCostImportPreview> PreviewOpeningCostImportAsync(IReadOnlyList<OpeningCostImportInput> rows, CancellationToken cancellationToken = default)
    {
        Require("inventory.cost.review");
        if (rows.Count is < 1 or > 1000) throw Validation("file", "ملف التكلفة لازم يحتوي من سطر إلى 1000 رصيد.");
        var ids = rows.Select(row => Guid.TryParse(row.CostLayerIdText, out var id) ? (Guid?)id : null).Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        var layerLookup = await (from layer in dbContext.InventoryCostLayers.AsNoTracking()
                                 join identity in dbContext.StockIdentities.AsNoTracking() on layer.StockIdentityId equals identity.Id
                                 join product in dbContext.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                                 where ids.Contains(layer.Id)
                                 select new { layer.Id, layer.Status, layer.ParentCostLayerId, ProductName = product.NameAr, Token = EF.Property<uint>(layer, "xmin") })
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        var keys = rows.Select(row => row.IdempotencyKey.Trim()).Where(key => key.Length > 0).Distinct().ToArray();
        var usedKeys = await dbContext.InventoryCostMovements.AsNoTracking().Where(movement => keys.Contains(movement.IdempotencyKey))
            .Select(movement => movement.IdempotencyKey).ToHashSetAsync(cancellationToken);
        var duplicateIds = rows.Where(row => Guid.TryParse(row.CostLayerIdText, out _)).GroupBy(row => row.CostLayerIdText.Trim(), StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var duplicateKeys = rows.Where(row => !string.IsNullOrWhiteSpace(row.IdempotencyKey)).GroupBy(row => row.IdempotencyKey.Trim(), StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var previewRows = new List<OpeningCostImportRow>(rows.Count);
        foreach (var row in rows)
        {
            var errors = new List<string>();
            if (row.RowNumber < 2) errors.Add("رقم السطر في الملف غير صالح.");
            Guid? layerId = Guid.TryParse(row.CostLayerIdText, out var parsedId) ? parsedId : null;
            if (!layerId.HasValue) errors.Add("معرّف طبقة التكلفة غير صالح.");
            if (layerId.HasValue && !layerLookup.TryGetValue(layerId.Value, out _)) errors.Add("رصيد التكلفة غير موجود.");
            if (layerId.HasValue && layerLookup.TryGetValue(layerId.Value, out var layer))
            {
                if (layer.ParentCostLayerId.HasValue || layer.Status != InventoryCostStatus.Unknown) errors.Add("الرصيد ليس طبقة افتتاحية مجهولة جاهزة للمراجعة.");
                if (!uint.TryParse(row.ConcurrencyTokenText, NumberStyles.None, CultureInfo.InvariantCulture, out var token) || token == 0 || token != layer.Token) errors.Add("بيانات الرصيد تغيرت، حدّث الملف قبل الاعتماد.");
            }
            if (layerId.HasValue && duplicateIds.Contains(row.CostLayerIdText.Trim())) errors.Add("معرّف الرصيد مكرر داخل الملف.");
            if (!decimal.TryParse(row.AcquisitionAmountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
                || amount < 0 || decimal.Round(amount, 4, MidpointRounding.AwayFromZero) != amount) errors.Add("التكلفة غير صالحة، استخدم حتى أربع خانات عشرية.");
            if (string.IsNullOrWhiteSpace(row.Reason)) errors.Add("سبب الاعتماد مطلوب.");
            else if (row.Reason.Trim().Length > 500) errors.Add("سبب الاعتماد لا يزيد عن 500 حرف.");
            if (string.IsNullOrWhiteSpace(row.SourceEvidenceReference)) errors.Add("مرجع مستند التكلفة مطلوب.");
            else if (row.SourceEvidenceReference.Trim().Length > 200) errors.Add("مرجع المستند لا يزيد عن 200 حرف.");
            if (string.IsNullOrWhiteSpace(row.IdempotencyKey)) errors.Add("مفتاح العملية مطلوب.");
            else if (row.IdempotencyKey.Trim().Length > 500) errors.Add("مفتاح العملية لا يزيد عن 500 حرف.");
            else if (usedKeys.Contains(row.IdempotencyKey.Trim())) errors.Add("مفتاح العملية مستخدم من قبل.");
            if (duplicateKeys.Contains(row.IdempotencyKey.Trim())) errors.Add("مفتاح العملية مكرر داخل الملف.");
            uint? concurrency = uint.TryParse(row.ConcurrencyTokenText, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedToken) ? parsedToken : null;
            previewRows.Add(new OpeningCostImportRow(row.RowNumber, layerId, layerId.HasValue && layerLookup.TryGetValue(layerId.Value, out var found) ? found.ProductName : null,
                row.AcquisitionAmountText.Trim(), row.Reason.Trim(), row.SourceEvidenceReference.Trim(), row.IdempotencyKey.Trim(), concurrency, errors.Count == 0, errors));
        }
        return new OpeningCostImportPreview(previewRows, previewRows.Count(row => row.IsValid), previewRows.Count(row => !row.IsValid));
    }

    public async Task<HistoricalCostCorrectionResponse> CorrectHistoricalCostAsync(Guid saleCostMovementId, CorrectHistoricalCostRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.cost.review");
        if (!decimal.TryParse(request.CostAmountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            || amount < 0m || decimal.Round(amount, 4, MidpointRounding.AwayFromZero) != amount)
            throw Validation("costAmountText", "اكتب تكلفة مؤكدة حتى أربع خانات عشرية؛ الصفر يحتاج تأكيدًا واضحًا.");
        if (string.IsNullOrWhiteSpace(request.Reason) || string.IsNullOrWhiteSpace(request.SourceEvidenceReference) || string.IsNullOrWhiteSpace(request.IdempotencyKey))
            throw Validation("correction", "سبب التصحيح ومرجع المستند ومفتاح العملية مطلوبين.");

        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var key = request.IdempotencyKey.Trim();
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var prior = await dbContext.InventoryCostMovements.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (prior is not null)
        {
            if (prior.Kind != InventoryCostMovementKind.HistoricalCostCorrection || prior.OriginalCostMovementId != saleCostMovementId || prior.Amount != amount
                || prior.Reason != request.Reason.Trim() || prior.SourceEvidenceReference != request.SourceEvidenceReference.Trim())
                throw new ApplicationConflictException("مفتاح العملية مستخدم لتصحيح تكلفة مختلف.");
            await transaction.CommitAsync(cancellationToken);
            return new HistoricalCostCorrectionResponse(prior.Id, saleCostMovementId, amount.ToString("0.0000", CultureInfo.InvariantCulture), prior.Status.ToString(), true);
        }

        var original = await dbContext.InventoryCostMovements.SingleOrDefaultAsync(x => x.Id == saleCostMovementId, cancellationToken)
            ?? throw new ApplicationNotFoundException("حركة تكلفة البيع غير موجودة.");
        if (original.Kind != InventoryCostMovementKind.SaleIssue || original.Amount.HasValue || original.Status != InventoryCostStatus.Unknown)
            throw new ApplicationConflictException("التصحيح التاريخي متاح لتكلفة بيع مجهولة لم يسبق تصحيحها فقط.");
        if (await dbContext.InventoryCostMovements.AnyAsync(x => x.Kind == InventoryCostMovementKind.HistoricalCostCorrection && x.OriginalCostMovementId == original.Id, cancellationToken))
            throw new ApplicationConflictException("تم تسجيل تصحيح تكلفة لهذه الحركة من قبل.");
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_identities WHERE id = {original.StockIdentityId} FOR UPDATE", cancellationToken);
        var now = clock.UtcNow;
        var correction = new InventoryCostMovement
        {
            Id = Guid.NewGuid(), StockMovementId = original.StockMovementId, StockIdentityId = original.StockIdentityId,
            CostLayerId = original.CostLayerId, OriginalCostMovementId = original.Id, ActorUserId = currentUser.UserId,
            Kind = InventoryCostMovementKind.HistoricalCostCorrection,
            Status = amount == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified,
            QuantityNumerator = original.QuantityNumerator, QuantityDenominator = original.QuantityDenominator,
            Amount = amount, IdempotencyKey = key, Reason = request.Reason.Trim(),
            SourceEvidenceReference = request.SourceEvidenceReference.Trim(), EffectiveAtUtc = now, CreatedAtUtc = now
        };
        dbContext.InventoryCostMovements.Add(correction);
        auditService.Record(new AuditEventData("INVENTORY_HISTORICAL_COST_CORRECTED", "inventory", "historical_cost_correct", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: "inventory_cost_movement", ResourceId: original.Id.ToString(),
            Reason: request.Reason.Trim(), SourceReference: request.SourceEvidenceReference.Trim(),
            Before: Evidence(("costStatus", InventoryCostStatus.Unknown.ToString()), ("costAmount", null)),
            After: Evidence(("costStatus", correction.Status.ToString()), ("costAmount", amount), ("correctionId", correction.Id))));
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new HistoricalCostCorrectionResponse(correction.Id, original.Id, amount.ToString("0.0000", CultureInfo.InvariantCulture), correction.Status.ToString(), false);
    }

    public async Task<PagedResult<StoreLocationResponse>> QueryStoresAsync(QueryStoreLocationsRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stores.view");
        var page = request.ToPageRequest();
        var query = dbContext.StoreLocations.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(item => item.NameAr.Contains(search) || (item.NameEn != null && item.NameEn.Contains(search)) || (item.Code != null && item.Code.Contains(search)));
        }
        if (request.Lifecycle.HasValue) query = query.Where(item => item.Lifecycle == request.Lifecycle.Value);
        var total = await query.CountAsync(cancellationToken);
        var stores = await query.OrderBy(item => item.NameAr).ThenBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.StoreLocations.AsNoTracking().Where(item => stores.Select(store => store.Id).Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new PagedResult<StoreLocationResponse>(stores.Select(item => MapStore(item, tokens[item.Id])).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<StoreLocationResponse> CreateStoreDraftAsync(CreateStoreLocationDraftRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stores.manage");
        var code = Clean(request.Code);
        var name = Clean(request.NameAr);
        if (code is null || name is null) throw Validation("store", "كود واسم المخزن مطلوبان.");
        if (await dbContext.StoreLocations.AnyAsync(item => item.Code == code, cancellationToken)) throw new ApplicationConflictException("كود المخزن مستخدم بالفعل.");
        if (request.LegacySourceSystem is not null || request.LegacySourceTable is not null || request.LegacySourceId is not null)
        {
            if (string.IsNullOrWhiteSpace(request.LegacySourceSystem) || string.IsNullOrWhiteSpace(request.LegacySourceTable) || string.IsNullOrWhiteSpace(request.LegacySourceId))
                throw Validation("legacySource", "هوية المصدر القديم تحتاج النظام والجدول والمعرّف معًا.");
            if (await dbContext.StoreLocations.AnyAsync(item => item.LegacySourceSystem == request.LegacySourceSystem && item.LegacySourceTable == request.LegacySourceTable && item.LegacySourceId == request.LegacySourceId, cancellationToken))
                throw new ApplicationConflictException("هوية المخزن القديمة مستخدمة بالفعل.");
        }
        var now = clock.UtcNow;
        var store = new StoreLocation
        {
            Id = Guid.NewGuid(), Code = code, NameAr = name, NameEn = Clean(request.NameEn), Lifecycle = StoreLocationLifecycle.Draft,
            LegacySourceSystem = Clean(request.LegacySourceSystem), LegacySourceTable = Clean(request.LegacySourceTable), LegacySourceId = Clean(request.LegacySourceId), LegacyActiveRaw = Clean(request.LegacyActiveRaw),
            CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        dbContext.StoreLocations.Add(store);
        auditService.Record(new AuditEventData("INVENTORY_STORE_DRAFT_CREATED", "inventory", "store_draft_create", "SUCCESS", ResourceType: "store_location", ResourceId: store.Id.ToString(), After: Evidence(("code", store.Code), ("nameAr", store.NameAr), ("lifecycle", store.Lifecycle.ToString()), ("legacySourceId", store.LegacySourceId))));
        await SaveAsync(cancellationToken);
        return MapStore(store, GetConcurrencyToken(store));
    }

    public async Task<StoreLocationResponse> ActivateStoreAsync(Guid storeId, uint concurrencyToken, CancellationToken cancellationToken = default)
    {
        Require("inventory.stores.manage");
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await LockPrimaryStoreConfigurationAsync(cancellationToken);
        var store = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.Id == storeId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (GetConcurrencyToken(store) != concurrencyToken) throw new ApplicationConflictException("بيانات المخزن اتغيرت من مستخدم آخر. أعد تحميل الصفحة.");
        if (store.Lifecycle == StoreLocationLifecycle.Active) return MapStore(store, GetConcurrencyToken(store));
        if (store.Lifecycle != StoreLocationLifecycle.Draft) throw new ApplicationConflictException("لا يمكن تفعيل مخزن خارج حالة المسودة.");
        if (store.LegacySourceSystem is not null || store.LegacySourceTable is not null || store.LegacySourceId is not null)
            throw new ApplicationBlockedException("تفعيل مخزن Legacy يحتاج اعتماد نطاق الفروع قبل التشغيل.", ["INV-D09"]);
        store.Lifecycle = StoreLocationLifecycle.Active;
        if (!await dbContext.StoreLocations.AnyAsync(item => item.IsPrimary, cancellationToken)) store.IsPrimary = true;
        store.UpdatedByUserId = currentUser.UserId;
        store.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("INVENTORY_STORE_ACTIVATED", "inventory", "store_activate", "SUCCESS", ResourceType: "store_location", ResourceId: store.Id.ToString(), After: Evidence(("lifecycle", store.Lifecycle.ToString()), ("isPrimary", store.IsPrimary))));
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapStore(store, GetConcurrencyToken(store));
    }

    public async Task<StoreLocationResponse> SetPrimaryStoreAsync(Guid storeId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default)
    {
        Require("inventory.stores.manage");
        if (string.IsNullOrWhiteSpace(reason)) throw Validation("reason", "سبب تعيين المخزن الأساسي مطلوب.");

        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await LockPrimaryStoreConfigurationAsync(cancellationToken);
        var store = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.Id == storeId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (GetConcurrencyToken(store) != concurrencyToken) throw new ApplicationConflictException("بيانات المخزن اتغيرت من مستخدم آخر. أعد تحميل الصفحة.");
        if (store.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("لا يمكن تعيين مخزن غير نشط كمخزن أساسي.", ["STORE-INACTIVE"]);
        if (store.LegacySourceSystem is not null || store.LegacySourceTable is not null || store.LegacySourceId is not null)
            throw new ApplicationBlockedException("لا يمكن تعيين مخزن Legacy كمخزن أساسي قبل اعتماد نطاق المصدر.", ["INV-D09"]);

        var previous = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.IsPrimary, cancellationToken);
        var previousId = previous?.Id;
        if (previous?.Id != store.Id)
        {
            if (previous is not null)
            {
                previous.IsPrimary = false;
                previous.UpdatedByUserId = currentUser.UserId;
                previous.UpdatedAtUtc = clock.UtcNow;
                await SaveAsync(cancellationToken);
            }
            store.IsPrimary = true;
            store.UpdatedByUserId = currentUser.UserId;
            store.UpdatedAtUtc = clock.UtcNow;
        }

        auditService.Record(new AuditEventData("INVENTORY_PRIMARY_STORE_CHANGED", "inventory", "primary_store_change", "SUCCESS", ResourceType: "store_location", ResourceId: store.Id.ToString(), Reason: reason.Trim(), Before: Evidence(("previousStoreId", previousId)), After: Evidence(("storeId", store.Id), ("isPrimary", true))));
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapStore(store, GetConcurrencyToken(store));
    }

    public async Task<PagedResult<StockIdentityResponse>> QueryStockIdentitiesAsync(QueryStockIdentitiesRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stock.view");
        var page = request.ToPageRequest();
        var query = dbContext.StockIdentities.AsNoTracking().Include(item => item.StoreLocation).Include(item => item.Balance).AsQueryable();
        if (request.ProductId.HasValue) query = query.Where(item => item.CatalogProductId == request.ProductId.Value);
        if (request.StoreLocationId.HasValue) query = query.Where(item => item.StoreLocationId == request.StoreLocationId.Value);
        if (request.BatchIdentityStatus.HasValue) query = query.Where(item => item.BatchIdentityStatus == request.BatchIdentityStatus.Value);
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        if (request.ExpiryFilter == "Expired") query = query.Where(item => item.ExpiryDate.HasValue && item.ExpiryDate.Value < today);
        else if (request.ExpiryFilter == "Unresolved") query = query.Where(item => !item.ExpiryDate.HasValue && item.BatchIdentityStatus != BatchIdentityStatus.Absent);
        if (request.ExpiringWithinDays.HasValue)
        {
            if (request.ExpiringWithinDays.Value is not (30 or 60 or 90)) throw Validation("expiringWithinDays", "اختار 30 أو 60 أو 90 يوم.");
            var until = today.AddDays(request.ExpiringWithinDays.Value);
            query = query.Where(item => item.ExpiryDate.HasValue && item.ExpiryDate.Value >= today && item.ExpiryDate.Value <= until);
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(item => item.StoreLocationId).ThenBy(item => item.CatalogProductId).ThenBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.StockIdentities.AsNoTracking().Where(item => items.Select(identity => identity.Id).Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new PagedResult<StockIdentityResponse>(items.Select(item => MapIdentity(item, tokens[item.Id])).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<StockIdentityResponse> CreateStockIdentityAsync(CreateStockIdentityRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.reconcile");
        var product = await productsReader.GetAsync(request.CatalogProductId, cancellationToken);
        var store = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        var unit = await dbContext.UnitDefinitions.AsNoTracking().SingleOrDefaultAsync(item => item.Id == request.UnitDefinitionId, cancellationToken) ?? throw new ApplicationNotFoundException("وحدة المخزون غير موجودة.");
        if (unit.Lifecycle != UnitDefinitionLifecycle.Active) throw Validation("unitDefinitionId", "لا يمكن استخدام وحدة موقوفة في هوية مخزون.");
        var requestedProvenance = Clean(request.Provenance)?.ToUpperInvariant() ?? "MODERN";
        if (requestedProvenance is not ("MODERN" or "LEGACY")) throw Validation("provenance", "مصدر هوية المخزون يجب أن يكون MODERN أو LEGACY.");
        var approvedPackaging = await packagingReader.GetApprovedSnapshotAsync(request.CatalogProductId, cancellationToken);
        if (requestedProvenance == "MODERN" && (approvedPackaging is null || approvedPackaging.Levels.All(level => level.Unit.Id != request.UnitDefinitionId)))
            throw Validation("unitDefinitionId", "وحدة هوية المخزون يجب أن تكون ضمن تعريف العبوة المعتمد للصنف.");
        if (requestedProvenance == "LEGACY" && (string.IsNullOrWhiteSpace(request.LegacySourceSystem) || string.IsNullOrWhiteSpace(request.LegacySourceTable) || string.IsNullOrWhiteSpace(request.LegacySourceId)))
            throw Validation("legacySource", "هوية Legacy تحتاج النظام والجدول ومعرّف المصدر معًا.");
        var sourceIdentityKey = requestedProvenance == "LEGACY"
            ? BuildSourceIdentityKey(request.LegacySourceSystem!, request.LegacySourceTable!, request.LegacySourceId!)
            : null;
        var batchReference = Clean(request.BatchReference);
        if (request.BatchIdentityStatus == BatchIdentityStatus.Verified && batchReference is null) throw Validation("batchReference", "هوية التشغيلة المعتمدة تحتاج رقم تشغيلة.");
        if (request.BatchIdentityStatus != BatchIdentityStatus.Verified && batchReference is not null) throw Validation("batchReference", "لا يمكن حفظ رقم تشغيلة قبل إثبات حالة التشغيلة.");
        if (request.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly && !request.ExpiryDate.HasValue) throw Validation("expiryDate", "حالة الصلاحية فقط تحتاج تاريخ صلاحية مثبتًا.");
        if (request.BatchIdentityStatus == BatchIdentityStatus.Absent && request.ExpiryDate.HasValue) throw Validation("batchIdentityStatus", "عند توفر تاريخ صلاحية بدون رقم تشغيلة اختر حالة الصلاحية فقط.");
        if (request.BatchIdentityStatus == BatchIdentityStatus.Absent && product.IsExpiryTracked) throw Validation("batchIdentityStatus", "الصنف يتعامل بتاريخ الصلاحية؛ اكتب تاريخ الصلاحية بدل حالة بلا صلاحية.");
        // Owner rule: the expiry checkbox decides. For a non-expiry-tracked item,
        // "not supplied" with no expiry/batch is a proven no-expiry position
        // (Absent), not an unverified position that can never be sold. For an
        // expiry-tracked item NotSupplied stays visible for review/counting.
        var batchIdentityStatus = request.BatchIdentityStatus == BatchIdentityStatus.NotSupplied
            && !product.IsExpiryTracked && !request.ExpiryDate.HasValue && batchReference is null
            ? BatchIdentityStatus.Absent
            : request.BatchIdentityStatus;
        var key = BuildIdentityKey(request.CatalogProductId, request.StoreLocationId, request.UnitDefinitionId, request.ExpiryDate, batchIdentityStatus, batchReference);
        if (requestedProvenance == "MODERN" && await dbContext.StockIdentities.AnyAsync(item => item.Provenance == "MODERN" && item.StockIdentityKey == key, cancellationToken))
            throw new ApplicationConflictException("هوية المخزون موجودة بالفعل لنفس المنتج والمخزن والوحدة والأبعاد المثبتة.");
        if (sourceIdentityKey is not null && await dbContext.StockIdentities.AnyAsync(item => item.Provenance == "LEGACY_EVIDENCE" && item.SourceIdentityKey == sourceIdentityKey, cancellationToken))
            throw new ApplicationConflictException("صف المصدر القديم مستخدم بالفعل؛ لا يمكن إنشاء هوية Legacy مكررة.");
        var now = clock.UtcNow;
        var identity = new StockIdentity
        {
            Id = Guid.NewGuid(), CatalogProductId = request.CatalogProductId, StoreLocationId = request.StoreLocationId, UnitDefinitionId = request.UnitDefinitionId,
            ExpiryDate = request.ExpiryDate, BatchIdentityStatus = batchIdentityStatus, BatchReference = batchReference, LegacyCounterId = request.LegacyCounterId,
            StockIdentityKey = key, SourceIdentityKey = sourceIdentityKey, Provenance = requestedProvenance == "LEGACY" ? "LEGACY_EVIDENCE" : "MODERN", LegacySourceSystem = Clean(request.LegacySourceSystem), LegacySourceTable = Clean(request.LegacySourceTable), LegacySourceId = Clean(request.LegacySourceId),
            CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now, StoreLocation = store
        };
        dbContext.StockIdentities.Add(identity);
        auditService.Record(new AuditEventData("INVENTORY_STOCK_IDENTITY_CREATED", "inventory", "stock_identity_create", "SUCCESS", ResourceType: "stock_identity", ResourceId: identity.Id.ToString(), StoreScopeId: null, After: Evidence(("productId", identity.CatalogProductId), ("storeLocationId", identity.StoreLocationId), ("unitDefinitionId", identity.UnitDefinitionId), ("expiryDate", identity.ExpiryDate), ("batchIdentityStatus", identity.BatchIdentityStatus.ToString()), ("legacyCounterId", identity.LegacyCounterId))));
        await SaveAsync(cancellationToken);
        return MapIdentity(identity, GetConcurrencyToken(identity));
    }

    public async Task<StockIdentityResponse> CreatePurchaseReceivingStockIdentityAsync(InventoryPurchaseStockIdentityRequest request, CancellationToken cancellationToken = default)
    {
        Require("purchases.receive");
        var purchase = await dbContext.PurchaseDocuments
            .Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.Id == request.PurchaseDocumentId, cancellationToken)
            ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");

        if (purchase.Status is not (PurchaseDocumentStatus.Approved or PurchaseDocumentStatus.Receiving or PurchaseDocumentStatus.PostingFailed))
            throw new ApplicationConflictException("الفاتورة ليست في حالة تسمح بإنشاء موضع استلام.");

        var line = purchase.Lines.SingleOrDefault(x => x.Id == request.PurchaseLineId)
            ?? throw new ApplicationNotFoundException("سطر الشراء غير موجود في الفاتورة.");

        var store = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.Id == purchase.StoreLocationId, cancellationToken)
            ?? throw new ApplicationNotFoundException("مخزن الاستلام غير موجود.");

        if (store.Lifecycle != StoreLocationLifecycle.Active)
            throw new ApplicationConflictException("مخزن الاستلام غير نشط.");

        var unit = await dbContext.UnitDefinitions.AsNoTracking().SingleOrDefaultAsync(item => item.Id == line.UnitDefinitionId, cancellationToken)
            ?? throw new ApplicationNotFoundException("وحدة المخزون غير موجودة.");

        if (unit.Lifecycle != UnitDefinitionLifecycle.Active)
            throw Validation("unitDefinitionId", "لا يمكن استخدام وحدة موقوفة في هوية مخزون.");

        var product = await dbContext.CatalogProducts.AsNoTracking()
            .Where(item => item.Id == line.CatalogProductId)
            .Select(item => new { item.Id, item.IsExpiryTracked })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationNotFoundException("صنف سطر الشراء غير موجود.");

        var snapshot = await packagingReader.GetApprovedSnapshotAsync(line.CatalogProductId, cancellationToken);
        if (snapshot is null || snapshot.Levels.All(level => level.Unit.Id != line.UnitDefinitionId))
            throw Validation("unitDefinitionId", "وحدة سطر الشراء يجب أن تكون ضمن تعريف العبوة المعتمد للصنف.");

        // The purchase line is the expectation. Receiving may supply the
        // actual expiry/batch only when the line does not already carry
        // them; a different received expiry/batch must first correct the
        // purchase line so stock, cost and returns stay attributable.
        var requestedBatch = Clean(request.BatchReference);
        var lineBatch = Clean(line.BatchReference);
        if (request.ExpiryDate.HasValue && line.ExpiryDate.HasValue && request.ExpiryDate.Value != line.ExpiryDate.Value)
            throw new ApplicationConflictException("تاريخ الصلاحية المستلم لا يطابق تاريخ صلاحية سطر الشراء؛ صحح سطر الشراء أولًا.");
        if (requestedBatch is not null && lineBatch is not null && !string.Equals(requestedBatch, lineBatch, StringComparison.Ordinal))
            throw new ApplicationConflictException("رقم التشغيلة المستلم لا يطابق تشغيلة سطر الشراء؛ صحح سطر الشراء أولًا.");

        var expiryDate = line.ExpiryDate ?? request.ExpiryDate;
        var batchReference = lineBatch ?? requestedBatch;
        if (!InventoryStockIdentityClassifier.TryClassify(product.IsExpiryTracked, expiryDate, batchReference, out var batchStatus))
            throw Validation("expiryDate", "الصنف ده بيتعامل بتاريخ صلاحية؛ أدخل تاريخ الصلاحية على سطر الشراء أو عند الاستلام قبل إنشاء موضع المخزون.");
        if (expiryDate.HasValue && expiryDate.Value < pharmacyCalendar.GetBusinessDate(clock.UtcNow))
            throw Validation("expiryDate", "لا يمكن استلام صنف منتهي الصلاحية في المخزون المتاح.");

        var key = BuildIdentityKey(line.CatalogProductId, purchase.StoreLocationId, line.UnitDefinitionId, expiryDate, batchStatus, batchReference);

        // Inside the atomic purchase-save transaction, serialize identity
        // creation per identity key so two concurrent saves of the same
        // product/expiry reuse one identity instead of one failing on the
        // unique index and rolling its whole invoice back.
        if (dbContext.Database.CurrentTransaction is not null)
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({$"pharmacore:stock-identity:{key}"}, 0))", cancellationToken);

        var existing = await dbContext.StockIdentities
            .Include(item => item.Balance)
            .SingleOrDefaultAsync(item => item.Provenance == "MODERN" && item.StockIdentityKey == key, cancellationToken);

        if (existing is not null)
        {
            existing.StoreLocation = store;
            var existingToken = await dbContext.StockIdentities.AsNoTracking()
                .Where(x => x.Id == existing.Id)
                .Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") })
                .SingleAsync(cancellationToken);
            return MapIdentity(existing, existingToken.Token);
        }

        var now = clock.UtcNow;
        var identity = new StockIdentity
        {
            Id = Guid.NewGuid(),
            CatalogProductId = line.CatalogProductId,
            StoreLocationId = purchase.StoreLocationId,
            UnitDefinitionId = line.UnitDefinitionId,
            ExpiryDate = expiryDate,
            BatchIdentityStatus = batchStatus,
            BatchReference = batchReference,
            StockIdentityKey = key,
            Provenance = "MODERN",
            CreatedByUserId = currentUser.UserId,
            UpdatedByUserId = currentUser.UserId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            StoreLocation = store
        };

        dbContext.StockIdentities.Add(identity);
        auditService.Record(new AuditEventData("PURCHASE_STOCK_IDENTITY_CREATED", "inventory", "purchase_stock_identity_create", "SUCCESS", ResourceType: "stock_identity", ResourceId: identity.Id.ToString(), StoreScopeId: null, After: Evidence(("productId", identity.CatalogProductId), ("storeLocationId", identity.StoreLocationId), ("unitDefinitionId", identity.UnitDefinitionId), ("expiryDate", identity.ExpiryDate), ("batchReference", batchReference), ("batchIdentityStatus", batchStatus.ToString()), ("isExpiryTracked", product.IsExpiryTracked), ("purchaseId", purchase.Id), ("purchaseLineId", line.Id))));
        await SaveAsync(cancellationToken);
        return MapIdentity(identity, GetConcurrencyToken(identity));
    }

    public async Task<IReadOnlyList<StockIdentityResponse>> GetPurchaseEligibleStockIdentitiesAsync(Guid purchaseId, CancellationToken cancellationToken = default)
    {
        Require("purchases.receive");
        var purchase = await dbContext.PurchaseDocuments.AsNoTracking()
            .Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken)
            ?? throw new ApplicationNotFoundException("فاتورة الشراء غير موجودة.");

        var productIds = purchase.Lines.Select(l => l.CatalogProductId).Distinct().ToList();
        var unitIds = purchase.Lines.Select(l => l.UnitDefinitionId).Distinct().ToList();
        var expiryTracked = await dbContext.CatalogProducts.AsNoTracking()
            .Where(item => productIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.IsExpiryTracked, cancellationToken);

        var candidates = await dbContext.StockIdentities.AsNoTracking()
            .Include(item => item.StoreLocation)
            .Include(item => item.Balance)
            .Where(x => x.StoreLocationId == purchase.StoreLocationId &&
                        productIds.Contains(x.CatalogProductId) &&
                        unitIds.Contains(x.UnitDefinitionId) &&
                        x.Provenance == "MODERN")
            .OrderBy(x => x.CatalogProductId)
            .ThenBy(x => x.ExpiryDate)
            .ToListAsync(cancellationToken);

        // Eligible means the identity matches at least one purchase line on
        // product, store, unit and — when the line carries them — expiry and
        // batch, with a proven batch/expiry classification. A line without
        // expiry/batch may receive into any proven position of that product
        // and unit (the actual expiry is then on the identity itself).
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var items = candidates.Where(identity => purchase.Lines.Any(line =>
            line.CatalogProductId == identity.CatalogProductId
            && line.UnitDefinitionId == identity.UnitDefinitionId
            && (!line.ExpiryDate.HasValue || identity.ExpiryDate == line.ExpiryDate)
            && (Clean(line.BatchReference) is null || string.Equals(Clean(identity.BatchReference), Clean(line.BatchReference), StringComparison.Ordinal))
            && InventoryFefoAllocator.IsSellable(
                new InventoryFefoAllocator.Candidate(identity.Id, identity.ExpiryDate, identity.BatchIdentityStatus, identity.BatchReference, ExactRational.FromDecimal(1m)),
                expiryTracked.GetValueOrDefault(identity.CatalogProductId, true), today))).ToList();

        var tokens = await dbContext.StockIdentities.AsNoTracking()
            .Where(item => items.Select(identity => identity.Id).Contains(item.Id))
            .Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") })
            .ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);

        return items.Select(item => MapIdentity(item, tokens[item.Id])).ToList();
    }

    public async Task<PagedResult<OpeningBaselineResponse>> QueryOpeningBaselinesAsync(QueryOpeningBaselinesRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.reconcile");
        var page = request.ToPageRequest();
        var query = dbContext.OpeningStockBaselines.AsNoTracking().AsQueryable();
        if (request.StockIdentityId.HasValue) query = query.Where(item => item.StockIdentityId == request.StockIdentityId.Value);
        if (request.Status.HasValue) query = query.Where(item => item.Status == request.Status.Value);
        if (request.ReconciliationStatus.HasValue) query = query.Where(item => item.ReconciliationStatus == request.ReconciliationStatus.Value);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.CreatedAtUtc).ThenByDescending(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var tokens = await dbContext.OpeningStockBaselines.AsNoTracking().Where(item => items.Select(baseline => baseline.Id).Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new PagedResult<OpeningBaselineResponse>(items.Select(item => MapBaseline(item, tokens[item.Id])).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<OpeningBaselineResponse> CreateOpeningBaselineAsync(CreateOpeningBaselineRequest request, CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { return await CreateOpeningBaselineCoreAsync(request, cancellationToken); }
            catch (IndexOutOfRangeException) when (attempt < 2)
            {
                DiscardPendingInsertState();
                await Task.Delay(15 * (attempt + 1), cancellationToken);
            }
        }
    }

    private async Task<OpeningBaselineResponse> CreateOpeningBaselineCoreAsync(CreateOpeningBaselineRequest request, CancellationToken cancellationToken)
    {
        Require("inventory.opening.prepare");
        var identity = await dbContext.StockIdentities.AsNoTracking()
            .Where(item => item.Id == request.StockIdentityId)
            .Select(item => new { item.Id, item.UnitDefinitionId })
            .SingleOrDefaultAsync(cancellationToken) ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        var rawQuantityText = Clean(request.RawQuantityText) ?? throw Validation("rawQuantityText", "الكمية مطلوبة كنص عشري.");
        var mappingVersion = Clean(request.MappingVersion) ?? throw Validation("mappingVersion", "إصدار التعيين مطلوب.");
        var idempotencyKey = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح إعادة المحاولة مطلوب.");
        var existingId = await dbContext.OpeningStockBaselines.AsNoTracking().Where(item => item.IdempotencyKey == idempotencyKey).Select(item => (Guid?)item.Id).SingleOrDefaultAsync(cancellationToken);
        if (existingId.HasValue)
        {
            throw new ApplicationConflictException("مفتاح إعادة المحاولة مستخدم بالفعل؛ لا توجد حركة ثانية ولا يتغير الرصيد.");
        }
        if (!ExactRational.TryParseDecimal(rawQuantityText, out var exactQuantity) || exactQuantity.IsNegative) throw Validation("rawQuantityText", "الكمية يجب أن تكون رقمًا عشريًا نصيًا صحيحًا غير سالبة بدون فقد دقة.");
        var quantity = exactQuantity.TryToPostgresDecimal(out var operationalQuantity) ? operationalQuantity : (decimal?)null;
        var unitId = request.UnitDefinitionId;
        if (unitId != identity.UnitDefinitionId) throw Validation("unitDefinitionId", "وحدة الرصيد لا تطابق وحدة هوية المخزون.");
        if (request.SourceType == OpeningSourceType.LegacySnapshot && (string.IsNullOrWhiteSpace(request.SourceSystem) || string.IsNullOrWhiteSpace(request.SourceTable) || string.IsNullOrWhiteSpace(request.SourceRecordId)))
            throw Validation("source", "لقطة Legacy تحتاج النظام والجدول ومعرّف المصدر.");
        var now = clock.UtcNow;
        var baseline = new OpeningStockBaseline
        {
            Id = Guid.NewGuid(), StockIdentityId = identity.Id, UnitDefinitionId = unitId, SourceType = request.SourceType, Status = OpeningBaselineStatus.Draft,
            ReconciliationStatus = ReconciliationStatus.Pending, RawQuantityText = rawQuantityText, NormalizedQuantity = quantity, ExactQuantityNumerator = exactQuantity.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = exactQuantity.Denominator.ToString(CultureInfo.InvariantCulture),
            SourceSystem = Clean(request.SourceSystem), SourceTable = Clean(request.SourceTable), SourceRecordId = Clean(request.SourceRecordId), SourceSnapshotReference = Clean(request.SourceSnapshotReference), SourceSnapshotAtUtc = request.SourceSnapshotAtUtc,
            MappingVersion = mappingVersion, IdempotencyKey = idempotencyKey, DecisionCodes = string.Join(',', OpeningDecisionCodes), Reason = Clean(request.Reason), CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        dbContext.OpeningStockBaselines.Add(baseline);
        auditService.Record(new AuditEventData("INVENTORY_OPENING_BASELINE_DRAFT_CREATED", "inventory", "opening_baseline_create", "SUCCESS", ResourceType: "opening_stock_baseline", ResourceId: baseline.Id.ToString(), Reason: baseline.Reason, SourceReference: baseline.SourceSnapshotReference, After: Evidence(("stockIdentityId", baseline.StockIdentityId), ("rawQuantityText", baseline.RawQuantityText), ("sourceType", baseline.SourceType.ToString()), ("mappingVersion", baseline.MappingVersion), ("status", baseline.Status.ToString()), ("decisionCodes", OpeningDecisionCodes))));
        try
        {
            await SaveAsync(cancellationToken);
        }
        catch (ApplicationConflictException)
        {
            DiscardPendingInsertState();
            throw new ApplicationConflictException("تم حفظ طلب مطابق بالتزامن؛ أعد قراءة رصيد البداية باستخدام مفتاح إعادة المحاولة.");
        }
        return MapBaseline(baseline, GetConcurrencyToken(baseline));
    }

    public async Task<OpeningBaselineResponse> ApproveOpeningBaselineAsync(Guid baselineId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default)
    {
        Require("inventory.opening.approve");
        var baseline = await dbContext.OpeningStockBaselines.SingleOrDefaultAsync(item => item.Id == baselineId, cancellationToken) ?? throw new ApplicationNotFoundException("رصيد البداية غير موجود.");
        if (GetConcurrencyToken(baseline) != concurrencyToken) throw new ApplicationConflictException("رصيد البداية اتغير من مستخدم آخر. أعد تحميله.");
        if (string.IsNullOrWhiteSpace(reason)) throw Validation("reason", "سبب اعتماد رصيد البداية مطلوب.");
        if (baseline.Status == OpeningBaselineStatus.Approved || baseline.Status == OpeningBaselineStatus.Activated) return MapBaseline(baseline, GetConcurrencyToken(baseline));
        if (baseline.Status != OpeningBaselineStatus.Draft) throw new ApplicationConflictException("رصيد البداية ليس في حالة مسودة.");
        if (baseline.SourceType != OpeningSourceType.ManualModern) throw new ApplicationBlockedException("لقطة Legacy محفوظة كدليل ولا يمكن تشغيلها قبل اعتماد mapping وcutover.", ["INV-D03", "INV-D12"]);
        baseline.Status = OpeningBaselineStatus.Approved;
        baseline.ReconciliationStatus = ReconciliationStatus.Matched;
        baseline.DecisionCodes = "APPROVED_MODERN_PACKAGING";
        baseline.ApprovedByUserId = currentUser.UserId;
        baseline.ApprovedAtUtc = clock.UtcNow;
        baseline.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("INVENTORY_OPENING_BASELINE_APPROVED", "inventory", "opening_baseline_approve", "SUCCESS", ResourceType: "opening_stock_baseline", ResourceId: baseline.Id.ToString(), Reason: reason.Trim(), After: Evidence(("status", baseline.Status.ToString()), ("exactNumerator", baseline.ExactQuantityNumerator), ("exactDenominator", baseline.ExactQuantityDenominator))));
        await SaveAsync(cancellationToken);
        return MapBaseline(baseline, GetConcurrencyToken(baseline));
    }

    public async Task<OpeningBaselineResponse> ActivateOpeningBaselineAsync(Guid baselineId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default)
    {
        Require("inventory.opening.approve");
        if (string.IsNullOrWhiteSpace(reason)) throw Validation("reason", "سبب تفعيل رصيد البداية مطلوب.");
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM opening_stock_baselines WHERE id = {baselineId} FOR UPDATE", cancellationToken);
        var baseline = await dbContext.OpeningStockBaselines.SingleOrDefaultAsync(item => item.Id == baselineId, cancellationToken) ?? throw new ApplicationNotFoundException("رصيد البداية غير موجود.");
        if (GetConcurrencyToken(baseline) != concurrencyToken) throw new ApplicationConflictException("رصيد البداية اتغير من مستخدم آخر. أعد تحميله.");
        if (baseline.Status == OpeningBaselineStatus.Activated) return MapBaseline(baseline, GetConcurrencyToken(baseline));
        if (baseline.Status != OpeningBaselineStatus.Approved || baseline.SourceType != OpeningSourceType.ManualModern) throw new ApplicationBlockedException("لا يمكن تفعيل رصيد غير معتمد من المسار التشغيلي الحديث.", ["INV-D03", "INV-D12"]);
        if (!TryReadExact(baseline.ExactQuantityNumerator, baseline.ExactQuantityDenominator, out var exact)) throw new ApplicationDataIntegrityException("رصيد البداية المعتمد لا يملك تمثيلًا rational صحيحًا.");
        var identity = await dbContext.StockIdentities.Include(item => item.StoreLocation).SingleOrDefaultAsync(item => item.Id == baseline.StockIdentityId, cancellationToken) ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        if (identity.Provenance != "MODERN" || identity.StoreLocation.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("هوية المخزون أو المخزن غير جاهزين للتشغيل.", ["INV-D09"]);
        if (await dbContext.StockBalances.AnyAsync(item => item.StockIdentityId == identity.Id, cancellationToken)) throw new ApplicationConflictException("يوجد رصيد معتمد بالفعل لهوية المخزون.");
        var now = clock.UtcNow;
        var balance = new StockBalance { Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = ToOperationalDecimal(exact), ExactQuantityNumerator = exact.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = exact.Denominator.ToString(CultureInfo.InvariantCulture), Status = exact.IsZero ? InventoryStockStatus.EstablishedZero : InventoryStockStatus.Available, EvidenceSource = "APPROVED_OPENING_BASELINE", AsOfUtc = now, UpdatedAtUtc = now };
        dbContext.StockBalances.Add(balance);
        var openingMovement = new StockMovement { Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = identity.CatalogProductId, StoreLocationId = identity.StoreLocationId, UnitDefinitionId = identity.UnitDefinitionId, Quantity = ToOperationalDecimal(exact), ExactQuantityNumerator = exact.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = exact.Denominator.ToString(CultureInfo.InvariantCulture), RequestedQuantityText = baseline.RawQuantityText, MovementType = StockMovementType.Opening, State = StockMovementState.Posted, SourceModule = "Inventory", SourceDocumentId = baseline.Id.ToString(), PostingVersion = 1, IdempotencyKey = $"opening:{baseline.Id:N}", BalanceBeforeExactNumerator = "0", BalanceBeforeExactDenominator = "1", BalanceAfterExactNumerator = exact.Numerator.ToString(CultureInfo.InvariantCulture), BalanceAfterExactDenominator = exact.Denominator.ToString(CultureInfo.InvariantCulture), Reason = reason.Trim(), ActorUserId = currentUser.UserId, EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now, CostStatus = InventoryCostStatus.Unknown };
        var openingLayerId = Guid.NewGuid();
        var openingQuantityNumerator = exact.Numerator.ToString(CultureInfo.InvariantCulture);
        var openingQuantityDenominator = exact.Denominator.ToString(CultureInfo.InvariantCulture);
        dbContext.StockMovements.Add(openingMovement);
        dbContext.InventoryCostLayers.Add(new InventoryCostLayer { Id = openingLayerId, StockIdentityId = identity.Id, SourceStockMovementId = openingMovement.Id, SourceDocumentId = baseline.Id.ToString(), Status = InventoryCostStatus.Unknown, Currency = "EGP", OriginalQuantityNumerator = openingQuantityNumerator, OriginalQuantityDenominator = openingQuantityDenominator, RemainingQuantityNumerator = openingQuantityNumerator, RemainingQuantityDenominator = openingQuantityDenominator, EffectiveAtUtc = now, CreatedAtUtc = now });
        dbContext.InventoryCostMovements.Add(new InventoryCostMovement { Id = Guid.NewGuid(), StockMovementId = openingMovement.Id, StockIdentityId = identity.Id, CostLayerId = openingLayerId, Kind = InventoryCostMovementKind.Opening, Status = InventoryCostStatus.Unknown, QuantityNumerator = openingQuantityNumerator, QuantityDenominator = openingQuantityDenominator, IdempotencyKey = $"cost:opening:{baseline.Id:N}", EffectiveAtUtc = now, CreatedAtUtc = now });
        baseline.Status = OpeningBaselineStatus.Activated;
        baseline.UpdatedAtUtc = now;
        baseline.ReconciliationReference = $"opening:{baseline.Id:N}";
        auditService.Record(new AuditEventData("INVENTORY_OPENING_BASELINE_ACTIVATED", "inventory", "opening_baseline_activate", "SUCCESS", ResourceType: "opening_stock_baseline", ResourceId: baseline.Id.ToString(), Reason: reason.Trim(), After: Evidence(("status", baseline.Status.ToString()), ("stockIdentityId", identity.Id), ("exactNumerator", exact.Numerator.ToString()), ("exactDenominator", exact.Denominator.ToString()))));
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapBaseline(baseline, GetConcurrencyToken(baseline));
    }

    public async Task<PagedResult<StockMovementResponse>> QueryMovementsAsync(QueryStockMovementsRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.history.view");
        var page = request.ToPageRequest();
        var query = dbContext.StockMovements.AsNoTracking();
        if (request.StockIdentityId.HasValue) query = query.Where(item => item.StockIdentityId == request.StockIdentityId.Value);
        if (request.CatalogProductId.HasValue) query = query.Where(item => item.CatalogProductId == request.CatalogProductId.Value);
        if (request.StoreLocationId.HasValue) query = query.Where(item => item.StoreLocationId == request.StoreLocationId.Value);
        if (request.ActorUserId.HasValue) query = query.Where(item => item.ActorUserId == request.ActorUserId.Value);
        if (request.MovementType.HasValue) query = query.Where(item => item.MovementType == request.MovementType.Value);
        if (request.State.HasValue) query = query.Where(item => item.State == request.State.Value);
        if (request.FromUtc.HasValue) query = query.Where(item => item.EffectiveAtUtc >= request.FromUtc.Value);
        if (request.ToUtc.HasValue) query = query.Where(item => item.EffectiveAtUtc < request.ToUtc.Value);
        var search = Clean(request.Search);
        if (search is not null)
        {
            var pattern = $"%{search}%";
            var matchingProducts = dbContext.CatalogProducts.AsNoTracking()
                .Where(product => EF.Functions.ILike(product.NameAr, pattern)
                    || (product.NameEn != null && EF.Functions.ILike(product.NameEn, pattern))
                    || dbContext.ProductIdentifiers.Any(identifier => identifier.CatalogProductId == product.Id
                        && (EF.Functions.ILike(identifier.RawValue, pattern) || EF.Functions.ILike(identifier.NormalizedValue, pattern))))
                .Select(product => product.Id);
            query = query.Where(item => matchingProducts.Contains(item.CatalogProductId)
                || (item.StockIdentity.BatchReference != null && EF.Functions.ILike(item.StockIdentity.BatchReference, pattern))
                || (item.Reason != null && EF.Functions.ILike(item.Reason, pattern))
                || EF.Functions.ILike(item.SourceDocumentId, pattern));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.Include(item => item.StockIdentity).OrderByDescending(item => item.EffectiveAtUtc).ThenByDescending(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var productIds = items.Select(item => item.CatalogProductId).Distinct().ToArray();
        var unitIds = items.Select(item => item.UnitDefinitionId).Distinct().ToArray();
        var actorIds = items.Where(item => item.ActorUserId.HasValue).Select(item => item.ActorUserId!.Value).Distinct().ToArray();
        var productNames = await dbContext.CatalogProducts.AsNoTracking().Where(item => productIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.NameAr, cancellationToken);
        var unitNames = await dbContext.UnitDefinitions.AsNoTracking().Where(item => unitIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.NameAr, cancellationToken);
        var actorNames = await dbContext.UserAccounts.AsNoTracking().Where(item => actorIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.DisplayName, cancellationToken);
        var primaryIdentifiers = await PrimaryIdentifiersAsync(productIds, cancellationToken);
        return new PagedResult<StockMovementResponse>(items.Select(item => MapMovement(item,
            productNames.GetValueOrDefault(item.CatalogProductId),
            unitNames.GetValueOrDefault(item.UnitDefinitionId),
            item.ActorUserId.HasValue ? actorNames.GetValueOrDefault(item.ActorUserId.Value) : null,
            primaryIdentifiers.GetValueOrDefault(item.CatalogProductId))).ToList(), page.Page, page.PageSize, total);
    }

    public Task<StockMovementResponse> PostMovementAsync(PostStockMovementRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stock.adjust");
        if (string.Equals(request.SourceModule?.Trim(), "Purchases", StringComparison.OrdinalIgnoreCase)
            || request.AllowReturnWithoutOriginalMovement)
            throw new ApplicationForbiddenException("مصدر Purchases ومرتجع بدون فاتورة لا يمكن تزويرهما من واجهة حركة المخزون العامة.");
        return PostMovementCoreAsync(request, allowFirstPurchaseReceipt: false, cancellationToken);
    }

    public async Task<StockMovementResponse> PostPurchaseReceiptAsync(InventoryPurchaseReceiptPostingRequest request, CancellationToken cancellationToken = default, bool useExistingTransaction = false)
    {
        Require("inventory.purchase.receive");
        if (!ExactRational.TryParseDecimal(request.QuantityText, out var paid) || paid.IsZero || paid.IsNegative)
            throw Validation("quantityText", "الكمية المدفوعة المستلمة يجب أن تكون موجبة.");
        var bonus = request.BonusQuantityText is null ? ExactRational.Zero : ExactRational.TryParseDecimal(request.BonusQuantityText, out var parsedBonus) && !parsedBonus.IsNegative
            ? parsedBonus : throw Validation("bonusQuantityText", "كمية البونص المستلمة غير صالحة.");
        var total = paid.Add(bonus);
        if (!total.TryToPostgresDecimal(out var totalDecimal)) throw new ApplicationBlockedException("كمية الاستلام بعد إضافة البونص لا يمكن تمثيلها بدقة تشغيلية.", ["INV-D04"]);

        // Never trust the supplied stock identity by id alone: the expected
        // product/store/unit/expiry/batch are re-derived from the persisted
        // purchase document, purchase line and receipt line, and the
        // identity must match them inside the posting transaction.
        var expected = await ResolvePurchaseReceiptExpectationAsync(request, paid, bonus, cancellationToken);
        var costInput = new ReceiptCostInput(paid, bonus, request.BonusQuantityText is not null, request.PurchaseUnitCost);
        return await PostMovementCoreAsync(new PostStockMovementRequest
        {
            StockIdentityId = request.StockIdentityId,
            UnitDefinitionId = request.UnitDefinitionId,
            MovementType = StockMovementType.Receipt,
            QuantityText = ExactRational.FormatDecimal(totalDecimal),
            SourceModule = "Purchases",
            SourceDocumentId = request.PurchaseDocumentId.ToString(),
            SourceLineId = request.ReceiptLineId.ToString(),
            PostingVersion = request.PostingVersion,
            IdempotencyKey = request.IdempotencyKey,
            Reason = request.Reason,
            ExpectedCatalogProductId = expected.CatalogProductId,
            ExpectedStoreLocationId = expected.StoreLocationId,
            ExpectedUnitDefinitionId = expected.UnitDefinitionId,
            ExpectedExpiryDate = expected.ExpiryDate,
            ExpectedExpirySpecified = expected.ExpirySpecified,
            ExpectedBatchReference = expected.BatchReference,
            ExpectedBatchSpecified = expected.BatchSpecified,
            ExpectedBatchIdentityStatus = expected.BatchIdentityStatus
        }, allowFirstPurchaseReceipt: true, cancellationToken, useExistingTransaction: useExistingTransaction, receiptCost: costInput,
            expiryTrackedByProduct: new Dictionary<Guid, bool> { [expected.CatalogProductId] = expected.IsExpiryTracked });
    }

    public async Task<StockMovementResponse> PostPurchaseReturnAsync(InventoryPurchaseReturnPostingRequest request, CancellationToken cancellationToken = default, bool useExistingTransaction = false)
    {
        Require("inventory.purchase.return");
        var expected = await ResolvePurchaseReturnExpectationAsync(request, cancellationToken);
        return await PostMovementCoreAsync(new PostStockMovementRequest
        {
            StockIdentityId = request.StockIdentityId,
            UnitDefinitionId = request.UnitDefinitionId,
            MovementType = StockMovementType.PurchaseReturn,
            QuantityText = request.QuantityText,
            SourceModule = "Purchases",
            SourceDocumentId = request.PurchaseReturnDocumentId.ToString(),
            SourceLineId = request.ReturnLineId.ToString(),
            OriginalSourceLineId = request.OriginalReceiptLineId.ToString(),
            OriginalMovementId = request.OriginalMovementId,
            PostingVersion = request.PostingVersion,
            IdempotencyKey = request.IdempotencyKey,
            Reason = request.Reason,
            ReturnDisposition = ReturnStockDisposition.Available,
            ExpectedCatalogProductId = expected.CatalogProductId,
            ExpectedStoreLocationId = expected.StoreLocationId,
            ExpectedUnitDefinitionId = expected.UnitDefinitionId,
            ExpectedExpiryDate = expected.ExpiryDate,
            ExpectedExpirySpecified = expected.ExpirySpecified,
            ExpectedBatchReference = expected.BatchReference,
            ExpectedBatchSpecified = expected.BatchSpecified,
            ExpectedBatchIdentityStatus = expected.BatchIdentityStatus
        }, allowFirstPurchaseReceipt: false, cancellationToken, useExistingTransaction: useExistingTransaction,
            expiryTrackedByProduct: new Dictionary<Guid, bool> { [expected.CatalogProductId] = expected.IsExpiryTracked });
    }

    public Task<StockMovementResponse> PostSaleAsync(InventorySalePostingRequest request, CancellationToken cancellationToken = default)
        => PostMovementCoreAsync(new PostStockMovementRequest
        {
            StockIdentityId = request.StockIdentityId,
            ExpectedCatalogProductId = request.CatalogProductId,
            ExpectedStoreLocationId = request.StoreLocationId,
            UnitDefinitionId = request.UnitDefinitionId,
            MovementType = StockMovementType.Sale,
            QuantityText = request.QuantityText,
            ExpectedPackagingDefinitionId = request.PackagingDefinitionId,
            ExpectedPackagingVersionNumber = request.PackagingVersionNumber,
            SourceModule = "Sales",
            SourceDocumentId = request.SaleId.ToString(),
            SourceLineId = request.SaleLineId.ToString(),
            PostingVersion = request.PostingVersion,
            IdempotencyKey = request.IdempotencyKey,
            Reason = request.Reason
        }, allowFirstPurchaseReceipt: false, cancellationToken, useExistingTransaction: true);

    public async Task<IReadOnlyList<StockMovementResponse>> PostSalesAsync(IReadOnlyCollection<InventorySalePostingRequest> requests, CancellationToken cancellationToken = default)
    {
        var pending = requests.ToList();
        if (pending.Count == 0) return [];

        // Sales owns the outer transaction. Lock every identity in a stable
        // order before validating or changing any balance so concurrent carts
        // cannot acquire stock rows in opposite orders.
        var identityIds = pending.Select(item => item.StockIdentityId).Distinct().OrderBy(item => item).ToArray();
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_identities WHERE id = ANY({identityIds}) ORDER BY id FOR UPDATE", cancellationToken);
        var identities = await dbContext.StockIdentities.Include(item => item.StoreLocation).Where(item => identityIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var balances = await dbContext.StockBalances.Where(item => identityIds.Contains(item.StockIdentityId)).ToDictionaryAsync(item => item.StockIdentityId, cancellationToken);
        var idempotencyKeys = pending.Select(item => item.IdempotencyKey.Trim()).Distinct().ToArray();
        var existingMovements = await dbContext.StockMovements.Where(item => idempotencyKeys.Contains(item.IdempotencyKey)).ToDictionaryAsync(item => item.IdempotencyKey, cancellationToken);
        var packaging = await packagingReader.GetApprovedSnapshotsAsync(pending.Select(item => item.CatalogProductId).Distinct().ToArray(), cancellationToken);
        var movements = new List<StockMovementResponse>(pending.Count);
        foreach (var request in pending)
        {
            movements.Add(await PostMovementCoreAsync(new PostStockMovementRequest
            {
                StockIdentityId = request.StockIdentityId,
                ExpectedCatalogProductId = request.CatalogProductId,
                ExpectedStoreLocationId = request.StoreLocationId,
                UnitDefinitionId = request.UnitDefinitionId,
                MovementType = StockMovementType.Sale,
                QuantityText = request.QuantityText,
                ExpectedPackagingDefinitionId = request.PackagingDefinitionId,
                ExpectedPackagingVersionNumber = request.PackagingVersionNumber,
                SourceModule = "Sales",
                SourceDocumentId = request.SaleId.ToString(),
                SourceLineId = request.SaleLineId.ToString(),
                PostingVersion = request.PostingVersion,
                IdempotencyKey = request.IdempotencyKey,
                Reason = request.Reason
            }, allowFirstPurchaseReceipt: false, cancellationToken, useExistingTransaction: true, deferSave: true, packagingSnapshots: packaging, lockedIdentities: identities, lockedBalances: balances, existingMovements: existingMovements));
        }
        await SaveAsync(cancellationToken);
        return movements;
    }

    public async Task LockSaleStockIdentitiesAsync(IReadOnlyCollection<Guid> stockIdentityIds, CancellationToken cancellationToken = default)
    {
        if (dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Sale stock identities must be locked inside the owning sales transaction.");
        var orderedIds = stockIdentityIds.Distinct().OrderBy(id => id).ToArray();
        if (orderedIds.Length == 0) return;
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT id FROM stock_identities WHERE id = ANY({orderedIds}) ORDER BY id FOR UPDATE",
            cancellationToken);
        var lockedCount = await dbContext.StockIdentities.CountAsync(identity => orderedIds.Contains(identity.Id), cancellationToken);
        if (lockedCount != orderedIds.Length)
            throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
    }

    public Task<StockMovementResponse> PostSalesReturnAsync(InventorySalesReturnPostingRequest request, CancellationToken cancellationToken = default)
        => PostMovementCoreAsync(new PostStockMovementRequest
        {
            StockIdentityId = request.StockIdentityId,
            UnitDefinitionId = request.UnitDefinitionId,
            MovementType = StockMovementType.SalesReturn,
            QuantityText = request.QuantityText,
            SourceModule = "Sales",
            SourceDocumentId = request.ReturnId.ToString(),
            SourceLineId = request.ReturnLineId.ToString(),
            OriginalSourceLineId = request.OriginalSaleLineId.ToString(),
            OriginalMovementId = request.OriginalMovementId,
            ReturnDisposition = request.ReturnDisposition,
            ExpectedCatalogProductId = request.ExpectedCatalogProductId,
            ExpectedStoreLocationId = request.ExpectedStoreLocationId,
            ExpectedPackagingDefinitionId = request.ExpectedPackagingDefinitionId,
            ExpectedPackagingVersionNumber = request.ExpectedPackagingVersionNumber,
            PostingVersion = request.PostingVersion,
            IdempotencyKey = request.IdempotencyKey,
            Reason = request.Reason
        }, allowFirstPurchaseReceipt: false, cancellationToken, useExistingTransaction: true);

    public async Task<StockMovementResponse> PostSalesReturnWithoutInvoiceAsync(InventorySalesReturnWithoutInvoicePostingRequest request, CancellationToken cancellationToken = default)
    {
        Require("sales.return");
        if (dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("No-invoice return stock must post inside the owning sales transaction.");
        // Serialize position resolution/creation per product+store so two
        // simultaneous no-invoice returns cannot create duplicate positions.
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"no_invoice_return:{request.StoreLocationId}:{request.CatalogProductId}"}, 0))", cancellationToken);
        var product = await dbContext.CatalogProducts.AsNoTracking()
            .Where(item => item.Id == request.CatalogProductId)
            .Select(item => new { item.Id, item.IsExpiryTracked, item.NameAr })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var store = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.Id == request.StoreLocationId, cancellationToken)
            ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (store.Lifecycle != StoreLocationLifecycle.Active)
            throw new ApplicationConflictException("المخزن غير نشط.");
        var batchReference = Clean(request.BatchReference);

        StockIdentity? identity = null;
        if (request.PreferredStockIdentityId.HasValue)
        {
            identity = await dbContext.StockIdentities.Include(item => item.StoreLocation).Include(item => item.Balance)
                .SingleOrDefaultAsync(item => item.Id == request.PreferredStockIdentityId.Value, cancellationToken)
                ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
            if (identity.CatalogProductId != request.CatalogProductId || identity.StoreLocationId != request.StoreLocationId)
                throw new ApplicationConflictException("هوية المخزون المختارة لا تخص هذا الصنف في هذا المخزن.");
            if (request.ExpiryDate.HasValue && identity.ExpiryDate != request.ExpiryDate)
                throw new ApplicationConflictException("تاريخ صلاحية العلبة لا يطابق موضع المخزون المختار.");
            if (batchReference is not null && !string.Equals(Clean(identity.BatchReference), batchReference, StringComparison.Ordinal))
                throw new ApplicationConflictException("رقم تشغيلة العلبة لا يطابق موضع المخزون المختار.");
        }
        else
        {
            var candidates = await dbContext.StockIdentities.Include(item => item.StoreLocation).Include(item => item.Balance)
                .Where(item => item.CatalogProductId == request.CatalogProductId
                    && item.StoreLocationId == request.StoreLocationId
                    && item.Provenance == "MODERN"
                    && item.Balance != null
                    && (item.BatchIdentityStatus == BatchIdentityStatus.Verified
                        || item.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly
                        || item.BatchIdentityStatus == BatchIdentityStatus.Absent))
                .ToListAsync(cancellationToken);
            if (request.ExpiryDate.HasValue)
                candidates = candidates.Where(item => item.ExpiryDate == request.ExpiryDate).ToList();
            if (batchReference is not null)
                candidates = candidates.Where(item => string.Equals(Clean(item.BatchReference), batchReference, StringComparison.Ordinal)).ToList();
            identity = candidates
                .OrderBy(item => item.ExpiryDate.HasValue ? 0 : 1)
                .ThenBy(item => item.ExpiryDate)
                .ThenBy(item => item.BatchIdentityStatus == BatchIdentityStatus.Absent ? 1 : 0)
                .ThenBy(item => item.BatchReference ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(item => item.Id)
                .FirstOrDefault();
        }

        if (identity is null)
        {
            if (!InventoryStockIdentityClassifier.TryClassify(product.IsExpiryTracked, request.ExpiryDate, batchReference, out var batchStatus))
                throw Validation("expiryDate", $"الصنف «{product.NameAr}» بيتعامل بتاريخ صلاحية؛ اكتب تاريخ الصلاحية اللي على العلبة عشان المرتجع يدخل موضع مخزون مثبت.");
            var key = BuildIdentityKey(request.CatalogProductId, request.StoreLocationId, request.UnitDefinitionId, request.ExpiryDate, batchStatus, batchReference);
            identity = await dbContext.StockIdentities.Include(item => item.StoreLocation).Include(item => item.Balance)
                .SingleOrDefaultAsync(item => item.Provenance == "MODERN" && item.StockIdentityKey == key, cancellationToken);
            if (identity is null)
            {
                var now = clock.UtcNow;
                identity = new StockIdentity
                {
                    Id = Guid.NewGuid(), CatalogProductId = request.CatalogProductId, StoreLocationId = request.StoreLocationId,
                    UnitDefinitionId = request.UnitDefinitionId, ExpiryDate = request.ExpiryDate, BatchIdentityStatus = batchStatus,
                    BatchReference = batchReference, StockIdentityKey = key, Provenance = "MODERN",
                    CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId,
                    CreatedAtUtc = now, UpdatedAtUtc = now, StoreLocation = store
                };
                dbContext.StockIdentities.Add(identity);
                auditService.Record(new AuditEventData("INVENTORY_NO_INVOICE_RETURN_POSITION_CREATED", "inventory", "no_invoice_return_position_create", "SUCCESS", ResourceType: "stock_identity", ResourceId: identity.Id.ToString(), After: Evidence(("productId", identity.CatalogProductId), ("storeLocationId", identity.StoreLocationId), ("unitDefinitionId", identity.UnitDefinitionId), ("expiryDate", identity.ExpiryDate), ("batchReference", batchReference), ("batchIdentityStatus", batchStatus.ToString()))));
                await SaveAsync(cancellationToken);
            }
        }

        return await PostMovementCoreAsync(new PostStockMovementRequest
        {
            StockIdentityId = identity.Id,
            UnitDefinitionId = request.UnitDefinitionId,
            MovementType = StockMovementType.SalesReturn,
            QuantityText = request.QuantityText,
            SourceModule = "Sales",
            SourceDocumentId = request.ReturnId.ToString(),
            SourceLineId = request.ReturnLineId.ToString(),
            ReturnDisposition = request.ReturnDisposition,
            ExpectedCatalogProductId = request.CatalogProductId,
            ExpectedStoreLocationId = request.StoreLocationId,
            AllowReturnWithoutOriginalMovement = true,
            PostingVersion = 1,
            IdempotencyKey = request.IdempotencyKey,
            Reason = request.Reason
        }, allowFirstPurchaseReceipt: true, cancellationToken, useExistingTransaction: true,
            expiryTrackedByProduct: new Dictionary<Guid, bool> { [request.CatalogProductId] = product.IsExpiryTracked });
    }

    private async Task<StockMovementResponse> PostMovementCoreAsync(PostStockMovementRequest request, bool allowFirstPurchaseReceipt, CancellationToken cancellationToken, bool useExistingTransaction = false, bool deferSave = false, IReadOnlyDictionary<Guid, ProductPackagingSnapshotResponse?>? packagingSnapshots = null, IReadOnlyDictionary<Guid, StockIdentity>? lockedIdentities = null, IReadOnlyDictionary<Guid, StockBalance>? lockedBalances = null, IReadOnlyDictionary<string, StockMovement>? existingMovements = null, ReceiptCostInput? receiptCost = null, ExactRational? exactIdentityQuantity = null, Guid? movementUnitDefinitionId = null, Guid? stockCountItemId = null, IReadOnlyDictionary<Guid, bool>? expiryTrackedByProduct = null)
    {
        // Typed FEFO/count slices may be repeating rationals in the identity
        // unit (e.g. 1 strip of a 3-strip box); those callers pass the exact
        // quantity directly instead of lossy decimal text.
        ExactRational quantity;
        if (exactIdentityQuantity.HasValue)
        {
            quantity = exactIdentityQuantity.Value;
            if (quantity.IsZero) throw Validation("quantityText", "كمية الحركة يجب أن تكون غير صفرية.");
        }
        else if (!ExactRational.TryParseDecimal(request.QuantityText, out quantity) || quantity.IsZero)
            throw Validation("quantityText", "كمية الحركة يجب أن تكون رقمًا عشريًا نصيًا غير صفري.");
        if (string.IsNullOrWhiteSpace(request.SourceModule) || string.IsNullOrWhiteSpace(request.SourceDocumentId) || string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw Validation("source", "مصدر الحركة ومفتاح إعادة المحاولة مطلوبان.");
        if (request.MovementType == StockMovementType.Opening) throw Validation("movementType", "رصيد البداية يمر من مسار الاعتماد والتفعيل.");
        if (request.MovementType is StockMovementType.TransferIn or StockMovementType.TransferOut) throw Validation("movementType", "التحويل لا يمر من مسار الحركة العامة؛ استخدم مسار التحويل الذري.");
        if (request.MovementType != StockMovementType.Adjustment && quantity.IsNegative) throw Validation("quantityText", "حركة المخزون التشغيلية تستقبل كمية موجبة؛ التعديل فقط يقبل delta موقعة.");
        if (request.MovementType == StockMovementType.Adjustment && quantity.IsNegative
            && request.LossReason is not (InventoryLossReason.ExpiryWriteOff or InventoryLossReason.DamageWriteOff or InventoryLossReason.DestructionWriteOff or InventoryLossReason.ShortageWriteOff or InventoryLossReason.OtherAuthorizedLoss))
            throw Validation("lossReason", "حدد سبب الشطب: صلاحية أو تلف أو إتلاف أو عجز أو سبب معتمد آخر.");
        if ((!quantity.IsNegative || request.MovementType != StockMovementType.Adjustment) && request.LossReason.HasValue)
            throw Validation("lossReason", "سبب الشطب يستخدم فقط مع خصم مخزون مصنف.");
        var returnWithoutOriginal = request.AllowReturnWithoutOriginalMovement
            && request.MovementType == StockMovementType.SalesReturn
            && string.Equals(request.SourceModule?.Trim(), "Sales", StringComparison.OrdinalIgnoreCase);
        if ((request.MovementType is StockMovementType.SalesReturn or StockMovementType.PurchaseReturn)
            && (string.IsNullOrWhiteSpace(request.SourceLineId) || (!request.OriginalMovementId.HasValue && !returnWithoutOriginal)))
            throw Validation("originalMovementId", "المرتجع يحتاج مرجع حركة أصلية موثقة وسطرها.");
        // validated after the transaction acquires the identity lock
        StockMovement? originalReturn = null;
        IDbContextTransaction? transaction = useExistingTransaction ? null : await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
        StockIdentity identity;
        if (lockedIdentities is not null)
            identity = lockedIdentities.TryGetValue(request.StockIdentityId, out var lockedIdentity) ? lockedIdentity : throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        else
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_identities WHERE id = {request.StockIdentityId} FOR UPDATE", cancellationToken);
            identity = await dbContext.StockIdentities.Include(item => item.StoreLocation).SingleOrDefaultAsync(item => item.Id == request.StockIdentityId, cancellationToken) ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        }
        var isExpiryTracked = expiryTrackedByProduct is not null && expiryTrackedByProduct.TryGetValue(identity.CatalogProductId, out var trackedFlag)
            ? trackedFlag
            : await dbContext.CatalogProducts.AsNoTracking().Where(item => item.Id == identity.CatalogProductId).Select(item => item.IsExpiryTracked).SingleOrDefaultAsync(cancellationToken);
        ValidatePostingIdentity(request, identity, isExpiryTracked);
        var converted = await ConvertToIdentityUnitAsync(identity.CatalogProductId, request.UnitDefinitionId, identity.UnitDefinitionId, quantity, cancellationToken, packagingSnapshots);
        if (request.ExpectedPackagingDefinitionId.HasValue && (converted.DefinitionId != request.ExpectedPackagingDefinitionId.Value || converted.VersionNumber != request.ExpectedPackagingVersionNumber))
            throw new ApplicationConflictException("تعريف العبوة المعتمد اتغير قبل ترحيل البيع؛ أعد تحميل بيانات الصنف.");
        var effect = SignedEffect(request.MovementType, converted.Value);
        if ((request.MovementType is StockMovementType.SalesReturn or StockMovementType.PurchaseReturn) && request.OriginalMovementId.HasValue)
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_movements WHERE id = {request.OriginalMovementId.Value} FOR UPDATE", cancellationToken);
            originalReturn = await dbContext.StockMovements.SingleOrDefaultAsync(item => item.Id == request.OriginalMovementId.Value, cancellationToken) ?? throw new ApplicationNotFoundException("الحركة الأصلية للمرتجع غير موجودة.");
            ValidateReturnAttribution(request, originalReturn);
        }

        var existing = existingMovements is not null
            ? existingMovements.GetValueOrDefault(request.IdempotencyKey.Trim())
            : await dbContext.StockMovements.SingleOrDefaultAsync(item => item.IdempotencyKey == request.IdempotencyKey.Trim(), cancellationToken);
        if (existing is not null)
        {
            if (!MatchesMovement(existing, request, converted, identity, movementUnitDefinitionId)) throw new ApplicationConflictException("مفتاح الحركة مستخدم بطلب مختلف.");
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return MapMovement(existing);
        }
        if (request.MovementType is StockMovementType.SalesReturn or StockMovementType.PurchaseReturn)
        {
            if (request.ReturnDisposition is not (ReturnStockDisposition.Available or ReturnStockDisposition.Quarantine or ReturnStockDisposition.Rejected)) throw new ApplicationBlockedException("حالة المرتجع غير معروفة.", ["INV-D11"]);
            if (!string.Equals(request.SourceModule, request.MovementType == StockMovementType.SalesReturn ? "Sales" : "Purchases", StringComparison.OrdinalIgnoreCase))
                throw new ApplicationBlockedException("مصدر المرتجع لا يطابق حدود المستند المسموح بها.", ["INV-D11"]);
            if (identity.Provenance != "MODERN" || identity.BatchIdentityStatus is not (BatchIdentityStatus.Verified or BatchIdentityStatus.Absent or BatchIdentityStatus.ExpiryOnly))
                throw new ApplicationBlockedException("إرجاع الصنف يحتاج هوية حديثة وحالة تشغيلة مثبتة أو غائبة صراحة.", ["INV-D07", "INV-D11"]);
            if (originalReturn is not null)
            {
            var returned = await dbContext.StockMovements.Where(item => item.ReturnOfMovementId == originalReturn.Id && item.State == StockMovementState.Posted).ToListAsync(cancellationToken);
            var returnedQuantity = ExactRational.Zero;
            var returnSign = originalReturn!.MovementType == StockMovementType.Sale ? ExactRational.FromDecimal(1m) : ExactRational.FromDecimal(-1m);
            foreach (var returnedMovement in returned)
            {
                var returnedEffect = ReadExact(returnedMovement.ExactQuantityNumerator, returnedMovement.ExactQuantityDenominator, returnedMovement.Quantity);
                returnedQuantity = returnedQuantity.Add(returnedEffect.Multiply(returnSign));
            }
            var originalMagnitude = ReadExact(originalReturn.ExactQuantityNumerator, originalReturn.ExactQuantityDenominator, originalReturn.Quantity);
            if (originalMagnitude.IsNegative) originalMagnitude = originalMagnitude.Multiply(ExactRational.FromDecimal(-1m));
            var remainingAfterReturn = returnedQuantity.Add(converted.Value).Subtract(originalMagnitude);
            if (remainingAfterReturn.IsNegative is false && !remainingAfterReturn.IsZero)
                throw new ApplicationConflictException("تم استهلاك كمية حركة المستند الأصلي بالكامل في مرتجعات سابقة.");
            }
        }
        StockBalance? balance;
        if (lockedBalances is not null)
            balance = lockedBalances.GetValueOrDefault(identity.Id);
        else
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_balances WHERE stock_identity_id = {identity.Id} FOR UPDATE", cancellationToken);
            balance = await dbContext.StockBalances.SingleOrDefaultAsync(item => item.StockIdentityId == identity.Id, cancellationToken);
        }
        if (balance is null && allowFirstPurchaseReceipt && (request.MovementType == StockMovementType.Receipt || returnWithoutOriginal))
        {
            balance = new StockBalance
            {
                Id = Guid.NewGuid(),
                StockIdentityId = identity.Id,
                Quantity = 0,
                ExactQuantityNumerator = "0",
                ExactQuantityDenominator = "1",
                Status = InventoryStockStatus.EstablishedZero,
                EvidenceSource = returnWithoutOriginal ? "NO_INVOICE_RETURN_ESTABLISHMENT" : "PURCHASE_FIRST_RECEIPT_ESTABLISHMENT",
                AsOfUtc = clock.UtcNow,
                UpdatedAtUtc = clock.UtcNow
            };
            dbContext.StockBalances.Add(balance);
            auditService.Record(new AuditEventData("INVENTORY_PURCHASE_POSITION_ESTABLISHED", "inventory", "purchase_position_establish", "SUCCESS", ResourceType: "stock_balance", ResourceId: balance.Id.ToString(), SourceReference: $"Purchases:{request.SourceDocumentId}:{request.SourceLineId}", After: Evidence(("stockIdentityId", identity.Id), ("exactNumerator", "0"), ("exactDenominator", "1"), ("evidenceSource", balance.EvidenceSource))));
        }
        if (balance is null) throw new ApplicationConflictException("لا يوجد رصيد أساس معتمد لهوية المخزون.");
        var current = ReadExact(balance.ExactQuantityNumerator, balance.ExactQuantityDenominator, balance.Quantity);
        var affectsAvailable = request.MovementType is not (StockMovementType.SalesReturn or StockMovementType.PurchaseReturn) || request.ReturnDisposition == ReturnStockDisposition.Available;
        var next = affectsAvailable ? current.Add(effect) : current;
        if (next.IsNegative) throw new ApplicationConflictException("الرصيد غير كافٍ؛ لا يسمح المخزون السالب.");
        var now = clock.UtcNow;
        var movement = new StockMovement { Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = identity.CatalogProductId, StoreLocationId = identity.StoreLocationId, UnitDefinitionId = movementUnitDefinitionId ?? request.UnitDefinitionId, PackagingDefinitionId = converted.DefinitionId, PackagingVersionNumber = converted.VersionNumber, ConversionOutcome = converted.Outcome, Quantity = ToOperationalDecimal(effect), BalanceBeforeExactNumerator = current.Numerator.ToString(CultureInfo.InvariantCulture), BalanceBeforeExactDenominator = current.Denominator.ToString(CultureInfo.InvariantCulture), BalanceAfterExactNumerator = next.Numerator.ToString(CultureInfo.InvariantCulture), BalanceAfterExactDenominator = next.Denominator.ToString(CultureInfo.InvariantCulture), StockCountItemId = stockCountItemId, ExactQuantityNumerator = effect.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = effect.Denominator.ToString(CultureInfo.InvariantCulture), RequestedQuantityText = request.QuantityText.Trim(), ReturnDisposition = request.MovementType is StockMovementType.SalesReturn or StockMovementType.PurchaseReturn ? request.ReturnDisposition : null, LossReason = request.LossReason, ReturnOfMovementId = originalReturn?.Id, MovementType = request.MovementType, State = StockMovementState.Posted, SourceModule = request.SourceModule!.Trim(), SourceDocumentId = request.SourceDocumentId!.Trim(), SourceLineId = Clean(request.SourceLineId), PostingVersion = request.PostingVersion, IdempotencyKey = request.IdempotencyKey.Trim(), Reason = Clean(request.Reason), CorrelationId = Guid.NewGuid().ToString("N"), ActorUserId = currentUser.UserId, EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now };
        if (request.MovementType == StockMovementType.Receipt && receiptCost is not null)
            await RecordReceiptCostAsync(movement, identity, request.UnitDefinitionId, converted, receiptCost, now, cancellationToken);
        if (request.MovementType == StockMovementType.Sale)
            await RecordCostReleaseAsync(movement, identity.Id, converted.Value, InventoryCostMovementKind.SaleIssue, now, cancellationToken);
        if (request.MovementType == StockMovementType.Adjustment)
        {
            if (effect.IsNegative) await RecordCostReleaseAsync(movement, identity.Id, effect.Multiply(ExactRational.FromDecimal(-1m)), InventoryCostMovementKind.Adjustment, now, cancellationToken);
            else if (!effect.IsZero) RecordUnknownAdjustmentCost(movement, identity.Id, effect, now);
        }
        if (request.MovementType == StockMovementType.PurchaseReturn && originalReturn is not null)
            await RecordPurchaseReturnCostAsync(movement, identity.Id, originalReturn.Id, converted.Value, now, cancellationToken);
        if (request.MovementType == StockMovementType.SalesReturn && originalReturn is not null)
            await RecordSalesReturnCostAsync(movement, identity.Id, originalReturn.Id, converted.Value, request.ReturnDisposition, now, cancellationToken);
        if (returnWithoutOriginal && request.ReturnDisposition == ReturnStockDisposition.Available && !effect.IsZero && !effect.IsNegative)
            // No original cost layer exists to restore; record explicit
            // unknown cost instead of inventing a verified purchase cost.
            RecordUnknownAdjustmentCost(movement, identity.Id, effect, now);
        dbContext.StockMovements.Add(movement);
        if (affectsAvailable)
        {
            balance.ExactQuantityNumerator = next.Numerator.ToString(CultureInfo.InvariantCulture);
            balance.ExactQuantityDenominator = next.Denominator.ToString(CultureInfo.InvariantCulture);
            balance.Quantity = ToOperationalDecimal(next);
            balance.Status = next.IsZero ? InventoryStockStatus.EstablishedZero : InventoryStockStatus.Available;
            balance.EvidenceSource = "POSTED_MOVEMENTS";
            balance.AsOfUtc = now;
            balance.UpdatedAtUtc = now;
        }
        auditService.Record(new AuditEventData("INVENTORY_MOVEMENT_POSTED", "inventory", "movement_post", "SUCCESS", ResourceType: "stock_movement", ResourceId: movement.Id.ToString(), Reason: movement.Reason, SourceReference: $"{movement.SourceModule}:{movement.SourceDocumentId}:{movement.SourceLineId}", Before: Evidence(("exactNumerator", current.Numerator.ToString()), ("exactDenominator", current.Denominator.ToString())), After: Evidence(("exactNumerator", next.Numerator.ToString()), ("exactDenominator", next.Denominator.ToString()), ("movementType", movement.MovementType.ToString()))));
        if (!deferSave) await SaveAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return MapMovement(movement);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            if (transaction is not null) await transaction.DisposeAsync();
        }
    }

    public async Task<StockMovementResponse> ReverseMovementAsync(Guid movementId, ReverseStockMovementRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.stock.adjust");
        if (string.IsNullOrWhiteSpace(request.Reason) || string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw Validation("reason", "سبب ومفتاح عكس الحركة مطلوبان.");
        var transferCandidate = await dbContext.StockMovements.AsNoTracking().SingleOrDefaultAsync(item => item.Id == movementId, cancellationToken) ?? throw new ApplicationNotFoundException("الحركة غير موجودة.");
        if (transferCandidate.MovementType is StockMovementType.TransferIn or StockMovementType.TransferOut)
        {
            if (!transferCandidate.TransferId.HasValue) throw new ApplicationBlockedException("حركة التحويل القديمة لا تملك هوية تحويل مزدوجة؛ لا يمكن عكس ساق واحدة بأمان.", ["INV-D12"]);
            return await ReverseTransferAsync(transferCandidate.TransferId.Value, request, cancellationToken);
        }
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var existingRequest = await dbContext.StockMovements.SingleOrDefaultAsync(item => item.IdempotencyKey == request.IdempotencyKey.Trim(), cancellationToken);
        if (existingRequest is not null)
        {
            if (existingRequest.ReversalOfMovementId != movementId) throw new ApplicationConflictException("مفتاح عكس الحركة مستخدم بطلب مختلف.");
            await transaction.CommitAsync(cancellationToken);
            return MapMovement(existingRequest);
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_movements WHERE id = {movementId} FOR UPDATE", cancellationToken);
        var original = await dbContext.StockMovements.SingleOrDefaultAsync(item => item.Id == movementId, cancellationToken) ?? throw new ApplicationNotFoundException("الحركة غير موجودة.");
        if (original.State != StockMovementState.Posted) throw new ApplicationConflictException("لا يمكن عكس حركة غير مرحلة.");
        if (original.ReversalOfMovementId.HasValue || await dbContext.StockMovements.AnyAsync(item => item.ReversalOfMovementId == movementId, cancellationToken)) throw new ApplicationConflictException("تم عكس الحركة من قبل.");
        if ((original.MovementType is StockMovementType.Sale or StockMovementType.Receipt) && await dbContext.StockMovements.AnyAsync(item => item.ReturnOfMovementId == original.Id && item.State == StockMovementState.Posted && !item.ReversalOfMovementId.HasValue, cancellationToken))
            throw new ApplicationConflictException("لا يمكن عكس حركة أصلية لها مرتجع قائم؛ اعكس المرتجع أولًا للحفاظ على إسناد المرتجع.");
        var identity = await dbContext.StockIdentities.Include(item => item.StoreLocation).SingleOrDefaultAsync(item => item.Id == original.StockIdentityId, cancellationToken) ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        if (identity.Provenance != "MODERN" || identity.StoreLocation.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("لا يمكن عكس حركة لهوية Legacy أو مخزن غير نشط.", ["INV-D03", "INV-D09"]);
        var reverseType = original.MovementType switch
        {
            StockMovementType.Receipt => StockMovementType.PurchaseReturn,
            StockMovementType.PurchaseReturn => StockMovementType.Receipt,
            StockMovementType.Sale => StockMovementType.SalesReturn,
            StockMovementType.SalesReturn => StockMovementType.Sale,
            StockMovementType.TransferIn => StockMovementType.TransferOut,
            StockMovementType.TransferOut => StockMovementType.TransferIn,
            _ => StockMovementType.Adjustment
        };
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_balances WHERE stock_identity_id = {identity.Id} FOR UPDATE", cancellationToken);
        var balance = await dbContext.StockBalances.SingleOrDefaultAsync(item => item.StockIdentityId == identity.Id, cancellationToken) ?? throw new ApplicationConflictException("لا يوجد رصيد معتمد لهوية الحركة.");
        var current = ReadExact(balance.ExactQuantityNumerator, balance.ExactQuantityDenominator, balance.Quantity);
        var originalEffect = ReadExact(original.ExactQuantityNumerator, original.ExactQuantityDenominator, original.Quantity);
        var reversalEffect = originalEffect.Multiply(ExactRational.FromDecimal(-1m));
        var next = current.Add(reversalEffect);
        if (next.IsNegative) throw new ApplicationConflictException("عكس الحركة سينتج رصيدًا سالبًا.");
        var now = clock.UtcNow;
        var reversal = new StockMovement
        {
            Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = identity.CatalogProductId, StoreLocationId = identity.StoreLocationId,
            UnitDefinitionId = original.UnitDefinitionId, PackagingDefinitionId = original.PackagingDefinitionId, PackagingVersionNumber = original.PackagingVersionNumber,
            ConversionOutcome = original.ConversionOutcome, Quantity = ToOperationalDecimal(reversalEffect), ExactQuantityNumerator = reversalEffect.Numerator.ToString(CultureInfo.InvariantCulture),
            ExactQuantityDenominator = reversalEffect.Denominator.ToString(CultureInfo.InvariantCulture), RequestedQuantityText = original.RequestedQuantityText, ReturnDisposition = original.ReturnDisposition, LossReason = original.LossReason, ReturnOfMovementId = original.ReturnOfMovementId, MovementType = reverseType, State = StockMovementState.Posted,
            SourceModule = "inventory", SourceDocumentId = $"REVERSAL:{original.SourceDocumentId}", SourceLineId = original.SourceLineId, PostingVersion = original.PostingVersion + 1,
            IdempotencyKey = request.IdempotencyKey.Trim(), Reason = request.Reason.Trim(), CorrelationId = Guid.NewGuid().ToString("N"), ActorUserId = currentUser.UserId,
            BalanceBeforeExactNumerator = current.Numerator.ToString(CultureInfo.InvariantCulture), BalanceBeforeExactDenominator = current.Denominator.ToString(CultureInfo.InvariantCulture),
            BalanceAfterExactNumerator = next.Numerator.ToString(CultureInfo.InvariantCulture), BalanceAfterExactDenominator = next.Denominator.ToString(CultureInfo.InvariantCulture),
            ReversalOfMovementId = original.Id, EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now
        };
        await RecordReversalCostAsync(reversal, original, now, cancellationToken);
        dbContext.StockMovements.Add(reversal);
        ApplyBalance(balance, next, now);
        auditService.Record(new AuditEventData("INVENTORY_MOVEMENT_REVERSED", "inventory", "movement_reverse", "SUCCESS", ResourceType: "stock_movement", ResourceId: reversal.Id.ToString(), Reason: request.Reason.Trim(), SourceReference: $"{original.SourceModule}:{original.SourceDocumentId}", Before: Evidence(("exactNumerator", current.Numerator.ToString()), ("exactDenominator", current.Denominator.ToString())), After: Evidence(("exactNumerator", next.Numerator.ToString()), ("exactDenominator", next.Denominator.ToString()), ("reversalOfMovementId", original.Id))));
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapMovement(reversal);
    }

    public async Task<StockMovementResponse> PostTransferAsync(PostInventoryTransferRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.transfer.create");
        if (!ExactRational.TryParseDecimal(request.QuantityText, out var quantity) || quantity.IsZero || quantity.IsNegative) throw Validation("quantityText", "كمية التحويل يجب أن تكون موجبة ودقيقة.");
        if (request.DestinationStockIdentityId.HasValue && request.SourceStockIdentityId == request.DestinationStockIdentityId.Value) throw Validation("destinationStockIdentityId", "مخزن التحويل والوجهة يجب أن يكونا مختلفين.");
        if (string.IsNullOrWhiteSpace(request.SourceModule) || string.IsNullOrWhiteSpace(request.SourceDocumentId) || string.IsNullOrWhiteSpace(request.IdempotencyKey)) throw Validation("source", "مصدر التحويل ومفتاح إعادة المحاولة مطلوبان.");

        var transferKey = request.IdempotencyKey.Trim();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            dbContext.ChangeTracker.Clear();
            await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                // 1. Advisory xact lock on transfer idempotency key to cleanly serialize duplicate submissions
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"transfer:{transferKey}"}, 0))", cancellationToken);

                var existing = await dbContext.StockMovements.SingleOrDefaultAsync(item => item.IdempotencyKey == $"{transferKey}:out", cancellationToken);
                if (existing is not null)
                {
                    var pairedExisting = existing.PairedMovementId.HasValue ? await dbContext.StockMovements.SingleOrDefaultAsync(item => item.Id == existing.PairedMovementId.Value, cancellationToken) : null;
                    if (pairedExisting is null || existing.TransferId is null || !MatchesTransfer(existing, pairedExisting, request)) throw new ApplicationConflictException("مفتاح التحويل مستخدم بطلب مختلف أو تحويل غير مكتمل.");
                    await transaction.CommitAsync(cancellationToken);
                    return MapMovement(existing);
                }
                var source = await dbContext.StockIdentities.Include(item => item.StoreLocation).SingleOrDefaultAsync(item => item.Id == request.SourceStockIdentityId, cancellationToken)
                    ?? throw new ApplicationNotFoundException("هوية مصدر التحويل غير موجودة.");
                if (source.Provenance != "MODERN" || source.StoreLocation.Lifecycle != StoreLocationLifecycle.Active)
                    throw new ApplicationBlockedException("مصدر التحويل يجب أن يكون هوية حديثة في مخزن نشط.", ["INV-D09"]);

                StockIdentity? destination = null;
                if (request.DestinationStockIdentityId.HasValue && request.DestinationStockIdentityId.Value != Guid.Empty)
                {
                    destination = await dbContext.StockIdentities.Include(item => item.StoreLocation).SingleOrDefaultAsync(item => item.Id == request.DestinationStockIdentityId.Value, cancellationToken);
                }

                if (destination is null)
                {
                    var targetStoreId = request.DestinationStoreLocationId
                        ?? throw new ApplicationNotFoundException("هوية وجهة التحويل أو مخزن الوجهة غير محدد.");
                    if (source.StoreLocationId == targetStoreId) throw Validation("destinationStoreLocationId", "التحويل يحتاج مخزنين مختلفين.");
                    var destStore = await dbContext.StoreLocations.SingleOrDefaultAsync(item => item.Id == targetStoreId, cancellationToken)
                        ?? throw new ApplicationNotFoundException("مخزن الوجهة غير موجود.");
                    if (destStore.Lifecycle != StoreLocationLifecycle.Active)
                        throw new ApplicationBlockedException("مخزن الوجهة يجب أن يكون نشطًا.", ["INV-D09"]);

                    var key = BuildIdentityKey(source.CatalogProductId, destStore.Id, source.UnitDefinitionId, source.ExpiryDate, source.BatchIdentityStatus, source.BatchReference);

                    // 2. Advisory xact lock on destination key to cleanly serialize concurrent identity/balance creation for this product & destination store
                    await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"dest_identity:{key}"}, 0))", cancellationToken);

                    destination = await dbContext.StockIdentities.Include(item => item.StoreLocation).SingleOrDefaultAsync(item => item.Provenance == "MODERN" && item.StockIdentityKey == key, cancellationToken);
                    if (destination is null)
                    {
                        var nowIdentity = clock.UtcNow;
                        destination = new StockIdentity
                        {
                            Id = Guid.NewGuid(),
                            CatalogProductId = source.CatalogProductId,
                            StoreLocationId = destStore.Id,
                            UnitDefinitionId = source.UnitDefinitionId,
                            ExpiryDate = source.ExpiryDate,
                            BatchIdentityStatus = source.BatchIdentityStatus,
                            BatchReference = source.BatchReference,
                            LegacyCounterId = null,
                            StockIdentityKey = key,
                            SourceIdentityKey = null,
                            Provenance = "MODERN",
                            CreatedByUserId = currentUser.UserId,
                            UpdatedByUserId = currentUser.UserId,
                            CreatedAtUtc = nowIdentity,
                            UpdatedAtUtc = nowIdentity,
                            StoreLocation = destStore
                        };
                        dbContext.StockIdentities.Add(destination);
                        try
                        {
                            await dbContext.SaveChangesAsync(cancellationToken);
                        }
                        catch (DbUpdateException exception) when (FindPostgresException(exception) is { } pg && IsConcurrencyOrUniqueFailure(pg))
                        {
                            dbContext.ChangeTracker.Clear();
                            destination = await dbContext.StockIdentities.Include(item => item.StoreLocation)
                                .SingleOrDefaultAsync(item => item.Provenance == "MODERN" && item.StockIdentityKey == key, cancellationToken);
                            if (destination is null) throw;
                            // Re-fetch source after ChangeTracker.Clear()
                            source = await dbContext.StockIdentities.Include(item => item.StoreLocation).SingleOrDefaultAsync(item => item.Id == request.SourceStockIdentityId, cancellationToken)
                                ?? throw new ApplicationNotFoundException("هوية مصدر التحويل غير موجودة.");
                        }
                    }
                }

                if (source.StoreLocationId == destination.StoreLocationId) throw Validation("destinationStockIdentityId", "التحويل يحتاج مخزنين مختلفين.");
                if (source.CatalogProductId != destination.CatalogProductId || source.UnitDefinitionId != destination.UnitDefinitionId || source.ExpiryDate != destination.ExpiryDate || source.BatchIdentityStatus != destination.BatchIdentityStatus || !string.Equals(source.BatchReference, destination.BatchReference, StringComparison.Ordinal)) throw Validation("destinationStockIdentityId", "التحويل يحتاج أبعاد مخزون متوافقة للصنف والتشغيلة والصلاحية والوحدة.");
                if (destination.Provenance != "MODERN" || destination.StoreLocation.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("وجهة التحويل يجب أن تكون هوية حديثة في مخزن نشط.", ["INV-D09"]);

                var converted = await ConvertToIdentityUnitAsync(source.CatalogProductId, request.UnitDefinitionId, source.UnitDefinitionId, quantity, cancellationToken);
                var orderedIds = new[] { source.Id, destination.Id }.OrderBy(item => item).ToArray();
                foreach (var id in orderedIds) await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_balances WHERE stock_identity_id = {id} FOR UPDATE", cancellationToken);
                var sourceBalance = await dbContext.StockBalances.SingleOrDefaultAsync(item => item.StockIdentityId == source.Id, cancellationToken) ?? throw new ApplicationConflictException("لا يوجد رصيد أساس معتمد للمصدر.");
                if (sourceBalance.Status == InventoryStockStatus.NotEstablished) throw new ApplicationConflictException("رصيد المصدر غير مثبت بعد.");
                var sourceQuantity = ReadExact(sourceBalance.ExactQuantityNumerator, sourceBalance.ExactQuantityDenominator, sourceBalance.Quantity);
                var nextSource = sourceQuantity.Subtract(converted.Value);
                if (nextSource.IsNegative) throw new ApplicationConflictException("الرصيد غير كافٍ للتحويل.");

                var destinationBalance = await dbContext.StockBalances.SingleOrDefaultAsync(item => item.StockIdentityId == destination.Id, cancellationToken);
                var now = clock.UtcNow;
                if (destinationBalance is null)
                {
                    destinationBalance = new StockBalance
                    {
                        Id = Guid.NewGuid(),
                        StockIdentityId = destination.Id,
                        Quantity = 0m,
                        ExactQuantityNumerator = "0",
                        ExactQuantityDenominator = "1",
                        Status = InventoryStockStatus.EstablishedZero,
                        EvidenceSource = "TRANSFER_INBOUND_ESTABLISHED",
                        AsOfUtc = now,
                        UpdatedAtUtc = now
                    };
                    dbContext.StockBalances.Add(destinationBalance);
                    try
                    {
                        await dbContext.SaveChangesAsync(cancellationToken);
                    }
                    catch (DbUpdateException exception) when (FindPostgresException(exception) is { } pg && IsConcurrencyOrUniqueFailure(pg))
                    {
                        dbContext.ChangeTracker.Clear();
                        destinationBalance = await dbContext.StockBalances.SingleOrDefaultAsync(item => item.StockIdentityId == destination.Id, cancellationToken);
                        if (destinationBalance is null) throw;
                        source = await dbContext.StockIdentities.Include(item => item.StoreLocation).SingleOrDefaultAsync(item => item.Id == request.SourceStockIdentityId, cancellationToken)
                            ?? throw new ApplicationNotFoundException("هوية مصدر التحويل غير موجودة.");
                        sourceBalance = await dbContext.StockBalances.SingleOrDefaultAsync(item => item.StockIdentityId == source.Id, cancellationToken)
                            ?? throw new ApplicationConflictException("لا يوجد رصيد أساس معتمد للمصدر.");
                    }
                }
                else if (destinationBalance.Status == InventoryStockStatus.NotEstablished)
                {
                    destinationBalance.Quantity = 0m;
                    destinationBalance.ExactQuantityNumerator = "0";
                    destinationBalance.ExactQuantityDenominator = "1";
                    destinationBalance.Status = InventoryStockStatus.EstablishedZero;
                    destinationBalance.EvidenceSource = "TRANSFER_INBOUND_ESTABLISHED";
                    destinationBalance.AsOfUtc = now;
                    destinationBalance.UpdatedAtUtc = now;
                }

                var destinationQuantity = ReadExact(destinationBalance.ExactQuantityNumerator, destinationBalance.ExactQuantityDenominator, destinationBalance.Quantity);
                var nextDestination = destinationQuantity.Add(converted.Value);

                var transferId = Guid.NewGuid();
                var outbound = NewMovement(source, request.UnitDefinitionId, converted, StockMovementType.TransferOut, converted.Value.Multiply(ExactRational.FromDecimal(-1m)), $"{transferKey}:out", request, currentUser.UserId, now, transferId);
                var inbound = NewMovement(destination, request.UnitDefinitionId, converted, StockMovementType.TransferIn, converted.Value, $"{transferKey}:in", request, currentUser.UserId, now, transferId);
                SetBalanceEvidence(outbound, sourceQuantity, nextSource);
                SetBalanceEvidence(inbound, destinationQuantity, nextDestination);
                await RecordTransferCostAsync(outbound, inbound, source.Id, destination.Id, converted.Value, now, cancellationToken);
                outbound.PairedMovementId = inbound.Id;
                inbound.PairedMovementId = outbound.Id;
                dbContext.StockMovements.AddRange(outbound, inbound);
                ApplyBalance(sourceBalance, nextSource, now);
                ApplyBalance(destinationBalance, nextDestination, now);
                auditService.Record(new AuditEventData("INVENTORY_TRANSFER_POSTED", "inventory", "transfer_post", "SUCCESS", ResourceType: "stock_movement", ResourceId: outbound.Id.ToString(), Reason: Clean(request.Reason), SourceReference: $"{request.SourceModule}:{request.SourceDocumentId}", After: Evidence(("outboundMovementId", outbound.Id), ("inboundMovementId", inbound.Id), ("sourceStockIdentityId", source.Id), ("destinationStockIdentityId", destination.Id), ("quantityNumerator", converted.Value.Numerator.ToString()), ("quantityDenominator", converted.Value.Denominator.ToString()))));
                await SaveAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return MapMovement(outbound);
            }
            catch (Exception exception) when (attempt < 3 && FindPostgresException(exception) is { } pg && (IsConcurrencyOrUniqueFailure(pg) || pg.SqlState is PostgresErrorCodes.DeadlockDetected))
            {
                await transaction.RollbackAsync(cancellationToken);
                await Task.Delay(25 * attempt, cancellationToken);
            }
        }

        throw new ApplicationConflictException("حدث تعارض متزامن أثناء التحويل. يرجى إعادة المحاولة.");
    }

    private async Task<StockMovementResponse> ReverseTransferAsync(Guid transferId, ReverseStockMovementRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var key = request.IdempotencyKey.Trim();
        var existingOut = await dbContext.StockMovements.SingleOrDefaultAsync(item => item.IdempotencyKey == $"{key}:out", cancellationToken);
        var existingIn = await dbContext.StockMovements.SingleOrDefaultAsync(item => item.IdempotencyKey == $"{key}:in", cancellationToken);
        if (existingOut is not null || existingIn is not null)
        {
            var paired = existingOut?.PairedMovementId.HasValue == true ? await dbContext.StockMovements.SingleOrDefaultAsync(item => item.Id == existingOut.PairedMovementId.Value, cancellationToken) : existingIn?.PairedMovementId.HasValue == true ? await dbContext.StockMovements.SingleOrDefaultAsync(item => item.Id == existingIn.PairedMovementId.Value, cancellationToken) : null;
            if (existingOut is null || existingIn is null || paired is null || existingOut.ReversalOfTransferId != transferId || existingIn.ReversalOfTransferId != transferId || existingOut.PairedMovementId != existingIn.Id || existingIn.PairedMovementId != existingOut.Id) throw new ApplicationConflictException("مفتاح عكس التحويل مستخدم بطلب مختلف أو تحويل غير مكتمل.");
            await transaction.CommitAsync(cancellationToken);
            return MapMovement(existingIn);
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_movements WHERE transfer_id = {transferId} ORDER BY id FOR UPDATE", cancellationToken);
        var transferMovements = await dbContext.StockMovements.Where(item => item.TransferId == transferId).OrderBy(item => item.Id).ToListAsync(cancellationToken);
        var originalMovements = transferMovements.Where(item => item.ReversalOfTransferId is null).ToList();
        if (originalMovements.Count != 2 || originalMovements.Any(item => item.MovementType is not (StockMovementType.TransferOut or StockMovementType.TransferIn)) || originalMovements.Any(item => item.ReversalOfMovementId.HasValue))
            throw new ApplicationConflictException("التحويل ليس زوجًا ذريًا مكتملًا قابلًا للعكس.");
        if (transferMovements.Any(item => item.ReversalOfTransferId == transferId)) throw new ApplicationConflictException("تم عكس التحويل من قبل.");
        var outbound = originalMovements.Single(item => item.MovementType == StockMovementType.TransferOut);
        var inbound = originalMovements.Single(item => item.MovementType == StockMovementType.TransferIn);
        if (outbound.PairedMovementId != inbound.Id || inbound.PairedMovementId != outbound.Id) throw new ApplicationDataIntegrityException("التحويل لا يملك ربطًا زوجيًا متسقًا.");
        var identityIds = new[] { outbound.StockIdentityId, inbound.StockIdentityId }.OrderBy(item => item).ToArray();
        foreach (var identityId in identityIds) await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_balances WHERE stock_identity_id = {identityId} FOR UPDATE", cancellationToken);
        var balances = await dbContext.StockBalances.Where(item => identityIds.Contains(item.StockIdentityId)).ToDictionaryAsync(item => item.StockIdentityId, cancellationToken);
        if (balances.Count != 2) throw new ApplicationConflictException("لا توجد أرصدة معتمدة لطرفي التحويل.");
        var sourceBalance = balances[outbound.StockIdentityId];
        var destinationBalance = balances[inbound.StockIdentityId];
        var sourceCurrent = ReadExact(sourceBalance.ExactQuantityNumerator, sourceBalance.ExactQuantityDenominator, sourceBalance.Quantity);
        var destinationCurrent = ReadExact(destinationBalance.ExactQuantityNumerator, destinationBalance.ExactQuantityDenominator, destinationBalance.Quantity);
        var outboundEffect = ReadExact(outbound.ExactQuantityNumerator, outbound.ExactQuantityDenominator, outbound.Quantity);
        var inboundEffect = ReadExact(inbound.ExactQuantityNumerator, inbound.ExactQuantityDenominator, inbound.Quantity);
        var sourceNext = sourceCurrent.Subtract(outboundEffect);
        var destinationNext = destinationCurrent.Subtract(inboundEffect);
        if (sourceNext.IsNegative || destinationNext.IsNegative) throw new ApplicationConflictException("عكس التحويل سينتج رصيدًا سالبًا في أحد الطرفين.");
        var now = clock.UtcNow;
        var reverseTransferId = transferId;
        var reverseOut = CreateTransferReversalMovement(inbound, StockMovementType.TransferOut, inboundEffect.Multiply(ExactRational.FromDecimal(-1m)), $"{key}:out", request, reverseTransferId, outbound.Id, now);
        var reverseIn = CreateTransferReversalMovement(outbound, StockMovementType.TransferIn, outboundEffect.Multiply(ExactRational.FromDecimal(-1m)), $"{key}:in", request, reverseTransferId, inbound.Id, now);
        SetBalanceEvidence(reverseOut, destinationCurrent, destinationNext);
        SetBalanceEvidence(reverseIn, sourceCurrent, sourceNext);
        await RecordTransferCostAsync(reverseOut, reverseIn, inbound.StockIdentityId, outbound.StockIdentityId, inboundEffect, now, cancellationToken);
        reverseOut.ActorUserId = currentUser.UserId;
        reverseIn.ActorUserId = currentUser.UserId;
        reverseOut.PairedMovementId = reverseIn.Id;
        reverseIn.PairedMovementId = reverseOut.Id;
        dbContext.StockMovements.AddRange(reverseOut, reverseIn);
        ApplyBalance(sourceBalance, sourceNext, now);
        ApplyBalance(destinationBalance, destinationNext, now);
        auditService.Record(new AuditEventData("INVENTORY_TRANSFER_REVERSED", "inventory", "transfer_reverse", "SUCCESS", ResourceType: "stock_movement", ResourceId: reverseIn.Id.ToString(), Reason: request.Reason.Trim(), SourceReference: $"transfer:{transferId:N}", Before: Evidence(("sourceNumerator", sourceCurrent.Numerator.ToString()), ("sourceDenominator", sourceCurrent.Denominator.ToString()), ("destinationNumerator", destinationCurrent.Numerator.ToString()), ("destinationDenominator", destinationCurrent.Denominator.ToString())), After: Evidence(("sourceNumerator", sourceNext.Numerator.ToString()), ("sourceDenominator", sourceNext.Denominator.ToString()), ("destinationNumerator", destinationNext.Numerator.ToString()), ("destinationDenominator", destinationNext.Denominator.ToString()), ("transferId", transferId))));
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapMovement(reverseIn);
    }

    public async Task<PagedResult<StockCountSessionResponse>> QueryCountSessionsAsync(QueryStockCountSessionsRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.view");
        var page = request.ToPageRequest();
        var query = dbContext.StockCountSessions.AsNoTracking().AsQueryable();
        if (request.StoreLocationId.HasValue) query = query.Where(item => item.StoreLocationId == request.StoreLocationId.Value);
        if (request.Status.HasValue) query = query.Where(item => item.Status == request.Status.Value);
        if (request.Kind.HasValue) query = query.Where(item => item.Kind == request.Kind.Value);
        var total = await query.CountAsync(cancellationToken);
        var sessions = await query.OrderByDescending(item => item.CreatedAtUtc).ThenByDescending(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var sessionIds = sessions.Select(item => item.Id).ToArray();
        var lineCounts = await dbContext.StockCountLines.AsNoTracking().Where(item => sessionIds.Contains(item.StockCountSessionId)).GroupBy(item => item.StockCountSessionId).Select(group => new { SessionId = group.Key, Count = group.Count() }).ToDictionaryAsync(item => item.SessionId, item => item.Count, cancellationToken);
        var tokens = await dbContext.StockCountSessions.AsNoTracking().Where(item => sessionIds.Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        var linePageSize = new PageRequest(request.LinePage, request.LinePageSize).PageSize;
        var scopeCounts = await dbContext.StockCountScopeProducts.AsNoTracking().Where(item => sessionIds.Contains(item.StockCountSessionId)).GroupBy(item => item.StockCountSessionId).Select(group => new { SessionId = group.Key, Count = group.Count() }).ToDictionaryAsync(item => item.SessionId, item => item.Count, cancellationToken);
        var countedProducts = await dbContext.StockCountItems.AsNoTracking().Where(item => sessionIds.Contains(item.StockCountSessionId) && item.Status == StockCountItemStatus.Posted).Select(item => new { item.StockCountSessionId, item.CatalogProductId }).Distinct().ToListAsync(cancellationToken);
        var countedCounts = countedProducts.GroupBy(item => item.StockCountSessionId).ToDictionary(group => group.Key, group => group.Count());
        var storeIds = sessions.Select(item => item.StoreLocationId).Distinct().ToArray();
        var storeNames = await dbContext.StoreLocations.AsNoTracking().Where(item => storeIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.NameAr, cancellationToken);
        var responses = sessions.Select(item => MapCount(item, [], lineCounts.GetValueOrDefault(item.Id), request.LinePage, linePageSize, tokens[item.Id], scopeCounts.GetValueOrDefault(item.Id), countedCounts.GetValueOrDefault(item.Id), storeNames.GetValueOrDefault(item.StoreLocationId))).ToList();
        return new PagedResult<StockCountSessionResponse>(responses, page.Page, page.PageSize, total);
    }

    public async Task<StockCountSessionResponse> GetCountSessionAsync(Guid sessionId, QueryStockCountLinesRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.view");
        var session = await dbContext.StockCountSessions.AsNoTracking().SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken)
            ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
        var page = request.ToPageRequest();
        var linesQuery = dbContext.StockCountLines.AsNoTracking().Where(item => item.StockCountSessionId == sessionId);
        var totalLines = await linesQuery.CountAsync(cancellationToken);
        var lines = await linesQuery.OrderBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var token = (await dbContext.StockCountSessions.AsNoTracking()
            .Where(item => item.Id == sessionId)
            .Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") })
            .SingleAsync(cancellationToken)).Token;
        var scopeCount = await dbContext.StockCountScopeProducts.AsNoTracking().CountAsync(item => item.StockCountSessionId == sessionId, cancellationToken);
        var countedCount = await dbContext.StockCountItems.AsNoTracking().Where(item => item.StockCountSessionId == sessionId && item.Status == StockCountItemStatus.Posted).Select(item => item.CatalogProductId).Distinct().CountAsync(cancellationToken);
        var storeNameAr = await dbContext.StoreLocations.AsNoTracking().Where(item => item.Id == session.StoreLocationId).Select(item => item.NameAr).SingleOrDefaultAsync(cancellationToken);
        var (uncounted, counted) = await CountSessionProductListsAsync(session, cancellationToken);
        return MapCount(session, lines, totalLines, page.Page, page.PageSize, token, scopeCount, countedCount, storeNameAr, uncounted, counted);
    }

    public async Task<StockCountSessionResponse> CreateCountSessionAsync(CreateStockCountSessionRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.perform");
        var store = await dbContext.StoreLocations.AsNoTracking().SingleOrDefaultAsync(item => item.Id == request.StoreLocationId, cancellationToken) ?? throw new ApplicationNotFoundException("المخزن غير موجود.");
        if (store.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationConflictException("لا يمكن بدء جرد في مخزن غير نشط.");
        var now = clock.UtcNow;
        var session = new StockCountSession { Id = Guid.NewGuid(), StoreLocationId = request.StoreLocationId, Status = StockCountSessionStatus.Draft, Kind = request.Kind, ScopeReference = Clean(request.ScopeReference), ExpectedAsOfUtc = request.ExpectedAsOfUtc, Reason = Clean(request.Reason), CreatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        dbContext.StockCountSessions.Add(session);

        var scopeProductIds = new List<Guid>();
        if (request.Kind == StockCountKind.Full)
        {
            // Full (periodic) count scope is captured when the count starts:
            // every active pharmacy product, plus any product that still has
            // a modern stock position in this store even if retired.
            var activeProductIds = await dbContext.CatalogProducts.AsNoTracking()
                .Where(item => item.Lifecycle == ProductLifecycle.Active)
                .Select(item => item.Id).ToListAsync(cancellationToken);
            var stockedProductIds = await dbContext.StockIdentities.AsNoTracking()
                .Where(item => item.StoreLocationId == request.StoreLocationId && item.Provenance == "MODERN")
                .Select(item => item.CatalogProductId).Distinct().ToListAsync(cancellationToken);
            scopeProductIds = activeProductIds.Union(stockedProductIds).OrderBy(item => item).ToList();
            foreach (var productId in scopeProductIds)
                dbContext.StockCountScopeProducts.Add(new StockCountScopeProduct { Id = Guid.NewGuid(), StockCountSessionId = session.Id, CatalogProductId = productId, CreatedAtUtc = now });
        }

        auditService.Record(new AuditEventData("INVENTORY_COUNT_SESSION_CREATED", "inventory", "count_session_create", "SUCCESS", ResourceType: "stock_count_session", ResourceId: session.Id.ToString(), Reason: session.Reason, After: Evidence(("storeLocationId", session.StoreLocationId), ("status", session.Status.ToString()), ("kind", session.Kind.ToString()), ("scopeProductCount", scopeProductIds.Count), ("scopeReference", session.ScopeReference))));
        await SaveAsync(cancellationToken);
        return MapCount(session, [], 0, 1, 25, GetConcurrencyToken(session), scopeProductIds.Count, 0, store.NameAr);
    }

    public async Task<StockCountSessionResponse> AddCountLineAsync(Guid sessionId, AddStockCountLineRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.count.perform");
        if (!ExactRational.TryParseDecimal(request.CountedQuantityText, out var countedQuantity) || countedQuantity.IsNegative) throw Validation("countedQuantityText", "الكمية المعدودة يجب أن تكون رقمًا عشريًا نصيًا صحيحًا غير سالبة.");
        var session = await dbContext.StockCountSessions.SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken) ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
        if (session.Status is not (StockCountSessionStatus.Draft or StockCountSessionStatus.InProgress)) throw new ApplicationConflictException("لا يمكن تعديل جلسة جرد بعد دخولها مرحلة المراجعة.");
        var identity = await dbContext.StockIdentities.Include(item => item.Balance).SingleOrDefaultAsync(item => item.Id == request.StockIdentityId, cancellationToken) ?? throw new ApplicationNotFoundException("هوية المخزون غير موجودة.");
        if (identity.StoreLocationId != session.StoreLocationId) throw Validation("stockIdentityId", "هوية المخزون لا تتبع مخزن جلسة الجرد.");
        var line = await dbContext.StockCountLines.SingleOrDefaultAsync(item => item.StockCountSessionId == session.Id && item.StockIdentityId == identity.Id, cancellationToken);
        if (line is null)
        {
            var expected = identity.Balance is null ? (ExactRational?)null : ReadExact(identity.Balance.ExactQuantityNumerator, identity.Balance.ExactQuantityDenominator, identity.Balance.Quantity);
            var variance = expected.HasValue ? countedQuantity.Subtract(expected.Value) : (ExactRational?)null;
            line = new StockCountLine { Id = Guid.NewGuid(), StockCountSessionId = session.Id, StockIdentityId = identity.Id, CountedQuantityText = request.CountedQuantityText.Trim(), CountedQuantity = ToOperationalDecimal(countedQuantity), ExactCountedQuantityNumerator = countedQuantity.Numerator.ToString(CultureInfo.InvariantCulture), ExactCountedQuantityDenominator = countedQuantity.Denominator.ToString(CultureInfo.InvariantCulture), ExpectedQuantity = expected.HasValue ? ToOperationalDecimal(expected.Value) : null, ExactExpectedQuantityNumerator = expected?.Numerator.ToString(CultureInfo.InvariantCulture), ExactExpectedQuantityDenominator = expected?.Denominator.ToString(CultureInfo.InvariantCulture), VarianceQuantity = variance.HasValue ? ToOperationalDecimal(variance.Value) : null, ExactVarianceQuantityNumerator = variance?.Numerator.ToString(CultureInfo.InvariantCulture), ExactVarianceQuantityDenominator = variance?.Denominator.ToString(CultureInfo.InvariantCulture), ReviewState = "PENDING_REVIEW", CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow };
            dbContext.StockCountLines.Add(line);
        }
        else
        {
            var expected = identity.Balance is null ? (ExactRational?)null : ReadExact(identity.Balance.ExactQuantityNumerator, identity.Balance.ExactQuantityDenominator, identity.Balance.Quantity);
            var variance = expected.HasValue ? countedQuantity.Subtract(expected.Value) : (ExactRational?)null;
            line.CountedQuantityText = request.CountedQuantityText.Trim(); line.CountedQuantity = ToOperationalDecimal(countedQuantity); line.ExactCountedQuantityNumerator = countedQuantity.Numerator.ToString(CultureInfo.InvariantCulture); line.ExactCountedQuantityDenominator = countedQuantity.Denominator.ToString(CultureInfo.InvariantCulture); line.ExpectedQuantity = expected.HasValue ? ToOperationalDecimal(expected.Value) : null; line.ExactExpectedQuantityNumerator = expected?.Numerator.ToString(CultureInfo.InvariantCulture); line.ExactExpectedQuantityDenominator = expected?.Denominator.ToString(CultureInfo.InvariantCulture); line.VarianceQuantity = variance.HasValue ? ToOperationalDecimal(variance.Value) : null; line.ExactVarianceQuantityNumerator = variance?.Numerator.ToString(CultureInfo.InvariantCulture); line.ExactVarianceQuantityDenominator = variance?.Denominator.ToString(CultureInfo.InvariantCulture); line.UpdatedAtUtc = clock.UtcNow;
        }
        session.Status = StockCountSessionStatus.InProgress; session.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("INVENTORY_COUNT_LINE_RECORDED", "inventory", "count_line_record", "SUCCESS", ResourceType: "stock_count_line", ResourceId: line.Id.ToString(), Reason: session.Reason, After: Evidence(("sessionId", session.Id), ("stockIdentityId", line.StockIdentityId), ("countedQuantityText", line.CountedQuantityText), ("expectedQuantity", line.ExpectedQuantity), ("varianceQuantity", line.VarianceQuantity))));
        await SaveAsync(cancellationToken);
        var linePage = new PageRequest(1, 25);
        var totalLines = await dbContext.StockCountLines.AsNoTracking().CountAsync(item => item.StockCountSessionId == session.Id, cancellationToken);
        var lines = await dbContext.StockCountLines.AsNoTracking().Where(item => item.StockCountSessionId == session.Id).OrderBy(item => item.Id).Take(linePage.PageSize).ToListAsync(cancellationToken);
        return MapCount(session, lines, totalLines, linePage.Page, linePage.PageSize, GetConcurrencyToken(session));
    }

    public async Task<StockCountSessionResponse> ApproveCountSessionAsync(Guid sessionId, uint concurrencyToken, string reason, CancellationToken cancellationToken = default)
    {
        Require("inventory.reconcile");
        if (string.IsNullOrWhiteSpace(reason)) throw Validation("reason", "سبب مراجعة جلسة الجرد مطلوب.");
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_count_sessions WHERE id = {sessionId} FOR UPDATE", cancellationToken);
        var session = await dbContext.StockCountSessions.SingleOrDefaultAsync(item => item.Id == sessionId, cancellationToken) ?? throw new ApplicationNotFoundException("جلسة الجرد غير موجودة.");
        if (GetConcurrencyToken(session) != concurrencyToken) throw new ApplicationConflictException("جلسة الجرد اتغيرت من مستخدم آخر. أعد تحميلها.");
        if (session.Status == StockCountSessionStatus.Posted) return await GetCountSessionAsync(sessionId, new QueryStockCountLinesRequest(), cancellationToken);
        if (session.Status is not (StockCountSessionStatus.Draft or StockCountSessionStatus.InProgress or StockCountSessionStatus.Review)) throw new ApplicationConflictException("لا يمكن اعتماد جلسة الجرد في حالتها الحالية.");
        var lines = await dbContext.StockCountLines.Where(item => item.StockCountSessionId == sessionId).OrderBy(item => item.StockIdentityId).ThenBy(item => item.Id).ToListAsync(cancellationToken);
        if (lines.Count == 0)
        {
            // New count flow posts each product immediately; approving such a
            // session only completes it (full-scope completeness is enforced
            // by CompleteCountSessionAsync, not by this legacy route).
            var countedItems = await dbContext.StockCountItems.CountAsync(item => item.StockCountSessionId == sessionId && item.Status == StockCountItemStatus.Posted, cancellationToken);
            if (countedItems == 0) throw Validation("lines", "جلسة الجرد لا تحتوي على أصناف.");
            session.Status = StockCountSessionStatus.Posted;
            session.ApprovedByUserId = currentUser.UserId;
            session.CompletedByUserId = currentUser.UserId;
            session.CompletedAtUtc = clock.UtcNow;
            session.UpdatedAtUtc = clock.UtcNow;
            auditService.Record(new AuditEventData("INVENTORY_COUNT_POSTED", "inventory", "count_approve", "SUCCESS", ResourceType: "stock_count_session", ResourceId: session.Id.ToString(), Reason: reason.Trim(), After: Evidence(("status", session.Status.ToString()), ("kind", session.Kind.ToString()), ("countedItemCount", countedItems))));
            await SaveAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return MapCount(session, [], 0, 1, 25, GetConcurrencyToken(session));
        }
        var identityIds = lines.Select(item => item.StockIdentityId).Distinct().OrderBy(item => item).ToArray();
        var identities = await dbContext.StockIdentities.Include(item => item.StoreLocation).Where(item => identityIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var balances = new Dictionary<Guid, StockBalance>();
        foreach (var identityId in identityIds)
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_balances WHERE stock_identity_id = {identityId} FOR UPDATE", cancellationToken);
            var balance = await dbContext.StockBalances.SingleOrDefaultAsync(item => item.StockIdentityId == identityId, cancellationToken) ?? throw new ApplicationConflictException("كل هوية في الجرد تحتاج رصيدًا معتمدًا قبل الاعتماد.");
            balances[identityId] = balance;
        }
        var now = clock.UtcNow;
        foreach (var line in lines)
        {
            if (!identities.TryGetValue(line.StockIdentityId, out var identity) || identity.StoreLocation.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("هوية الجرد ليست في مخزن نشط.", ["INV-D09"]);
            if (!TryReadExact(line.ExactCountedQuantityNumerator, line.ExactCountedQuantityDenominator, out var counted)) throw new ApplicationDataIntegrityException("سطر الجرد لا يملك كمية exact صالحة.");
            var balance = balances[line.StockIdentityId];
            var current = ReadExact(balance.ExactQuantityNumerator, balance.ExactQuantityDenominator, balance.Quantity);
            var expected = TryReadExact(line.ExactExpectedQuantityNumerator, line.ExactExpectedQuantityDenominator, out var captured) ? captured : current;
            if (current.Numerator != expected.Numerator || current.Denominator != expected.Denominator) throw new ApplicationConflictException("تغير الرصيد أثناء الجرد؛ أعد المراجعة قبل الاعتماد.");
            var delta = counted.Subtract(current);
            if (delta.IsZero) continue;
            var converted = await ConvertToIdentityUnitAsync(identity.CatalogProductId, identity.UnitDefinitionId, identity.UnitDefinitionId, delta, cancellationToken);
            var next = current.Add(delta);
            if (next.IsNegative) throw new ApplicationConflictException("نتيجة الجرد ستنتج رصيدًا سالبًا.");
            var key = $"count:{sessionId:N}:{line.Id:N}";
            if (!await dbContext.StockMovements.AnyAsync(item => item.IdempotencyKey == key, cancellationToken))
            {
                var movement = new StockMovement { Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = identity.CatalogProductId, StoreLocationId = identity.StoreLocationId, UnitDefinitionId = identity.UnitDefinitionId, PackagingDefinitionId = converted.DefinitionId, PackagingVersionNumber = converted.VersionNumber, ConversionOutcome = converted.Outcome, Quantity = ToOperationalDecimal(delta), ExactQuantityNumerator = delta.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = delta.Denominator.ToString(CultureInfo.InvariantCulture), MovementType = StockMovementType.Adjustment, LossReason = InventoryLossReason.CountCorrection, State = StockMovementState.Posted, SourceModule = "inventory", SourceDocumentId = $"COUNT:{sessionId:N}", SourceLineId = line.Id.ToString("N"), PostingVersion = 1, IdempotencyKey = key, Reason = reason.Trim(), CorrelationId = Guid.NewGuid().ToString("N"), ActorUserId = currentUser.UserId, BalanceBeforeExactNumerator = current.Numerator.ToString(CultureInfo.InvariantCulture), BalanceBeforeExactDenominator = current.Denominator.ToString(CultureInfo.InvariantCulture), BalanceAfterExactNumerator = next.Numerator.ToString(CultureInfo.InvariantCulture), BalanceAfterExactDenominator = next.Denominator.ToString(CultureInfo.InvariantCulture), EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now };
                if (delta.IsNegative) await RecordCostReleaseAsync(movement, identity.Id, delta.Multiply(ExactRational.FromDecimal(-1m)), InventoryCostMovementKind.Adjustment, now, cancellationToken);
                else RecordUnknownAdjustmentCost(movement, identity.Id, delta, now);
                dbContext.StockMovements.Add(movement);
            }
            ApplyBalance(balance, next, now);
            line.VarianceQuantity = ToOperationalDecimal(delta); line.ExactVarianceQuantityNumerator = delta.Numerator.ToString(CultureInfo.InvariantCulture); line.ExactVarianceQuantityDenominator = delta.Denominator.ToString(CultureInfo.InvariantCulture); line.ReviewState = "POSTED"; line.UpdatedAtUtc = now;
        }
        session.Status = StockCountSessionStatus.Posted; session.ApprovedByUserId = currentUser.UserId; session.CompletedByUserId = currentUser.UserId; session.CompletedAtUtc = now; session.UpdatedAtUtc = now;
        auditService.Record(new AuditEventData("INVENTORY_COUNT_POSTED", "inventory", "count_approve", "SUCCESS", ResourceType: "stock_count_session", ResourceId: session.Id.ToString(), Reason: reason.Trim(), After: Evidence(("status", session.Status.ToString()), ("lineCount", lines.Count))));
        await SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MapCount(session, lines, lines.Count, 1, lines.Count, GetConcurrencyToken(session));
    }

    public async Task<InventoryReconciliationResponse> GetReconciliationAsync(CancellationToken cancellationToken = default)
    {
        Require("inventory.reconcile");
        var draft = await dbContext.OpeningStockBaselines.CountAsync(item => item.Status == OpeningBaselineStatus.Draft || item.Status == OpeningBaselineStatus.Validated, cancellationToken);
        var blocked = await dbContext.OpeningStockBaselines.CountAsync(item => item.Status == OpeningBaselineStatus.Blocked, cancellationToken);
        var approved = await dbContext.OpeningStockBaselines.CountAsync(item => item.Status == OpeningBaselineStatus.Approved || item.Status == OpeningBaselineStatus.Activated, cancellationToken);
        var posted = await dbContext.StockMovements.CountAsync(item => item.State == StockMovementState.Posted, cancellationToken);
        var counts = await dbContext.StockCountSessions.CountAsync(item => item.Status == StockCountSessionStatus.Draft || item.Status == StockCountSessionStatus.InProgress || item.Status == StockCountSessionStatus.Review, cancellationToken);
        var activeModern = await dbContext.StockIdentities.CountAsync(item => item.Provenance == "MODERN" && item.StoreLocation.Lifecycle == StoreLocationLifecycle.Active && item.Balance != null, cancellationToken);
        var legacyEvidence = await dbContext.StockIdentities.CountAsync(item => item.Provenance == "LEGACY_EVIDENCE", cancellationToken) + await dbContext.LegacyStockSnapshots.CountAsync(item => item.ReconciliationStatus == ReconciliationStatus.Pending || item.ReconciliationStatus == ReconciliationStatus.Discrepant, cancellationToken);
        var countLines = await dbContext.StockCountLines.AsNoTracking().Select(item => new { item.ExactVarianceQuantityNumerator, item.ExactVarianceQuantityDenominator, item.VarianceQuantity }).ToListAsync(cancellationToken);
        var countDiscrepancies = countLines.Count(item => TryReadExact(item.ExactVarianceQuantityNumerator, item.ExactVarianceQuantityDenominator, out var variance) ? !variance.IsZero : item.VarianceQuantity.HasValue && item.VarianceQuantity.Value != 0m);
        var blockers = legacyEvidence > 0 ? new[] { "INV-D03", "INV-D06", "INV-D12" } : Array.Empty<string>();
        var status = legacyEvidence > 0
            ? activeModern > 0 ? "MODERN_OPERATIONAL_LEGACY_CUTOVER_BLOCKED" : "LEGACY_CUTOVER_BLOCKED"
            : activeModern > 0 ? "MODERN_OPERATIONAL" : draft > 0 ? "MODERN_PENDING_OPENING" : "NO_ESTABLISHED_STOCK";
        var message = legacyEvidence > 0
            ? $"يوجد مخزون حديث تشغيلي ({activeModern})، بينما ما زالت أدلة Legacy ({legacyEvidence}) محجوبة حتى اعتماد mapping وcutover؛ لا تُحسب كرصيد تشغيلي."
            : activeModern > 0 ? "المخزون الحديث المعتمد يعمل من خلال رصيد وحركات دقيقة؛ لا توجد دلالة على اعتماد Legacy." : "لا يوجد مخزون حديث معتمد حاليًا؛ أرصدة البداية المعلقة ظاهرة كأدلة ولا تغيّر الرصيد.";
        return new InventoryReconciliationResponse(draft, blocked, approved, posted, counts, blockers, status, message, activeModern, draft, countDiscrepancies, legacyEvidence, blockers);
    }

    private static StoreLocationResponse MapStore(StoreLocation item, uint concurrencyToken) => new(item.Id, item.Code ?? string.Empty, item.NameAr, item.NameEn, item.Lifecycle, item.IsPrimary, item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId, item.LegacyActiveRaw, item.CreatedAtUtc, item.UpdatedAtUtc, concurrencyToken);

    private async Task LockPrimaryStoreConfigurationAsync(CancellationToken cancellationToken)
        => await dbContext.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(hashtextextended('pharmacore.primary-store', 0))", cancellationToken);

    private static StockIdentityResponse MapIdentity(StockIdentity item, uint concurrencyToken)
    {
        var status = item.Provenance == "LEGACY_EVIDENCE"
            ? InventoryStockStatus.UnresolvedUnit
            : item.Balance?.Status ?? (item.StoreLocation.Lifecycle == StoreLocationLifecycle.Active ? InventoryStockStatus.NotEstablished : InventoryStockStatus.UnresolvedStore);
        var quantity = item.Balance is null ? null : FormatQuantity(item.Balance.ExactQuantityNumerator, item.Balance.ExactQuantityDenominator, item.Balance.Quantity);
        return new StockIdentityResponse(item.Id, item.CatalogProductId, item.StoreLocationId, item.UnitDefinitionId, item.ExpiryDate, item.BatchIdentityStatus, item.BatchReference, item.LegacyCounterId, item.Provenance, item.SourceIdentityKey, item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId, status, quantity, item.Balance?.EvidenceSource ?? "NO_APPROVED_OPENING_BALANCE", item.Balance?.AsOfUtc, concurrencyToken, item.Balance?.ExactQuantityNumerator, item.Balance?.ExactQuantityDenominator, FormatOperational(item.Balance?.Quantity), quantity);
    }

    private static OpeningBaselineResponse MapBaseline(OpeningStockBaseline item, uint concurrencyToken) => MapBaselineResponse(item, concurrencyToken);

    private static OpeningBaselineResponse MapBaselineResponse(OpeningStockBaseline item, uint concurrencyToken) => new(item.Id, item.StockIdentityId, item.UnitDefinitionId, item.SourceType, item.Status, item.ReconciliationStatus, item.RawQuantityText, FormatOperational(item.NormalizedQuantity), item.SourceSystem, item.SourceTable, item.SourceRecordId, item.SourceSnapshotReference, item.SourceSnapshotAtUtc, item.MappingVersion, item.IdempotencyKey, SplitCodes(item.DecisionCodes), item.Reason, item.CreatedAtUtc, item.UpdatedAtUtc, item.ApprovedAtUtc, concurrencyToken, item.ExactQuantityNumerator, item.ExactQuantityDenominator, FormatOperational(item.NormalizedQuantity));

    private StockMovementResponse MapMovement(StockMovement item, string? productNameAr = null, string? unitNameAr = null, string? actorName = null, string? productPrimaryIdentifier = null)
    {
        var quantity = FormatQuantity(item.ExactQuantityNumerator, item.ExactQuantityDenominator, item.Quantity);
        return new StockMovementResponse(item.Id, item.StockIdentityId, item.CatalogProductId, item.StoreLocationId, item.UnitDefinitionId, quantity, item.MovementType, item.State, item.SourceModule, item.SourceDocumentId, item.SourceLineId, item.PostingVersion, item.IdempotencyKey, item.Reason, item.CorrelationId, item.EffectiveAtUtc, item.CreatedAtUtc, item.PostedAtUtc, item.ExactQuantityNumerator, item.ExactQuantityDenominator, item.PackagingDefinitionId, item.PackagingVersionNumber, item.ConversionOutcome, item.ReversalOfMovementId, FormatOperational(item.Quantity), quantity, item.RequestedQuantityText, item.ReturnOfMovementId, item.TransferId, item.PairedMovementId, item.ReversalOfTransferId, item.CostStatus, item.CostAmount?.ToString("0.0000", CultureInfo.InvariantCulture), item.LossReason,
            ActorUserId: item.ActorUserId,
            ActorName: actorName,
            ProductNameAr: productNameAr,
            UnitNameAr: unitNameAr,
            ExpiryDate: item.StockIdentity?.ExpiryDate,
            BatchReference: item.StockIdentity?.BatchReference,
            BatchIdentityStatus: item.StockIdentity?.BatchIdentityStatus,
            BalanceBeforeQuantityText: FormatQuantity(item.BalanceBeforeExactNumerator, item.BalanceBeforeExactDenominator, null),
            BalanceBeforeExactNumerator: item.BalanceBeforeExactNumerator,
            BalanceBeforeExactDenominator: item.BalanceBeforeExactDenominator,
            BalanceAfterQuantityText: FormatQuantity(item.BalanceAfterExactNumerator, item.BalanceAfterExactDenominator, null),
            BalanceAfterExactNumerator: item.BalanceAfterExactNumerator,
            BalanceAfterExactDenominator: item.BalanceAfterExactDenominator,
            StockCountItemId: item.StockCountItemId,
            ProductPrimaryIdentifier: productPrimaryIdentifier);
    }

    private async Task RecordReceiptCostAsync(StockMovement movement, StockIdentity identity, Guid sourceUnitId, ConvertedQuantity total, ReceiptCostInput input, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var paid = await ConvertToIdentityUnitAsync(identity.CatalogProductId, sourceUnitId, identity.UnitDefinitionId, input.PaidQuantity, cancellationToken);
        var bonus = await ConvertToIdentityUnitAsync(identity.CatalogProductId, sourceUnitId, identity.UnitDefinitionId, input.BonusQuantity, cancellationToken);
        if (!paid.Value.Add(bonus.Value).Equals(total.Value)) throw new ApplicationDataIntegrityException("Receipt paid and bonus quantities do not reconcile to the stock movement.");

        var status = InventoryCostStatus.Unknown;
        decimal? amount = null;
        decimal? unitCostScale12 = null;
        if (input.BonusQuantityKnown && input.PurchaseUnitCost.HasValue && input.PaidQuantity.TryToPostgresDecimal(out _) && total.Value.TryToPostgresDecimal(out var totalDecimal))
        {
            // PurchaseUnitCost is quoted in the purchase line's unit. The stock
            // identity may use a different packaging level, so value the paid
            // source quantity first, then distribute that amount over paid+bonus
            // inventory quantity in the identity unit.
            amount = InventoryCostMath.RoundCostProduct(input.PurchaseUnitCost.Value, input.PaidQuantity);
            status = amount == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified;
            if (totalDecimal > 0m) unitCostScale12 = InventoryCostMath.DivideToUnitCostScale12(amount.Value, total.Value);
        }

        var layerId = Guid.NewGuid();
        var quantityNumerator = total.Value.Numerator.ToString(CultureInfo.InvariantCulture);
        var quantityDenominator = total.Value.Denominator.ToString(CultureInfo.InvariantCulture);
        var layer = new InventoryCostLayer
        {
            Id = layerId,
            StockIdentityId = identity.Id,
            SourceStockMovementId = movement.Id,
            SourceDocumentId = movement.SourceDocumentId,
            SourceLineId = movement.SourceLineId,
            Status = status,
            Currency = "EGP",
            SourceAmount = amount,
            OriginalValue = amount,
            RemainingValue = amount,
            UnitCostScale12 = unitCostScale12,
            OriginalQuantityNumerator = quantityNumerator,
            OriginalQuantityDenominator = quantityDenominator,
            RemainingQuantityNumerator = quantityNumerator,
            RemainingQuantityDenominator = quantityDenominator,
            EffectiveAtUtc = movement.EffectiveAtUtc,
            CreatedAtUtc = now
        };
        var valuationMovement = new InventoryCostMovement
        {
            Id = Guid.NewGuid(), StockMovementId = movement.Id, StockIdentityId = identity.Id, CostLayerId = layerId,
            Kind = InventoryCostMovementKind.Receipt, Status = status, QuantityNumerator = quantityNumerator,
            QuantityDenominator = quantityDenominator, Amount = amount, IdempotencyKey = $"cost:receipt:{movement.Id:N}",
            EffectiveAtUtc = movement.EffectiveAtUtc, CreatedAtUtc = now
        };
        movement.CostStatus = status;
        movement.CostAmount = amount;
        dbContext.InventoryCostLayers.Add(layer);
        dbContext.InventoryCostMovements.Add(valuationMovement);
    }

    private async Task RecordCostReleaseAsync(StockMovement movement, Guid stockIdentityId, ExactRational saleQuantity, InventoryCostMovementKind kind, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var layers = await dbContext.InventoryCostLayers
            .Where(layer => layer.StockIdentityId == stockIdentityId && !layer.RemainingQuantityNumerator.StartsWith("-"))
            .OrderBy(layer => layer.EffectiveAtUtc).ThenBy(layer => layer.SourceStockMovementId).ThenBy(layer => layer.Id)
            .ToListAsync(cancellationToken);
        var remainingSale = saleQuantity;
        var coveredCost = 0m;
        var hasUnknown = false;
        var allocationOrder = 0;
        foreach (var layer in layers)
        {
            var layerRemaining = ReadExact(layer.RemainingQuantityNumerator, layer.RemainingQuantityDenominator, null);
            if (layerRemaining.IsZero) continue;
            var take = CompareExact(layerRemaining, remainingSale) <= 0 ? layerRemaining : remainingSale;
            if (take.IsZero) break;
            var amount = layer.RemainingValue;
            if (layer.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero && amount.HasValue)
            {
                var value = InventoryCostMath.AllocateLayerValue(amount.Value, layer.UnitCostScale12, take, layerRemaining);
                layer.RemainingValue = amount.Value - value;
                coveredCost += value;
            }
            else
            {
                amount = null;
                hasUnknown = true;
            }
            var nextLayerQuantity = layerRemaining.Subtract(take);
            layer.RemainingQuantityNumerator = nextLayerQuantity.Numerator.ToString(CultureInfo.InvariantCulture);
            layer.RemainingQuantityDenominator = nextLayerQuantity.Denominator.ToString(CultureInfo.InvariantCulture);
            var negativeQuantity = take.Multiply(ExactRational.FromDecimal(-1m));
            dbContext.InventoryCostMovements.Add(new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = movement.Id, StockIdentityId = stockIdentityId, CostLayerId = layer.Id,
                AllocationOrder = allocationOrder++,
                Kind = kind, Status = layer.Status,
                QuantityNumerator = negativeQuantity.Numerator.ToString(CultureInfo.InvariantCulture),
                QuantityDenominator = negativeQuantity.Denominator.ToString(CultureInfo.InvariantCulture),
                Amount = amount.HasValue ? -Math.Abs(amount.Value - layer.RemainingValue!.Value) : null,
                IdempotencyKey = $"cost:{kind.ToString().ToLowerInvariant()}:{movement.Id:N}:{layer.Id:N}", EffectiveAtUtc = movement.EffectiveAtUtc, CreatedAtUtc = now
            });
            remainingSale = remainingSale.Subtract(take);
            if (remainingSale.IsZero) break;
        }

        var fullCoverage = remainingSale.IsZero && !hasUnknown;
        movement.CostAmount = coveredCost > 0m || fullCoverage ? coveredCost : null;
        movement.CostStatus = fullCoverage
            ? coveredCost == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified
            : coveredCost > 0m ? InventoryCostStatus.Partial : InventoryCostStatus.Unknown;
    }

    private void RecordUnknownAdjustmentCost(StockMovement movement, Guid stockIdentityId, ExactRational quantity, DateTimeOffset now)
    {
        var layerId = Guid.NewGuid();
        var numerator = quantity.Numerator.ToString(CultureInfo.InvariantCulture);
        var denominator = quantity.Denominator.ToString(CultureInfo.InvariantCulture);
        dbContext.InventoryCostLayers.Add(new InventoryCostLayer { Id = layerId, StockIdentityId = stockIdentityId, SourceStockMovementId = movement.Id, SourceDocumentId = movement.SourceDocumentId, SourceLineId = movement.SourceLineId, Status = InventoryCostStatus.Unknown, Currency = "EGP", OriginalQuantityNumerator = numerator, OriginalQuantityDenominator = denominator, RemainingQuantityNumerator = numerator, RemainingQuantityDenominator = denominator, EffectiveAtUtc = movement.EffectiveAtUtc, CreatedAtUtc = now });
        dbContext.InventoryCostMovements.Add(new InventoryCostMovement { Id = Guid.NewGuid(), StockMovementId = movement.Id, StockIdentityId = stockIdentityId, CostLayerId = layerId, Kind = InventoryCostMovementKind.Adjustment, Status = InventoryCostStatus.Unknown, QuantityNumerator = numerator, QuantityDenominator = denominator, IdempotencyKey = $"cost:adjustment:{movement.Id:N}:{layerId:N}", EffectiveAtUtc = movement.EffectiveAtUtc, CreatedAtUtc = now });
        movement.CostStatus = InventoryCostStatus.Unknown;
    }

    private async Task RecordPurchaseReturnCostAsync(StockMovement movement, Guid stockIdentityId, Guid originalReceiptMovementId, ExactRational returnQuantity, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var layer = await dbContext.InventoryCostLayers.SingleOrDefaultAsync(item => item.SourceStockMovementId == originalReceiptMovementId && item.StockIdentityId == stockIdentityId, cancellationToken);
        if (layer is null) { movement.CostStatus = InventoryCostStatus.Unavailable; return; }
        var remaining = ReadExact(layer.RemainingQuantityNumerator, layer.RemainingQuantityDenominator, null);
        if (CompareExact(returnQuantity, remaining) > 0) throw new ApplicationConflictException("كمية المرتجع أكبر من الكمية المتبقية في طبقة استلام الفاتورة الأصلية.");
        var next = remaining.Subtract(returnQuantity);
        var amount = layer.RemainingValue;
        if (amount.HasValue)
        {
            var relieved = InventoryCostMath.AllocateLayerValue(amount.Value, layer.UnitCostScale12, returnQuantity, remaining);
            layer.RemainingValue = amount.Value - relieved;
            amount = relieved;
        }
        layer.RemainingQuantityNumerator = next.Numerator.ToString(CultureInfo.InvariantCulture);
        layer.RemainingQuantityDenominator = next.Denominator.ToString(CultureInfo.InvariantCulture);
        var negative = returnQuantity.Multiply(ExactRational.FromDecimal(-1m));
        movement.CostStatus = layer.Status;
        movement.CostAmount = amount;
        dbContext.InventoryCostMovements.Add(new InventoryCostMovement
        {
            Id = Guid.NewGuid(), StockMovementId = movement.Id, StockIdentityId = stockIdentityId, CostLayerId = layer.Id,
            Kind = InventoryCostMovementKind.PurchaseReturnRelief, Status = layer.Status,
            QuantityNumerator = negative.Numerator.ToString(CultureInfo.InvariantCulture), QuantityDenominator = negative.Denominator.ToString(CultureInfo.InvariantCulture),
            Amount = amount.HasValue ? -amount.Value : null, IdempotencyKey = $"cost:purchasereturn:{movement.Id:N}:{layer.Id:N}", EffectiveAtUtc = movement.EffectiveAtUtc, CreatedAtUtc = now
        });
    }

    private async Task RecordSalesReturnCostAsync(StockMovement movement, Guid stockIdentityId, Guid originalSaleMovementId, ExactRational returnQuantity, ReturnStockDisposition disposition, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (disposition == ReturnStockDisposition.Rejected) { movement.CostStatus = InventoryCostStatus.Unavailable; return; }
        var sourceIssues = await dbContext.InventoryCostMovements
            .Where(item => item.StockMovementId == originalSaleMovementId && item.Kind == InventoryCostMovementKind.SaleIssue)
            .OrderBy(item => item.AllocationOrder).ThenBy(item => item.Id).ToListAsync(cancellationToken);
        var remainingReturn = returnQuantity;
        var restoredValue = 0m;
        var hasUnknown = false;
        var restoredAny = false;
        foreach (var source in sourceIssues)
        {
            var sourceQuantity = ReadExact(source.QuantityNumerator, source.QuantityDenominator, null);
            if (sourceQuantity.IsNegative) sourceQuantity = sourceQuantity.Multiply(ExactRational.FromDecimal(-1m));
            var alreadyReturned = await dbContext.InventoryCostMovements
                .Where(item => item.OriginalCostMovementId == source.Id && item.Kind == InventoryCostMovementKind.SaleReturnRestore)
                .ToListAsync(cancellationToken);
            var returnedQuantity = alreadyReturned.Aggregate(ExactRational.Zero, (sum, item) => sum.Add(ReadExact(item.QuantityNumerator, item.QuantityDenominator, null)));
            var availableQuantity = sourceQuantity.Subtract(returnedQuantity);
            if (availableQuantity.IsZero) continue;
            var take = CompareExact(availableQuantity, remainingReturn) <= 0 ? availableQuantity : remainingReturn;
            var availableValue = source.Amount.HasValue
                ? Math.Max(0m, Math.Abs(source.Amount.Value) - alreadyReturned.Where(item => item.Amount.HasValue).Sum(item => item.Amount!.Value))
                : (decimal?)null;
            var layer = await dbContext.InventoryCostLayers.SingleAsync(item => item.Id == source.CostLayerId, cancellationToken);
            decimal? value = null;
            if (availableValue.HasValue)
            {
                value = InventoryCostMath.AllocateLayerValue(availableValue.Value, layer.UnitCostScale12, take, availableQuantity);
                layer.RemainingValue = (layer.RemainingValue ?? 0m) + value.Value;
                restoredValue += value.Value;
            }
            else hasUnknown = true;
            var positiveQuantity = take;
            var nextLayerQuantity = ReadExact(layer.RemainingQuantityNumerator, layer.RemainingQuantityDenominator, null).Add(positiveQuantity);
            layer.RemainingQuantityNumerator = nextLayerQuantity.Numerator.ToString(CultureInfo.InvariantCulture);
            layer.RemainingQuantityDenominator = nextLayerQuantity.Denominator.ToString(CultureInfo.InvariantCulture);
            dbContext.InventoryCostMovements.Add(new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = movement.Id, StockIdentityId = stockIdentityId, CostLayerId = source.CostLayerId,
                OriginalCostMovementId = source.Id, Kind = InventoryCostMovementKind.SaleReturnRestore, Status = source.Status,
                QuantityNumerator = positiveQuantity.Numerator.ToString(CultureInfo.InvariantCulture), QuantityDenominator = positiveQuantity.Denominator.ToString(CultureInfo.InvariantCulture),
                Amount = value, IdempotencyKey = $"cost:salesreturn:{movement.Id:N}:{source.Id:N}", EffectiveAtUtc = movement.EffectiveAtUtc, CreatedAtUtc = now
            });
            remainingReturn = remainingReturn.Subtract(take);
            restoredAny = true;
            if (remainingReturn.IsZero) break;
        }
        movement.CostAmount = restoredValue;
        movement.CostStatus = !remainingReturn.IsZero ? restoredAny ? InventoryCostStatus.Partial : InventoryCostStatus.Unknown
            : hasUnknown ? restoredValue > 0m ? InventoryCostStatus.Partial : InventoryCostStatus.Unknown
            : restoredValue == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified;
    }

    private async Task RecordTransferCostAsync(StockMovement outbound, StockMovement inbound, Guid sourceIdentityId, Guid destinationIdentityId, ExactRational transferQuantity, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var layers = await dbContext.InventoryCostLayers.Where(item => item.StockIdentityId == sourceIdentityId)
            .OrderBy(item => item.EffectiveAtUtc).ThenBy(item => item.SourceStockMovementId).ThenBy(item => item.Id).ToListAsync(cancellationToken);
        var remaining = transferQuantity;
        var hasUnknown = false;
        var movedValue = 0m;
        foreach (var sourceLayer in layers)
        {
            var available = ReadExact(sourceLayer.RemainingQuantityNumerator, sourceLayer.RemainingQuantityDenominator, null);
            if (available.IsZero) continue;
            var take = CompareExact(available, remaining) <= 0 ? available : remaining;
            var value = sourceLayer.RemainingValue;
            if (value.HasValue)
            {
                var transferredValue = InventoryCostMath.AllocateLayerValue(value.Value, sourceLayer.UnitCostScale12, take, available);
                sourceLayer.RemainingValue = value.Value - transferredValue;
                value = transferredValue;
                movedValue += transferredValue;
            }
            else hasUnknown = true;
            var nextSource = available.Subtract(take);
            sourceLayer.RemainingQuantityNumerator = nextSource.Numerator.ToString(CultureInfo.InvariantCulture);
            sourceLayer.RemainingQuantityDenominator = nextSource.Denominator.ToString(CultureInfo.InvariantCulture);
            var negative = take.Multiply(ExactRational.FromDecimal(-1m));
            var outCostMovement = new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = outbound.Id, StockIdentityId = sourceIdentityId, CostLayerId = sourceLayer.Id,
                Kind = InventoryCostMovementKind.TransferOut, Status = sourceLayer.Status, QuantityNumerator = negative.Numerator.ToString(CultureInfo.InvariantCulture),
                QuantityDenominator = negative.Denominator.ToString(CultureInfo.InvariantCulture), Amount = value.HasValue ? -value.Value : null,
                IdempotencyKey = $"cost:transferout:{outbound.Id:N}:{sourceLayer.Id:N}", EffectiveAtUtc = outbound.EffectiveAtUtc, CreatedAtUtc = now
            };
            var destinationLayerId = Guid.NewGuid();
            var positive = take;
            var destinationLayer = new InventoryCostLayer
            {
                Id = destinationLayerId, StockIdentityId = destinationIdentityId, SourceStockMovementId = inbound.Id, ParentCostLayerId = sourceLayer.Id,
                SourceDocumentId = inbound.SourceDocumentId, SourceLineId = inbound.SourceLineId, Status = sourceLayer.Status, Currency = sourceLayer.Currency,
                SourceAmount = value, OriginalValue = value, RemainingValue = value, UnitCostScale12 = sourceLayer.UnitCostScale12,
                OriginalQuantityNumerator = positive.Numerator.ToString(CultureInfo.InvariantCulture), OriginalQuantityDenominator = positive.Denominator.ToString(CultureInfo.InvariantCulture),
                RemainingQuantityNumerator = positive.Numerator.ToString(CultureInfo.InvariantCulture), RemainingQuantityDenominator = positive.Denominator.ToString(CultureInfo.InvariantCulture),
                EffectiveAtUtc = inbound.EffectiveAtUtc, CreatedAtUtc = now
            };
            dbContext.InventoryCostMovements.Add(outCostMovement);
            dbContext.InventoryCostMovements.Add(new InventoryCostMovement
            {
                Id = Guid.NewGuid(), StockMovementId = inbound.Id, StockIdentityId = destinationIdentityId, CostLayerId = destinationLayerId,
                OriginalCostMovementId = outCostMovement.Id, Kind = InventoryCostMovementKind.TransferIn, Status = sourceLayer.Status,
                QuantityNumerator = positive.Numerator.ToString(CultureInfo.InvariantCulture), QuantityDenominator = positive.Denominator.ToString(CultureInfo.InvariantCulture),
                Amount = value, IdempotencyKey = $"cost:transferin:{inbound.Id:N}:{sourceLayer.Id:N}", EffectiveAtUtc = inbound.EffectiveAtUtc, CreatedAtUtc = now
            });
            dbContext.InventoryCostLayers.Add(destinationLayer);
            remaining = remaining.Subtract(take);
            if (remaining.IsZero) break;
        }
        var complete = remaining.IsZero && !hasUnknown;
        var status = complete ? movedValue == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified : movedValue > 0m ? InventoryCostStatus.Partial : InventoryCostStatus.Unknown;
        outbound.CostStatus = status; inbound.CostStatus = status;
        outbound.CostAmount = movedValue; inbound.CostAmount = movedValue;
    }

    private async Task RecordReversalCostAsync(StockMovement reversal, StockMovement original, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (original.MovementType == StockMovementType.Sale)
        {
            var quantity = ReadExact(original.ExactQuantityNumerator, original.ExactQuantityDenominator, original.Quantity);
            if (quantity.IsNegative) quantity = quantity.Multiply(ExactRational.FromDecimal(-1m));
            await RecordSalesReturnCostAsync(reversal, original.StockIdentityId, original.Id, quantity, ReturnStockDisposition.Available, now, cancellationToken);
            return;
        }

        if (original.MovementType == StockMovementType.Receipt)
        {
            var layer = await dbContext.InventoryCostLayers.SingleOrDefaultAsync(item => item.SourceStockMovementId == original.Id, cancellationToken);
            if (layer is null) { reversal.CostStatus = InventoryCostStatus.Unavailable; return; }
            var originalQuantity = ReadExact(original.ExactQuantityNumerator, original.ExactQuantityDenominator, original.Quantity);
            if (originalQuantity.IsNegative) originalQuantity = originalQuantity.Multiply(ExactRational.FromDecimal(-1m));
            var remaining = ReadExact(layer.RemainingQuantityNumerator, layer.RemainingQuantityDenominator, null);
            if (CompareExact(originalQuantity, remaining) > 0) throw new ApplicationConflictException("لا يمكن عكس الاستلام بعد استهلاك جزء من طبقة تكلفته؛ استخدم مرتجع المورد أو التسوية المعتمدة.");
            var value = layer.RemainingValue;
            if (value.HasValue) layer.RemainingValue = value.Value - original.CostAmount.GetValueOrDefault();
            var next = remaining.Subtract(originalQuantity);
            layer.RemainingQuantityNumerator = next.Numerator.ToString(CultureInfo.InvariantCulture);
            layer.RemainingQuantityDenominator = next.Denominator.ToString(CultureInfo.InvariantCulture);
            var negative = originalQuantity.Multiply(ExactRational.FromDecimal(-1m));
            reversal.CostStatus = layer.Status;
            reversal.CostAmount = original.CostAmount;
            dbContext.InventoryCostMovements.Add(new InventoryCostMovement { Id = Guid.NewGuid(), StockMovementId = reversal.Id, StockIdentityId = original.StockIdentityId, CostLayerId = layer.Id, Kind = InventoryCostMovementKind.Reversal, Status = layer.Status, QuantityNumerator = negative.Numerator.ToString(CultureInfo.InvariantCulture), QuantityDenominator = negative.Denominator.ToString(CultureInfo.InvariantCulture), Amount = original.CostAmount.HasValue ? -original.CostAmount.Value : null, IdempotencyKey = $"cost:reversal:{reversal.Id:N}:{layer.Id:N}", EffectiveAtUtc = now, CreatedAtUtc = now });
            return;
        }

        if (original.MovementType == StockMovementType.PurchaseReturn)
        {
            var originalReceiptId = original.ReturnOfMovementId;
            if (!originalReceiptId.HasValue) { reversal.CostStatus = InventoryCostStatus.Unavailable; return; }
            var layer = await dbContext.InventoryCostLayers.SingleOrDefaultAsync(item => item.SourceStockMovementId == originalReceiptId.Value, cancellationToken);
            if (layer is null) { reversal.CostStatus = InventoryCostStatus.Unavailable; return; }
            var events = await dbContext.InventoryCostMovements.Where(item => item.StockMovementId == original.Id && item.Kind == InventoryCostMovementKind.PurchaseReturnRelief).ToListAsync(cancellationToken);
            var totalQty = ExactRational.Zero;
            var totalValue = 0m;
            foreach (var item in events)
            {
                var qty = ReadExact(item.QuantityNumerator, item.QuantityDenominator, null).Multiply(ExactRational.FromDecimal(-1m));
                totalQty = totalQty.Add(qty);
                if (item.Amount.HasValue) totalValue += -item.Amount.Value;
                dbContext.InventoryCostMovements.Add(new InventoryCostMovement { Id = Guid.NewGuid(), StockMovementId = reversal.Id, StockIdentityId = original.StockIdentityId, CostLayerId = item.CostLayerId, OriginalCostMovementId = item.Id, Kind = InventoryCostMovementKind.Reversal, Status = item.Status, QuantityNumerator = qty.Numerator.ToString(CultureInfo.InvariantCulture), QuantityDenominator = qty.Denominator.ToString(CultureInfo.InvariantCulture), Amount = item.Amount.HasValue ? -item.Amount.Value : null, IdempotencyKey = $"cost:reversal:{reversal.Id:N}:{item.Id:N}", EffectiveAtUtc = now, CreatedAtUtc = now });
            }
            var restored = ReadExact(layer.RemainingQuantityNumerator, layer.RemainingQuantityDenominator, null).Add(totalQty);
            layer.RemainingQuantityNumerator = restored.Numerator.ToString(CultureInfo.InvariantCulture);
            layer.RemainingQuantityDenominator = restored.Denominator.ToString(CultureInfo.InvariantCulture);
            if (layer.RemainingValue.HasValue) layer.RemainingValue += totalValue;
            reversal.CostStatus = events.Any(item => item.Status is InventoryCostStatus.Unknown or InventoryCostStatus.Unavailable) ? InventoryCostStatus.Partial : totalValue == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified;
            reversal.CostAmount = totalValue;
            return;
        }

        if (original.MovementType == StockMovementType.SalesReturn)
        {
            var events = await dbContext.InventoryCostMovements.Where(item => item.StockMovementId == original.Id && item.Kind == InventoryCostMovementKind.SaleReturnRestore).ToListAsync(cancellationToken);
            var totalQty = ExactRational.Zero;
            var totalValue = 0m;
            foreach (var item in events)
            {
                var layer = await dbContext.InventoryCostLayers.SingleAsync(layer => layer.Id == item.CostLayerId, cancellationToken);
                var qty = ReadExact(item.QuantityNumerator, item.QuantityDenominator, null);
                var current = ReadExact(layer.RemainingQuantityNumerator, layer.RemainingQuantityDenominator, null).Subtract(qty);
                if (current.IsNegative) throw new ApplicationConflictException("لا يمكن عكس تكلفة المرتجع بعد استهلاك وحداته؛ يلزم تسوية تكلفة مراجعة.");
                layer.RemainingQuantityNumerator = current.Numerator.ToString(CultureInfo.InvariantCulture);
                layer.RemainingQuantityDenominator = current.Denominator.ToString(CultureInfo.InvariantCulture);
                if (item.Amount.HasValue && layer.RemainingValue.HasValue) { layer.RemainingValue -= item.Amount.Value; totalValue += item.Amount.Value; }
                totalQty = totalQty.Add(qty);
                var negative = qty.Multiply(ExactRational.FromDecimal(-1m));
                dbContext.InventoryCostMovements.Add(new InventoryCostMovement { Id = Guid.NewGuid(), StockMovementId = reversal.Id, StockIdentityId = original.StockIdentityId, CostLayerId = layer.Id, OriginalCostMovementId = item.Id, Kind = InventoryCostMovementKind.Reversal, Status = item.Status, QuantityNumerator = negative.Numerator.ToString(CultureInfo.InvariantCulture), QuantityDenominator = negative.Denominator.ToString(CultureInfo.InvariantCulture), Amount = item.Amount.HasValue ? -item.Amount.Value : null, IdempotencyKey = $"cost:reversal:{reversal.Id:N}:{item.Id:N}", EffectiveAtUtc = now, CreatedAtUtc = now });
            }
            reversal.CostAmount = totalValue;
            reversal.CostStatus = events.Any(item => item.Status is InventoryCostStatus.Unknown or InventoryCostStatus.Unavailable) ? InventoryCostStatus.Partial : totalValue == 0m ? InventoryCostStatus.VerifiedZero : InventoryCostStatus.Verified;
            return;
        }

        if (original.MovementType == StockMovementType.Adjustment)
        {
            var effect = ReadExact(original.ExactQuantityNumerator, original.ExactQuantityDenominator, original.Quantity);
            if (effect.IsNegative)
                await RecordCostReleaseAsync(reversal, original.StockIdentityId, effect.Multiply(ExactRational.FromDecimal(-1m)), InventoryCostMovementKind.Reversal, now, cancellationToken);
            else
            {
                var layer = await dbContext.InventoryCostLayers.SingleOrDefaultAsync(item => item.SourceStockMovementId == original.Id, cancellationToken);
                if (layer is null) { reversal.CostStatus = InventoryCostStatus.Unavailable; return; }
                var current = ReadExact(layer.RemainingQuantityNumerator, layer.RemainingQuantityDenominator, null).Subtract(effect);
                if (current.IsNegative) throw new ApplicationConflictException("لا يمكن عكس التسوية بعد استهلاك الكمية المضافة.");
                layer.RemainingQuantityNumerator = current.Numerator.ToString(CultureInfo.InvariantCulture);
                layer.RemainingQuantityDenominator = current.Denominator.ToString(CultureInfo.InvariantCulture);
                reversal.CostStatus = InventoryCostStatus.Unknown;
                var negative = effect.Multiply(ExactRational.FromDecimal(-1m));
                dbContext.InventoryCostMovements.Add(new InventoryCostMovement { Id = Guid.NewGuid(), StockMovementId = reversal.Id, StockIdentityId = original.StockIdentityId, CostLayerId = layer.Id, Kind = InventoryCostMovementKind.Reversal, Status = InventoryCostStatus.Unknown, QuantityNumerator = negative.Numerator.ToString(CultureInfo.InvariantCulture), QuantityDenominator = negative.Denominator.ToString(CultureInfo.InvariantCulture), IdempotencyKey = $"cost:reversal:{reversal.Id:N}:{layer.Id:N}", EffectiveAtUtc = now, CreatedAtUtc = now });
            }
        }
    }

    private static int CompareExact(ExactRational left, ExactRational right)
        => (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);

    /// <summary>
    /// Counted / uncounted product lists for the count screen. Ordered by
    /// product name and capped at 500 entries each; progress counts stay
    /// authoritative when a full scope exceeds the cap.
    /// </summary>
    private async Task<(IReadOnlyList<StockCountUncountedProductResponse> Uncounted, IReadOnlyList<StockCountCountedProductResponse> Counted)>
        CountSessionProductListsAsync(StockCountSession session, CancellationToken cancellationToken)
    {
        const int cap = 500;
        var postedItems = await dbContext.StockCountItems.AsNoTracking()
            .Where(item => item.StockCountSessionId == session.Id && item.Status == StockCountItemStatus.Posted)
            .OrderByDescending(item => item.CountedAtUtc).ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);
        var latestByProduct = new Dictionary<Guid, StockCountItem>();
        foreach (var item in postedItems) latestByProduct.TryAdd(item.CatalogProductId, item);

        var scopeIds = session.Kind == StockCountKind.Full
            ? await dbContext.StockCountScopeProducts.AsNoTracking()
                .Where(item => item.StockCountSessionId == session.Id)
                .Select(item => item.CatalogProductId).ToListAsync(cancellationToken)
            : [];
        var uncountedIds = scopeIds.Where(id => !latestByProduct.ContainsKey(id)).Distinct().ToList();
        var countedIds = latestByProduct.Keys.ToList();
        var allIds = uncountedIds.Union(countedIds).ToArray();
        var productNames = allIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.CatalogProducts.AsNoTracking().Where(item => allIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.NameAr, cancellationToken);
        var identifiers = await PrimaryIdentifiersAsync(allIds, cancellationToken);
        var actorIds = latestByProduct.Values.Select(item => item.CountedByUserId).Distinct().ToArray();
        var actorNames = actorIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.UserAccounts.AsNoTracking().Where(item => actorIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.DisplayName, cancellationToken);

        var uncounted = uncountedIds
            .Select(id => new StockCountUncountedProductResponse(id, productNames.GetValueOrDefault(id, string.Empty), identifiers.GetValueOrDefault(id)))
            .OrderBy(item => item.ProductNameAr, StringComparer.Ordinal).ThenBy(item => item.CatalogProductId)
            .Take(cap).ToList();
        var counted = countedIds
            .Select(id =>
            {
                var item = latestByProduct[id];
                return new StockCountCountedProductResponse(id, productNames.GetValueOrDefault(id, string.Empty),
                    identifiers.GetValueOrDefault(id), item.CountedAtUtc,
                    actorNames.GetValueOrDefault(item.CountedByUserId),
                    ExactText(ReadExact(item.BeforeExactNumerator, item.BeforeExactDenominator, null)),
                    ExactText(ReadExact(item.AfterExactNumerator, item.AfterExactDenominator, null)));
            })
            .OrderBy(item => item.ProductNameAr, StringComparer.Ordinal).ThenBy(item => item.CatalogProductId)
            .Take(cap).ToList();
        return (uncounted, counted);
    }

    private static StockCountSessionResponse MapCount(StockCountSession item, IReadOnlyList<StockCountLine> lines, int lineCount, int linePage, int linePageSize, uint concurrencyToken, int scopeProductCount = 0, int countedProductCount = 0, string? storeNameAr = null, IReadOnlyList<StockCountUncountedProductResponse>? uncountedProducts = null, IReadOnlyList<StockCountCountedProductResponse>? countedProducts = null)
        => new(item.Id, item.StoreLocationId, item.Status, item.ScopeReference, item.ExpectedAsOfUtc, item.Reason, lines.OrderBy(line => line.Id).Select(line => new StockCountLineResponse(line.Id, line.StockIdentityId, line.CountedQuantityText, FormatQuantity(line.ExactCountedQuantityNumerator, line.ExactCountedQuantityDenominator, line.CountedQuantity), FormatQuantity(line.ExactExpectedQuantityNumerator, line.ExactExpectedQuantityDenominator, line.ExpectedQuantity), FormatQuantity(line.ExactVarianceQuantityNumerator, line.ExactVarianceQuantityDenominator, line.VarianceQuantity), line.ReviewState, line.ExactCountedQuantityNumerator, line.ExactCountedQuantityDenominator, line.ExactExpectedQuantityNumerator, line.ExactExpectedQuantityDenominator, line.ExactVarianceQuantityNumerator, line.ExactVarianceQuantityDenominator, FormatOperational(line.CountedQuantity), FormatOperational(line.ExpectedQuantity), FormatOperational(line.VarianceQuantity))).ToList(), item.CreatedAtUtc, item.UpdatedAtUtc, concurrencyToken, lineCount, linePage, linePageSize, linePageSize == 0 ? 0 : (int)Math.Ceiling(lineCount / (double)linePageSize), item.Kind, scopeProductCount, countedProductCount, item.CreatedByUserId, item.CompletedByUserId, item.CompletedAtUtc, storeNameAr, BuildProgress(item.Kind, scopeProductCount, countedProductCount), uncountedProducts, countedProducts);

    private void Require(string permission)
    {
        if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException("لا تملك الصلاحية المطلوبة لإدارة مخزون الصيدلية.");
    }

    private sealed record ReceiptCostInput(ExactRational PaidQuantity, ExactRational BonusQuantity, bool BonusQuantityKnown, decimal? PurchaseUnitCost);

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.DetectChanges();
        var pendingCostEvents = dbContext.ChangeTracker.Entries<InventoryCostMovement>()
            .Where(entry => entry.State == EntityState.Added)
            .Select(entry => entry.Entity)
            .ToLookup(item => item.CostLayerId);
        var changedLayers = dbContext.ChangeTracker.Entries<InventoryCostLayer>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
            .Select(entry => entry.Entity)
            .ToArray();
        var changedLayerIds = changedLayers.Select(item => item.Id).ToArray();
        var priorSnapshots = changedLayerIds.Length == 0
            ? new Dictionary<Guid, (int Sequence, DateTimeOffset CapturedAtUtc)>()
            : await dbContext.InventoryCostLayerSnapshots.AsNoTracking().Where(item => changedLayerIds.Contains(item.CostLayerId))
                .GroupBy(item => item.CostLayerId).Select(group => new { LayerId = group.Key, Sequence = group.Max(item => item.Sequence), CapturedAtUtc = group.Max(item => item.CapturedAtUtc) })
                .ToDictionaryAsync(item => item.LayerId, item => (item.Sequence, item.CapturedAtUtc), cancellationToken);
        foreach (var layer in changedLayers)
        {
            var eventForLayer = pendingCostEvents[layer.Id]
                .OrderByDescending(item => item.EffectiveAtUtc)
                .ThenByDescending(item => item.CreatedAtUtc)
                .FirstOrDefault();
            if (eventForLayer is null)
                throw new ApplicationDataIntegrityException("A cost layer cannot change without a corresponding immutable cost movement.");
            dbContext.InventoryCostLayerSnapshots.Add(new InventoryCostLayerSnapshot
            {
                Id = Guid.NewGuid(),
                CostLayerId = layer.Id,
                CostMovementId = eventForLayer.Id,
                Sequence = priorSnapshots.TryGetValue(layer.Id, out var previousSnapshot) ? checked(previousSnapshot.Sequence + 1) : 1,
                // Keep capture time monotonic without inventing future milliseconds. Sequence
                // orders multiple state changes recorded at the same clock instant.
                CapturedAtUtc = priorSnapshots.TryGetValue(layer.Id, out previousSnapshot) && previousSnapshot.CapturedAtUtc > clock.UtcNow
                    ? previousSnapshot.CapturedAtUtc
                    : clock.UtcNow,
                Status = layer.Status,
                RemainingQuantityNumerator = layer.RemainingQuantityNumerator,
                RemainingQuantityDenominator = layer.RemainingQuantityDenominator,
                RemainingValue = layer.RemainingValue
            });
        }
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("السجل اتغير من مستخدم آخر. أعد تحميل البيانات وحاول مرة أخرى."); }
        catch (DbUpdateException exception) when (FindPostgresException(exception) is { } postgres && IsConcurrencyOrUniqueFailure(postgres)) { throw new ApplicationConflictException("يوجد سجل مخزون مطابق بالفعل أو حدث تعارض متزامن."); }
        catch (InvalidOperationException exception) when (FindPostgresException(exception) is { } postgres && IsConcurrencyOrUniqueFailure(postgres)) { throw new ApplicationConflictException("يوجد سجل مخزون مطابق بالفعل أو حدث تعارض متزامن."); }
    }

    private void DiscardPendingInsertState()
    {
        dbContext.ChangeTracker.Clear();
    }

    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string BuildIdentityKey(Guid productId, Guid storeId, Guid unitId, DateOnly? expiry, BatchIdentityStatus batchStatus, string? batchReference)
        => $"{productId:N}|{storeId:N}|{unitId:N}|{(expiry?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "NULL")}|{batchStatus}|{batchReference ?? "NULL"}";

    private static string BuildSourceIdentityKey(string sourceSystem, string sourceTable, string sourceRecordId)
        => $"{sourceSystem.Trim()}|{sourceTable.Trim()}|{sourceRecordId.Trim()}";

    private static bool TryParseDecimal(string? text, out decimal value)
        => decimal.TryParse(text?.Trim(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out value);

    private static string FormatDecimal(decimal value) => ExactRational.FormatDecimal(value);

    private static string? FormatQuantity(string? numerator, string? denominator, decimal? operational)
        => ExactRational.FormatAuthoritative(numerator, denominator, operational);

    private static string? FormatOperational(decimal? value) => value.HasValue ? FormatDecimal(value.Value) : null;

    private async Task<ConvertedQuantity> ConvertToIdentityUnitAsync(Guid productId, Guid fromUnitId, Guid toUnitId, ExactRational quantity, CancellationToken cancellationToken, IReadOnlyDictionary<Guid, ProductPackagingSnapshotResponse?>? packagingSnapshots = null)
    {
        ProductPackagingSnapshotResponse? snapshot;
        if (packagingSnapshots is not null)
            snapshot = packagingSnapshots.TryGetValue(productId, out var batchedSnapshot) ? batchedSnapshot : null;
        else
            snapshot = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken);
        if (snapshot is null) throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد للصنف.", ["INV-D06"]);
        var from = snapshot.Levels.SingleOrDefault(item => item.Unit.Id == fromUnitId);
        var to = snapshot.Levels.SingleOrDefault(item => item.Unit.Id == toUnitId);
        if (from is null || to is null || !ExactRational.TryParseDecimal(from.UnitsPerReferenceUnit, out var fromFactor) || !ExactRational.TryParseDecimal(to.UnitsPerReferenceUnit, out var toFactor))
            throw new ApplicationBlockedException("وحدة الحركة ليست ضمن تعريف العبوة المعتمد للصنف.", ["INV-D06"]);
        var result = PackagingQuantityConverter.Convert(quantity, fromFactor, toFactor);
        return new ConvertedQuantity(result, snapshot.DefinitionId, snapshot.VersionNumber, result.TryToPostgresDecimal(out _) ? "EXACT" : "EXACT_RATIONAL");
    }

    private static ExactRational SignedEffect(StockMovementType movementType, ExactRational quantity)
        => movementType is StockMovementType.Sale or StockMovementType.PurchaseReturn or StockMovementType.TransferOut
            ? quantity.Multiply(ExactRational.FromDecimal(-1m))
            : quantity;

    private static StockMovement NewMovement(StockIdentity identity, Guid unitDefinitionId, ConvertedQuantity converted, StockMovementType movementType, ExactRational effect, string idempotencyKey, PostInventoryTransferRequest request, Guid? actorUserId, DateTimeOffset now, Guid transferId)
        => new() { Id = Guid.NewGuid(), StockIdentityId = identity.Id, CatalogProductId = identity.CatalogProductId, StoreLocationId = identity.StoreLocationId, UnitDefinitionId = unitDefinitionId, PackagingDefinitionId = converted.DefinitionId, PackagingVersionNumber = converted.VersionNumber, ConversionOutcome = converted.Outcome, Quantity = ToOperationalDecimal(effect), ExactQuantityNumerator = effect.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = effect.Denominator.ToString(CultureInfo.InvariantCulture), RequestedQuantityText = request.QuantityText.Trim(), TransferId = transferId, MovementType = movementType, State = StockMovementState.Posted, SourceModule = request.SourceModule.Trim(), SourceDocumentId = request.SourceDocumentId.Trim(), SourceLineId = null, PostingVersion = 1, IdempotencyKey = idempotencyKey, Reason = Clean(request.Reason), CorrelationId = Guid.NewGuid().ToString("N"), ActorUserId = actorUserId, EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now };

    private static StockMovement CreateTransferReversalMovement(StockMovement original, StockMovementType movementType, ExactRational effect, string idempotencyKey, ReverseStockMovementRequest request, Guid transferId, Guid reversalOfMovementId, DateTimeOffset now)
        => new() { Id = Guid.NewGuid(), StockIdentityId = original.StockIdentityId, CatalogProductId = original.CatalogProductId, StoreLocationId = original.StoreLocationId, UnitDefinitionId = original.UnitDefinitionId, PackagingDefinitionId = original.PackagingDefinitionId, PackagingVersionNumber = original.PackagingVersionNumber, ConversionOutcome = original.ConversionOutcome, Quantity = ToOperationalDecimal(effect), ExactQuantityNumerator = effect.Numerator.ToString(CultureInfo.InvariantCulture), ExactQuantityDenominator = effect.Denominator.ToString(CultureInfo.InvariantCulture), RequestedQuantityText = original.RequestedQuantityText, TransferId = transferId, ReversalOfTransferId = transferId, ReversalOfMovementId = reversalOfMovementId, MovementType = movementType, State = StockMovementState.Posted, SourceModule = "inventory", SourceDocumentId = $"REVERSAL:{original.SourceDocumentId}", SourceLineId = original.SourceLineId, PostingVersion = original.PostingVersion + 1, IdempotencyKey = idempotencyKey, Reason = request.Reason.Trim(), CorrelationId = Guid.NewGuid().ToString("N"), ActorUserId = null, EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now };

    private static bool MatchesTransfer(StockMovement outbound, StockMovement inbound, PostInventoryTransferRequest request)
    {
        if (!ExactRational.TryParseDecimal(request.QuantityText, out var requestedQuantity) || !ExactRational.TryParseDecimal(outbound.RequestedQuantityText, out var storedQuantity)) return false;
        return outbound.MovementType == StockMovementType.TransferOut
            && inbound.MovementType == StockMovementType.TransferIn
            && outbound.StockIdentityId == request.SourceStockIdentityId
            && (!request.DestinationStockIdentityId.HasValue || inbound.StockIdentityId == request.DestinationStockIdentityId.Value)
            && (!request.DestinationStoreLocationId.HasValue || inbound.StoreLocationId == request.DestinationStoreLocationId.Value)
            && outbound.UnitDefinitionId == request.UnitDefinitionId
            && inbound.UnitDefinitionId == request.UnitDefinitionId
            && requestedQuantity.Numerator == storedQuantity.Numerator
            && requestedQuantity.Denominator == storedQuantity.Denominator
            && string.Equals(outbound.SourceModule, request.SourceModule.Trim(), StringComparison.Ordinal)
            && string.Equals(outbound.SourceDocumentId, request.SourceDocumentId.Trim(), StringComparison.Ordinal)
            && string.Equals(outbound.Reason, Clean(request.Reason), StringComparison.Ordinal)
            && string.Equals(inbound.SourceModule, outbound.SourceModule, StringComparison.Ordinal)
            && string.Equals(inbound.SourceDocumentId, outbound.SourceDocumentId, StringComparison.Ordinal);
    }

    private static void SetBalanceEvidence(StockMovement movement, ExactRational before, ExactRational after)
    {
        movement.BalanceBeforeExactNumerator = before.Numerator.ToString(CultureInfo.InvariantCulture);
        movement.BalanceBeforeExactDenominator = before.Denominator.ToString(CultureInfo.InvariantCulture);
        movement.BalanceAfterExactNumerator = after.Numerator.ToString(CultureInfo.InvariantCulture);
        movement.BalanceAfterExactDenominator = after.Denominator.ToString(CultureInfo.InvariantCulture);
    }

    private static void ApplyBalance(StockBalance balance, ExactRational quantity, DateTimeOffset now)
    {
        balance.ExactQuantityNumerator = quantity.Numerator.ToString(CultureInfo.InvariantCulture);
        balance.ExactQuantityDenominator = quantity.Denominator.ToString(CultureInfo.InvariantCulture);
        balance.Quantity = ToOperationalDecimal(quantity);
        balance.Status = quantity.IsZero ? InventoryStockStatus.EstablishedZero : InventoryStockStatus.Available;
        balance.EvidenceSource = "POSTED_MOVEMENTS";
        balance.AsOfUtc = now;
        balance.UpdatedAtUtc = now;
    }

    private static decimal? ToOperationalDecimal(ExactRational value) => value.TryToPostgresDecimal(out var decimalValue) ? decimalValue : null;

    private static ExactRational ReadExact(string? numerator, string? denominator, decimal? fallback)
    {
        if (TryReadExact(numerator, denominator, out var exact)) return exact;
        if (fallback.HasValue) return ExactRational.FromDecimal(fallback.Value);
        throw new ApplicationDataIntegrityException("الرصيد لا يملك تمثيل كمية صحيحًا.");
    }

    private static bool TryReadExact(string? numerator, string? denominator, out ExactRational exact)
    {
        exact = ExactRational.Zero;
        if (!BigInteger.TryParse(numerator, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) || !BigInteger.TryParse(denominator, NumberStyles.None, CultureInfo.InvariantCulture, out var d) || d <= 0) return false;
        return ExactRational.TryCreate(n, d, out exact);
    }

    private static string FormatExact(ExactRational value) => value.Numerator.ToString(CultureInfo.InvariantCulture) + "/" + value.Denominator.ToString(CultureInfo.InvariantCulture);

    private static void ValidateReturnAttribution(PostStockMovementRequest request, StockMovement original)
    {
        var expectedOriginalType = request.MovementType == StockMovementType.SalesReturn ? StockMovementType.Sale : StockMovementType.Receipt;
        if (original.State != StockMovementState.Posted || original.MovementType != expectedOriginalType || original.StockIdentityId != request.StockIdentityId || !string.Equals(original.SourceModule, request.SourceModule, StringComparison.OrdinalIgnoreCase) || original.ReversalOfMovementId.HasValue)
            throw new ApplicationBlockedException("الحركة الأصلية لا تنتمي إلى مسار مرتجع معتمد.", ["INV-D11"]);
        if (original.SourceLineId is null || !string.Equals(original.SourceLineId, request.OriginalSourceLineId ?? request.SourceLineId, StringComparison.Ordinal))
            throw new ApplicationBlockedException("سطر المرتجع لا يطابق السطر الأصلي الموثق.", ["INV-D11"]);
    }

    private void ValidatePostingIdentity(PostStockMovementRequest request, StockIdentity identity, bool isExpiryTracked)
    {
        if (request.ExpectedCatalogProductId.HasValue && identity.CatalogProductId != request.ExpectedCatalogProductId.Value)
            throw new ApplicationConflictException("هوية المخزون لا تخص الصنف الموجود في السطر.");
        if (request.ExpectedStoreLocationId.HasValue && identity.StoreLocationId != request.ExpectedStoreLocationId.Value)
            throw new ApplicationConflictException("هوية المخزون لا تخص مخزن المستند.");
        if (request.ExpectedUnitDefinitionId.HasValue && identity.UnitDefinitionId != request.ExpectedUnitDefinitionId.Value)
            throw new ApplicationConflictException("وحدة هوية المخزون لا تطابق وحدة السطر.");
        if (request.ExpectedExpirySpecified && identity.ExpiryDate != request.ExpectedExpiryDate)
            throw new ApplicationConflictException("تاريخ صلاحية هوية المخزون لا يطابق تاريخ صلاحية السطر.");
        if (request.ExpectedBatchSpecified && !string.Equals(Clean(identity.BatchReference), Clean(request.ExpectedBatchReference), StringComparison.Ordinal))
            throw new ApplicationConflictException("رقم تشغيلة هوية المخزون لا يطابق تشغيلة السطر.");
        if (request.ExpectedBatchIdentityStatus.HasValue && identity.BatchIdentityStatus != request.ExpectedBatchIdentityStatus.Value)
            throw new ApplicationConflictException("حالة تشغيلة هوية المخزون لا تطابق الحالة المتوقعة للسطر.");
        if (identity.Provenance != "MODERN") throw new ApplicationBlockedException("هوية Legacy محفوظة كدليل ولا يمكنها تغيير الرصيد.", ["INV-D03", "INV-D12"]);
        if (identity.StoreLocation.Lifecycle != StoreLocationLifecycle.Active) throw new ApplicationBlockedException("المخزن غير نشط.", ["INV-D09"]);

        // No trusted branch: every sale / receipt / return posting, typed or
        // generic, must carry a proven batch/expiry identity. Unknown and
        // NotSupplied positions stay visible for review and counting but can
        // never move through a commercial document.
        var requiresProvenIdentity = request.MovementType is StockMovementType.Sale or StockMovementType.Receipt or StockMovementType.SalesReturn or StockMovementType.PurchaseReturn;
        if (!requiresProvenIdentity) return;
        if (identity.BatchIdentityStatus is not (BatchIdentityStatus.Verified or BatchIdentityStatus.Absent or BatchIdentityStatus.ExpiryOnly))
            throw new ApplicationBlockedException("لا يمكن ترحيل الحركة قبل إثبات حالة التشغيلة أو الصلاحية أو التصريح بعدم وجودهما.", ["INV-D07", "INV-D11"]);
        if (identity.BatchIdentityStatus == BatchIdentityStatus.Verified && string.IsNullOrWhiteSpace(identity.BatchReference))
            throw new ApplicationBlockedException("التشغيلة المثبتة تحتاج رقم تشغيلة.", ["INV-D07"]);
        if (identity.BatchIdentityStatus == BatchIdentityStatus.Verified && isExpiryTracked && !identity.ExpiryDate.HasValue)
            throw new ApplicationBlockedException("صنف يتعامل بتاريخ الصلاحية يحتاج تاريخ صلاحية مثبتًا قبل البيع أو الاستلام أو المرتجع.", ["INV-D08"]);
        if (identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly && !identity.ExpiryDate.HasValue)
            throw new ApplicationBlockedException("هوية الصلاحية فقط تحتاج تاريخ صلاحية مثبتًا.", ["INV-D08"]);
        if (identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly && !string.IsNullOrWhiteSpace(identity.BatchReference))
            throw new ApplicationBlockedException("هوية الصلاحية فقط لا تحمل رقم تشغيلة؛ صحح حالة التشغيلة أولًا.", ["INV-D07"]);
        if (identity.BatchIdentityStatus == BatchIdentityStatus.Absent && (identity.ExpiryDate.HasValue || !string.IsNullOrWhiteSpace(identity.BatchReference)))
            throw new ApplicationBlockedException("هوية بلا تشغيلة/صلاحية لا يمكن أن تحمل تاريخًا أو رقم تشغيلة غير مثبت الحالة.", ["INV-D07"]);
        if (identity.BatchIdentityStatus == BatchIdentityStatus.Absent && isExpiryTracked)
            throw new ApplicationBlockedException("صنف يتعامل بتاريخ الصلاحية لا يمكن ترحيله بهوية بلا تاريخ صلاحية.", ["INV-D08"]);

        var expired = identity.ExpiryDate.HasValue && identity.ExpiryDate.Value < pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        if (!expired) return;
        // Expired stock must never be sold or received into available stock.
        // Returning it to the supplier, or taking a customer return into
        // quarantine/rejected, stays possible so it can leave the shelf.
        var expiredAllowed = request.MovementType == StockMovementType.PurchaseReturn
            || (request.MovementType == StockMovementType.SalesReturn && request.ReturnDisposition != ReturnStockDisposition.Available);
        if (!expiredAllowed)
            throw new ApplicationBlockedException("لا يمكن ترحيل حركة على هوية منتهية الصلاحية.", ["INV-D08"]);
    }

    private static bool MatchesMovement(StockMovement existing, PostStockMovementRequest request, ConvertedQuantity converted, StockIdentity identity, Guid? movementUnitDefinitionId = null)
        => existing.StockIdentityId == request.StockIdentityId && existing.UnitDefinitionId == (movementUnitDefinitionId ?? request.UnitDefinitionId) && existing.MovementType == request.MovementType && existing.SourceModule == request.SourceModule.Trim() && existing.SourceDocumentId == request.SourceDocumentId.Trim() && existing.SourceLineId == Clean(request.SourceLineId) && existing.PostingVersion == request.PostingVersion && existing.ExactQuantityNumerator == SignedEffect(request.MovementType, converted.Value).Numerator.ToString(CultureInfo.InvariantCulture) && existing.ExactQuantityDenominator == SignedEffect(request.MovementType, converted.Value).Denominator.ToString(CultureInfo.InvariantCulture) && existing.CatalogProductId == identity.CatalogProductId && existing.ReturnOfMovementId == request.OriginalMovementId && existing.LossReason == request.LossReason && existing.ReturnDisposition == (request.MovementType is StockMovementType.SalesReturn or StockMovementType.PurchaseReturn ? request.ReturnDisposition : null);

    private sealed record ConvertedQuantity(ExactRational Value, Guid DefinitionId, int VersionNumber, string Outcome);

    private static bool IsConcurrencyOrUniqueFailure(PostgresException exception)
        => exception.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation;

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres) return postgres;
        }

        return null;
    }

    private static IReadOnlyList<string> SplitCodes(string? value) => string.IsNullOrWhiteSpace(value) ? [] : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static AuditEvidence Evidence(params (string Name, object? Value)[] fields) => AuditEvidence.Fields(fields);

    private uint GetConcurrencyToken<TEntity>(TEntity entity) where TEntity : class => dbContext.Entry(entity).Property<uint>("xmin").CurrentValue;

}
