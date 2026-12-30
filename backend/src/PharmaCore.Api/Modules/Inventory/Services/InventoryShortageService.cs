using System.Globalization;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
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
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Inventory.Services;

public sealed class InventoryShortageService(
    PharmaCoreDbContext db,
    IProductPackagingReader packagingReader,
    IInventoryReadService inventoryRead,
    ICurrentUserContext currentUser,
    IAuditService audit,
    IClock clock) : IInventoryShortageService
{
    public async Task<MinimumStockResponse> SetMinimumStockAsync(SetMinimumStockRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.minimum-stock.manage");
        var minimum = ParseNonNegative(request.MinimumQuantityText, "minimumQuantityText");
        var target = string.IsNullOrWhiteSpace(request.TargetQuantityText) ? (ExactRational?)null : ParseNonNegative(request.TargetQuantityText, "targetQuantityText");
        if (target.HasValue && Compare(target.Value, minimum) < 0) throw Validation("targetQuantityText", "كمية الوصول ما تنفعش تكون أقل من الحد الأدنى.");
        var snapshot = await packagingReader.GetApprovedSnapshotAsync(request.ProductId, cancellationToken)
            ?? throw new ApplicationBlockedException("الصنف محتاج عبوة معتمدة قبل تحديد النواقص.", ["PUR-D04"]);
        if (snapshot.Levels.SingleOrDefault(x => x.Unit.Id == request.UnitDefinitionId && x.Sellable) is null)
            throw Validation("unitDefinitionId", "اختار وحدة بيع معتمدة للصنف.");
        if (!await db.StoreLocations.AsNoTracking().AnyAsync(x => x.Id == request.StoreId && x.Lifecycle == StoreLocationLifecycle.Active, cancellationToken))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["storeId"] = ["اختار مخزن شغال."] });
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var userId = currentUser.UserId ?? throw new ApplicationConflictException("جلسة المستخدم غير متاحة.");
        var now = clock.UtcNow;
        var row = await db.ProductStoreMinimumStocks.SingleOrDefaultAsync(x => x.ProductId == request.ProductId && x.StoreId == request.StoreId, cancellationToken);
        var wasCreated = row is null;
        if (row is null)
        {
            row = new ProductStoreMinimumStock { Id = Guid.NewGuid(), ProductId = request.ProductId, StoreId = request.StoreId, CreatedAtUtc = now };
            db.ProductStoreMinimumStocks.Add(row);
        }
        row.UnitDefinitionId = request.UnitDefinitionId;
        row.MinimumNumerator = minimum.Numerator.ToString(CultureInfo.InvariantCulture);
        row.MinimumDenominator = minimum.Denominator.ToString(CultureInfo.InvariantCulture);
        row.TargetNumerator = target?.Numerator.ToString(CultureInfo.InvariantCulture);
        row.TargetDenominator = target?.Denominator.ToString(CultureInfo.InvariantCulture);
        row.UpdatedByUserId = userId;
        row.UpdatedAtUtc = now;
        audit.Record(new AuditEventData(wasCreated ? "INVENTORY_MINIMUM_STOCK_SET" : "INVENTORY_MINIMUM_STOCK_UPDATED", "inventory", "inventory_minimum_stock_manage", "SUCCESS",
            ResourceType: "product_store_minimum_stock", ResourceId: row.Id.ToString(),
            After: Evidence(("productId", request.ProductId), ("unitDefinitionId", request.UnitDefinitionId), ("minimumQuantity", minimum.ToString()), ("targetQuantity", target?.ToString()))));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await MapMinimumAsync(row, cancellationToken);
    }

    public async Task<MinimumStockResponse?> GetMinimumStockAsync(Guid productId, Guid storeId, CancellationToken cancellationToken = default)
    {
        Require("inventory.shortage.view");
        var row = await db.ProductStoreMinimumStocks.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == productId && x.StoreId == storeId, cancellationToken);
        return row is null ? null : await MapMinimumAsync(row, cancellationToken);
    }

    public async Task<InventoryShortagesPage> QueryShortagesAsync(QueryInventoryShortagesRequest request, CancellationToken cancellationToken = default)
    {
        Require("inventory.shortage.view");
        var page = new PageRequest(request.Page, request.PageSize);
        if (page.PageSize > 100) throw Validation("pageSize", "الحد الأقصى 100 صنف في الصفحة.");
        var filtered = await ComputeShortageItemsAsync(request, cancellationToken);
        var automaticCount = filtered.Count(x => x.Kind == "Automatic" && x.Status != "Healthy");
        var manualCount = filtered.Count(x => x.Kind == "Manual");
        return new(filtered.Skip(page.Skip).Take(page.PageSize).ToArray(), page.Page, page.PageSize, filtered.Count, automaticCount, manualCount, clock.UtcNow);
    }

    public async Task<IReadOnlyList<InventoryShortageItem>> QueryShortageSuggestionsAsync(Guid? storeId = null, CancellationToken cancellationToken = default)
    {
        Require("inventory.shortage.view");
        var filtered = await ComputeShortageItemsAsync(
            new QueryInventoryShortagesRequest { Page = 1, PageSize = 100, StoreId = storeId, Status = "Pending" }, cancellationToken);
        return filtered.Take(1000).ToList();
    }

    private async Task<List<InventoryShortageItem>> ComputeShortageItemsAsync(QueryInventoryShortagesRequest request, CancellationToken cancellationToken)
    {
        var search = request.Search?.Trim();
        var settingsQuery = db.ProductStoreMinimumStocks.AsNoTracking().AsQueryable();
        var manualQuery = db.InventoryShortages.AsNoTracking().Where(x => x.Status != InventoryShortageStatus.Cancelled);
        if (request.StoreId.HasValue) { settingsQuery = settingsQuery.Where(x => x.StoreId == request.StoreId); manualQuery = manualQuery.Where(x => x.StoreId == request.StoreId); }
        if (!string.IsNullOrEmpty(search))
        {
            settingsQuery = settingsQuery.Where(x => db.CatalogProducts.Any(p => p.Id == x.ProductId && (p.NameAr.Contains(search) || p.NameEn != null && p.NameEn.Contains(search))));
            manualQuery = manualQuery.Where(x => db.CatalogProducts.Any(p => p.Id == x.ProductId && (p.NameAr.Contains(search) || p.NameEn != null && p.NameEn.Contains(search))));
        }
        var settings = await settingsQuery.OrderBy(x => x.ProductId).ThenBy(x => x.StoreId).ToListAsync(cancellationToken);
        var shortages = await manualQuery.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(cancellationToken);
        var productIds = settings.Select(x => x.ProductId).Concat(shortages.Select(x => x.ProductId)).Distinct().ToArray();
        var storeIds = settings.Select(x => x.StoreId).Concat(shortages.Select(x => x.StoreId)).Distinct().ToArray();
        var unitIds = settings.Select(x => x.UnitDefinitionId).Concat(shortages.Select(x => x.UnitDefinitionId)).Distinct().ToArray();
        var products = await db.CatalogProducts.AsNoTracking().Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
        var stores = await db.StoreLocations.AsNoTracking().Where(x => storeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
        var units = await db.UnitDefinitions.AsNoTracking().Where(x => unitIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
        var supplierIds = shortages.Where(x => x.PreferredSupplierId.HasValue).Select(x => x.PreferredSupplierId!.Value).Distinct().ToArray();
        var suppliers = supplierIds.Length == 0 ? new Dictionary<Guid, string>() : await db.Suppliers.AsNoTracking().Where(x => supplierIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
        var purchaseLinks = shortages.Count == 0 ? [] : await db.InventoryShortagePurchaseLinks.AsNoTracking().Where(x => shortages.Select(s => s.Id).Contains(x.ShortageId))
            .GroupBy(x => x.ShortageId).Select(x => new { ShortageId = x.Key, PurchaseId = x.OrderByDescending(link => link.CreatedAtUtc).Select(link => link.PurchaseDocumentId).First() }).ToDictionaryAsync(x => x.ShortageId, x => (Guid?)x.PurchaseId, cancellationToken);

        var items = new List<InventoryShortageItem>(settings.Count + shortages.Count);
        foreach (var setting in settings)
        {
            var stock = await inventoryRead.GetSellableQuantityAsync(setting.ProductId, setting.StoreId, setting.UnitDefinitionId, cancellationToken);
            var minimum = ReadRational(setting.MinimumNumerator, setting.MinimumDenominator);
            var target = setting.TargetNumerator is null ? (ExactRational?)null : ReadRational(setting.TargetNumerator, setting.TargetDenominator!);
            var current = stock.IsKnown ? ExactRational.ParseDecimal(stock.QuantityText!) : ExactRational.Zero;
            var isShort = stock.IsKnown && Compare(current, minimum) < 0;
            if (request.Status is "LowStock" or "OutOfStock" && (!isShort || stock.Status != request.Status)) continue;
            if (request.Status == "Unknown" && stock.IsKnown) continue;
            if (request.Status == "Pending" && !isShort) continue;
            if (request.Status == "Healthy" && (!stock.IsKnown || isShort)) continue;
            var suggested = isShort ? (target.HasValue && Compare(target.Value, current) > 0 ? target.Value : minimum).Subtract(current) : (ExactRational?)null;
            items.Add(new(setting.Id, "Automatic", setting.ProductId, products.GetValueOrDefault(setting.ProductId, "صنف غير متاح"), setting.StoreId,
                stores.GetValueOrDefault(setting.StoreId, "مخزن غير متاح"), setting.UnitDefinitionId, units.GetValueOrDefault(setting.UnitDefinitionId, "وحدة غير متاحة"),
                !stock.IsKnown ? "Unknown" : isShort ? stock.Status : "Healthy", stock.Status, stock.QuantityText,
                Format(minimum), target.HasValue ? Format(target.Value) : null, suggested.HasValue ? Format(suggested.Value) : null,
                null, null, null, null, null, null, null, null));
        }
        foreach (var shortage in shortages)
        {
            var stock = await inventoryRead.GetSellableQuantityAsync(shortage.ProductId, shortage.StoreId, shortage.UnitDefinitionId, cancellationToken);
            var requested = ReadRational(shortage.RequestedNumerator, shortage.RequestedDenominator);
            var current = stock.IsKnown ? ExactRational.ParseDecimal(stock.QuantityText!) : ExactRational.Zero;
            var remaining = stock.IsKnown ? PositiveDifference(requested, current) : (ExactRational?)null;
            var computedStatus = shortage.Status == InventoryShortageStatus.Resolved ? "Resolved" : !stock.IsKnown ? "Unknown" : remaining!.Value.IsZero ? "ResolvedByStock" : current.IsZero ? "OutOfStock" : "PartiallyFulfilled";
            if (request.Status is not null && computedStatus != request.Status && !(request.Status == "Pending" && shortage.Status == InventoryShortageStatus.Pending)) continue;
            items.Add(new(shortage.Id, "Manual", shortage.ProductId, products.GetValueOrDefault(shortage.ProductId, "صنف غير متاح"), shortage.StoreId,
                stores.GetValueOrDefault(shortage.StoreId, "مخزن غير متاح"), shortage.UnitDefinitionId, units.GetValueOrDefault(shortage.UnitDefinitionId, "وحدة غير متاحة"),
                computedStatus, stock.Status, stock.QuantityText, null, null, null, Format(requested), remaining.HasValue ? Format(remaining.Value) : null,
                shortage.PreferredSupplierId, shortage.PreferredSupplierId is Guid supplierId ? suppliers.GetValueOrDefault(supplierId) : null,
                shortage.Notes, shortage.Source.ToString(), shortage.CreatedAtUtc, purchaseLinks.GetValueOrDefault(shortage.Id)));
        }
        var filtered = items.OrderBy(item => item.Status == "Unknown" ? 0 : item.Status is "OutOfStock" or "Pending" ? 1 : item.Status == "PartiallyFulfilled" ? 2 : 3)
            .ThenBy(item => item.ProductNameAr, StringComparer.Ordinal).ThenBy(item => item.Id).ToList();
        return filtered;
    }

    public Task<InventoryShortageMutationResponse> CreateShortageAsync(CreateInventoryShortageRequest request, CancellationToken cancellationToken = default)
        => CreateShortageCoreAsync(request, InventoryShortageSource.Manual, cancellationToken);

    public Task<InventoryShortageMutationResponse> CreatePosShortageAsync(CreateInventoryShortageRequest request, CancellationToken cancellationToken = default)
        => CreateShortageCoreAsync(request, InventoryShortageSource.Pos, cancellationToken);

    private async Task<InventoryShortageMutationResponse> CreateShortageCoreAsync(CreateInventoryShortageRequest request, InventoryShortageSource source, CancellationToken cancellationToken)
    {
        Require("inventory.shortage.create");
        var requested = ParsePositive(request.RequestedQuantityText, "requestedQuantityText");
        var key = request.IdempotencyKey.Trim();
        var existingByKey = await db.InventoryShortages.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (existingByKey is not null)
        {
            if (existingByKey.ProductId != request.ProductId || existingByKey.StoreId != request.StoreId || existingByKey.UnitDefinitionId != request.UnitDefinitionId
                || !ReadRational(existingByKey.RequestedNumerator, existingByKey.RequestedDenominator).Equals(requested)) throw new ApplicationConflictException("مفتاح تسجيل النقص مستخدم بطلب مختلف.");
            return new(await MapManualAsync(existingByKey, cancellationToken), true);
        }
        var snapshot = await packagingReader.GetApprovedSnapshotAsync(request.ProductId, cancellationToken) ?? throw new ApplicationBlockedException("الصنف محتاج عبوة معتمدة قبل تسجيل النقص.", ["PUR-D04"]);
        if (snapshot.Levels.SingleOrDefault(x => x.Unit.Id == request.UnitDefinitionId && x.Sellable) is null) throw Validation("unitDefinitionId", "اختار وحدة بيع معتمدة للصنف.");
        if (!await db.StoreLocations.AsNoTracking().AnyAsync(x => x.Id == request.StoreId && x.Lifecycle == StoreLocationLifecycle.Active, cancellationToken)) throw Validation("storeId", "اختار مخزن شغال.");
        if (request.PreferredSupplierId.HasValue && !await db.SupplierProductAssociations.AsNoTracking().AnyAsync(x => x.SupplierId == request.PreferredSupplierId && x.CatalogProductId == request.ProductId && x.IsActive, cancellationToken))
            throw Validation("preferredSupplierId", "المورد المختار مش مربوط بالصنف برابط توريد نشط.");
        var pending = await db.InventoryShortages.SingleOrDefaultAsync(x => x.ProductId == request.ProductId && x.StoreId == request.StoreId && x.UnitDefinitionId == request.UnitDefinitionId && x.Status == InventoryShortageStatus.Pending, cancellationToken);
        if (pending is not null) return new(await MapManualAsync(pending, cancellationToken), true);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var userId = currentUser.UserId ?? throw new ApplicationConflictException("جلسة المستخدم غير متاحة.");
        var now = clock.UtcNow;
        var row = new InventoryShortage { Id = Guid.NewGuid(), ProductId = request.ProductId, StoreId = request.StoreId, UnitDefinitionId = request.UnitDefinitionId,
            RequestedNumerator = requested.Numerator.ToString(CultureInfo.InvariantCulture), RequestedDenominator = requested.Denominator.ToString(CultureInfo.InvariantCulture),
            PreferredSupplierId = request.PreferredSupplierId, Notes = Clean(request.Notes), IdempotencyKey = key, Source = source,
            CreatedByUserId = userId, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.InventoryShortages.Add(row);
        audit.Record(new AuditEventData("INVENTORY_SHORTAGE_CREATED", "inventory", "inventory_shortage_create", "SUCCESS", ResourceType: "inventory_shortage", ResourceId: row.Id.ToString(),
            After: Evidence(("productId", row.ProductId), ("unitDefinitionId", row.UnitDefinitionId), ("requestedQuantity", requested.ToString()), ("source", row.Source.ToString()))));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            db.Entry(row).State = EntityState.Detached;
            var concurrentByKey = await db.InventoryShortages.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
            if (concurrentByKey is not null)
            {
                if (concurrentByKey.ProductId != request.ProductId || concurrentByKey.StoreId != request.StoreId || concurrentByKey.UnitDefinitionId != request.UnitDefinitionId
                    || !ReadRational(concurrentByKey.RequestedNumerator, concurrentByKey.RequestedDenominator).Equals(requested)) throw new ApplicationConflictException("مفتاح تسجيل النقص مستخدم بطلب مختلف.");
                return new(await MapManualAsync(concurrentByKey, cancellationToken), true);
            }
            var concurrent = await db.InventoryShortages.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == request.ProductId && x.StoreId == request.StoreId && x.UnitDefinitionId == request.UnitDefinitionId && x.Status == InventoryShortageStatus.Pending, cancellationToken);
            if (concurrent is null) throw;
            return new(await MapManualAsync(concurrent, cancellationToken), true);
        }
        await transaction.CommitAsync(cancellationToken);
        return new(await MapManualAsync(row, cancellationToken), false);
    }

    public async Task<InventoryShortageItem> ResolveShortageAsync(Guid shortageId, string reason, CancellationToken cancellationToken = default)
    {
        Require("inventory.shortage.manage");
        reason = Clean(reason) ?? string.Empty;
        if (reason.Length is < 3 or > 1000) throw Validation("reason", "اكتب سبب تسوية واضح من 3 أحرف على الأقل.");
        var item = await db.InventoryShortages.SingleOrDefaultAsync(x => x.Id == shortageId, cancellationToken) ?? throw new ApplicationNotFoundException("النقص غير موجود.");
        if (item.Status == InventoryShortageStatus.Resolved) return await MapManualAsync(item, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var previous = item.Status.ToString();
        item.Status = InventoryShortageStatus.Resolved;
        item.ResolutionReason = reason;
        item.ResolvedByUserId = currentUser.UserId;
        item.ResolvedAtUtc = clock.UtcNow;
        item.UpdatedAtUtc = clock.UtcNow;
        audit.Record(new AuditEventData("INVENTORY_SHORTAGE_RESOLVED", "inventory", "inventory_shortage_resolve", "SUCCESS", ResourceType: "inventory_shortage", ResourceId: item.Id.ToString(), Reason: reason, Before: Evidence(("status", previous)), After: Evidence(("status", item.Status.ToString()), ("reason", reason))));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await MapManualAsync(item, cancellationToken);
    }

    public async Task LinkPurchaseDraftAsync(IReadOnlyList<InventoryShortagePurchaseLinkRequest> links, CancellationToken cancellationToken = default)
    {
        Require("inventory.shortage.manage");
        if (links.Count == 0) return;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var purchaseIds = links.Select(x => x.PurchaseDocumentId).Distinct().ToArray();
        if (purchaseIds.Length != 1) throw Validation("purchaseId", "كل النواقص لازم ترتبط بمسودة شراء واحدة.");
        var purchaseId = purchaseIds[0];
        var purchase = await db.PurchaseDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == purchaseId, cancellationToken) ?? throw new ApplicationNotFoundException("مسودة الشراء غير موجودة.");
        if (purchase.Status != PurchaseDocumentStatus.Draft) throw new ApplicationConflictException("ربط النواقص متاح لمسودة الشراء فقط.");
        var lineIds = links.Select(x => x.PurchaseLineId).Distinct().ToArray();
        var purchaseLines = await db.PurchaseLines.AsNoTracking().Where(x => x.PurchaseDocumentId == purchaseId && lineIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        if (purchaseLines.Count != lineIds.Length) throw new ApplicationConflictException("سطر شراء واحد أو أكثر مش تابع للمسودة المختارة.");
        foreach (var link in links)
        {
            var quantity = ParsePositive(link.QuantityText, "quantityText");
            var shortage = await db.InventoryShortages.AsNoTracking().SingleOrDefaultAsync(x => x.Id == link.ShortageId, cancellationToken) ?? throw new ApplicationNotFoundException("النقص المرتبط مش موجود.");
            var line = purchaseLines[link.PurchaseLineId];
            if (line.CatalogProductId != shortage.ProductId || purchase.StoreLocationId != shortage.StoreId)
                throw new ApplicationConflictException("سطر المسودة لازم يطابق صنف ومخزن النقص.");
            var snapshot = await packagingReader.GetApprovedSnapshotAsync(shortage.ProductId, cancellationToken)
                ?? throw new ApplicationBlockedException("تعريف العبوة المعتمد للصنف مش متاح للتحويل.", ["PUR-D04"]);
            var purchaseLevel = snapshot.Levels.SingleOrDefault(level => level.Unit.Id == line.UnitDefinitionId && level.Purchasable);
            var shortageLevel = snapshot.Levels.SingleOrDefault(level => level.Unit.Id == shortage.UnitDefinitionId && level.Sellable);
            if (purchaseLevel is null || shortageLevel is null
                || !ExactRational.TryParseDecimal(purchaseLevel.UnitsPerReferenceUnit, out var purchaseFactor)
                || !ExactRational.TryParseDecimal(shortageLevel.UnitsPerReferenceUnit, out var shortageFactor))
                throw new ApplicationConflictException("وحدة الشراء أو وحدة النقص مش موجودة في تعريف العبوة المعتمد.");
            var shortageQuantity = PackagingQuantityConverter.Convert(quantity, purchaseFactor, shortageFactor);
            var existing = await db.InventoryShortagePurchaseLinks.SingleOrDefaultAsync(x => x.ShortageId == link.ShortageId && x.PurchaseDocumentId == purchaseId && x.PurchaseLineId == link.PurchaseLineId, cancellationToken);
            if (existing is not null)
            {
                if (!ReadRational(existing.PreparedQuantityNumerator, existing.PreparedQuantityDenominator).Equals(shortageQuantity)) throw new ApplicationConflictException("المسودة مرتبطة بالنقص بكمية مختلفة.");
                continue;
            }
            var linkId = Guid.NewGuid();
            db.InventoryShortagePurchaseLinks.Add(new InventoryShortagePurchaseLink { Id = linkId, ShortageId = link.ShortageId, PurchaseDocumentId = purchaseId, PurchaseLineId = link.PurchaseLineId,
                PreparedQuantityNumerator = shortageQuantity.Numerator.ToString(CultureInfo.InvariantCulture), PreparedQuantityDenominator = shortageQuantity.Denominator.ToString(CultureInfo.InvariantCulture), CreatedAtUtc = clock.UtcNow });
            audit.Record(new AuditEventData("INVENTORY_SHORTAGE_PURCHASE_DRAFT_LINKED", "inventory", "inventory_shortage_purchase_link", "SUCCESS", ResourceType: "inventory_shortage_purchase_link", ResourceId: linkId.ToString(),
                After: Evidence(("shortageId", link.ShortageId), ("purchaseDocumentId", purchaseId), ("purchaseLineId", link.PurchaseLineId), ("quantityInShortageUnit", shortageQuantity.ToString()))));
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<MinimumStockResponse> MapMinimumAsync(ProductStoreMinimumStock row, CancellationToken ct)
    {
        var product = await db.CatalogProducts.AsNoTracking().Where(x => x.Id == row.ProductId).Select(x => x.NameAr).SingleAsync(ct);
        var store = await db.StoreLocations.AsNoTracking().Where(x => x.Id == row.StoreId).Select(x => x.NameAr).SingleAsync(ct);
        var unit = await db.UnitDefinitions.AsNoTracking().Where(x => x.Id == row.UnitDefinitionId).Select(x => x.NameAr).SingleAsync(ct);
        return new(row.Id, row.ProductId, product, row.StoreId, store, row.UnitDefinitionId, unit, Format(ReadRational(row.MinimumNumerator, row.MinimumDenominator)),
            row.TargetNumerator is null ? null : Format(ReadRational(row.TargetNumerator, row.TargetDenominator!)), row.UpdatedAtUtc);
    }

    private async Task<InventoryShortageItem> MapManualAsync(InventoryShortage row, CancellationToken ct)
    {
        var products = await db.CatalogProducts.AsNoTracking().Where(x => x.Id == row.ProductId).Select(x => new { x.NameAr }).SingleAsync(ct);
        var storeName = await db.StoreLocations.AsNoTracking().Where(x => x.Id == row.StoreId).Select(x => x.NameAr).SingleAsync(ct);
        var unitName = await db.UnitDefinitions.AsNoTracking().Where(x => x.Id == row.UnitDefinitionId).Select(x => x.NameAr).SingleAsync(ct);
        var supplier = row.PreferredSupplierId.HasValue ? await db.Suppliers.AsNoTracking().Where(x => x.Id == row.PreferredSupplierId).Select(x => x.NameAr).SingleOrDefaultAsync(ct) : null;
        var stock = await inventoryRead.GetSellableQuantityAsync(row.ProductId, row.StoreId, row.UnitDefinitionId, ct);
        var requested = ReadRational(row.RequestedNumerator, row.RequestedDenominator);
        var current = stock.IsKnown ? ExactRational.ParseDecimal(stock.QuantityText!) : ExactRational.Zero;
        var remaining = stock.IsKnown ? PositiveDifference(requested, current) : (ExactRational?)null;
        var status = row.Status == InventoryShortageStatus.Resolved ? "Resolved" : !stock.IsKnown ? "Unknown" : remaining!.Value.IsZero ? "ResolvedByStock" : current.IsZero ? "OutOfStock" : "PartiallyFulfilled";
        var purchaseId = await db.InventoryShortagePurchaseLinks.AsNoTracking().Where(x => x.ShortageId == row.Id).OrderByDescending(x => x.CreatedAtUtc).Select(x => (Guid?)x.PurchaseDocumentId).FirstOrDefaultAsync(ct);
        return new(row.Id, "Manual", row.ProductId, products.NameAr, row.StoreId, storeName, row.UnitDefinitionId, unitName, status, stock.Status,
            stock.QuantityText, null, null, remaining.HasValue ? Format(remaining.Value) : null, Format(requested), remaining.HasValue ? Format(remaining.Value) : null,
            row.PreferredSupplierId, supplier, row.Notes, row.Source.ToString(), row.CreatedAtUtc, purchaseId);
    }

    private static ExactRational ParseNonNegative(string text, string field)
    {
        if (!ExactRational.TryParseDecimal(text, out var value) || value.IsNegative) throw Validation(field, "اكتب كمية صحيحة بصيغة عشرية موجبة أو صفر.");
        return value;
    }
    private static ExactRational ParsePositive(string text, string field)
    {
        var value = ParseNonNegative(text, field);
        if (value.IsZero) throw Validation(field, "الكمية لازم تكون أكبر من صفر.");
        return value;
    }
    private static ExactRational ReadRational(string numerator, string denominator)
        => BigInteger.TryParse(numerator, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)
           && BigInteger.TryParse(denominator, NumberStyles.None, CultureInfo.InvariantCulture, out var d)
           && ExactRational.TryCreate(n, d, out var value) ? value : throw new InvalidOperationException("Stored quantity is not a valid rational.");
    private static ExactRational PositiveDifference(ExactRational requested, ExactRational current)
    { var difference = requested.Subtract(current); return difference.IsNegative ? ExactRational.Zero : difference; }
    private static int Compare(ExactRational left, ExactRational right) => (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);
    private static string Format(ExactRational value) => ExactRational.FormatAuthoritative(value.Numerator.ToString(CultureInfo.InvariantCulture), value.Denominator.ToString(CultureInfo.InvariantCulture), null)!;
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private void Require(string code)
    { if (!currentUser.HasPermission(code)) throw new ApplicationForbiddenException("الصلاحية المطلوبة غير متاحة."); }
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
    private static IReadOnlyDictionary<string, object?> Evidence(params (string Key, object? Value)[] pairs) => pairs.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
}
