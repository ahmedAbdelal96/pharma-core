using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.SystemSettings.Interfaces;

namespace PharmaCore.Api.Modules.ProductsCatalog.Services;

public sealed class ProductOperationsService(
    PharmaCoreDbContext db,
    IAuditService audit,
    ICurrentUserContext currentUser,
    IClock clock,
    IBarcodeLabelConfigReader labelConfig) : IProductOperationsService
{
    private sealed record ResolvedRow(
        BulkPriceRowRequest Input,
        CatalogProduct? Product,
        ProductPackagingDefinition? Packaging,
        ProductPackagingLevel? BaseLevel,
        ProductSalePrice? CurrentBase,
        decimal? NewPrice,
        string? Barcode,
        List<string> Errors,
        List<string> Warnings);

    public async Task<BulkPricePreviewResponse> PreviewBulkPricesAsync(BulkPricePreviewRequest request, CancellationToken cancellationToken = default)
    {
        Require("products.prices.edit");
        var resolved = await ResolveBulkRowsAsync(request.Rows, cancellationToken);
        return MapPreview(resolved);
    }

    public async Task<BulkPriceApplyResponse> ApplyBulkPricesAsync(BulkPriceApplyRequest request, CancellationToken cancellationToken = default)
    {
        Require("products.prices.edit");
        var key = Clean(request.IdempotencyKey) ?? throw Validation("idempotencyKey", "مفتاح عملية تحديث الأسعار مطلوب.");
        var reason = Clean(request.Reason) ?? throw Validation("reason", "سبب تحديث أسعار الجمهور مطلوب.");
        if (request.Rows.Count is < 1 or > 1000) throw Validation("rows", "اختار من صنف إلى 1000 صنف في التحديث الواحد.");
        var fingerprint = Fingerprint(request, reason);

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({$"bulk-price:{key}"}, 0))", cancellationToken);
        var existing = await db.ProductPriceBulkBatches.AsNoTracking().SingleOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);
        if (existing is not null)
        {
            if (existing.RequestFingerprint != fingerprint)
                throw new ApplicationConflictException("مفتاح تحديث الأسعار مستخدم بطلب مختلف؛ استخدم مفتاحًا جديدًا.");
            await tx.CommitAsync(cancellationToken);
            var replay = JsonSerializer.Deserialize<BulkPriceApplyResponse>(existing.ResultJson)
                ?? throw new ApplicationDataIntegrityException("نتيجة تحديث الأسعار السابقة غير قابلة للقراءة.");
            return replay with { WasReplay = true };
        }

        var resolved = await ResolveBulkRowsAsync(request.Rows, cancellationToken, tracked: true);
        var preview = MapPreview(resolved);
        if (preview.ErrorCount > 0)
        {
            var first = preview.Rows.First(x => !x.IsValid);
            throw new ApplicationConflictException($"لم يتم تطبيق أي سعر. سطر {first.RowNumber}: {string.Join(" ", first.Errors)} راجع المعاينة وصحح السطور.");
        }
        foreach (var row in resolved)
        {
            if (row.Input.ExpectedCurrentBasePriceId.HasValue && row.Input.ExpectedCurrentBasePriceId != row.CurrentBase?.Id)
                throw new ApplicationConflictException($"سعر «{row.Product!.NameAr}» اتغير بعد المعاينة؛ اعمل معاينة جديدة قبل التطبيق. لم يتم تطبيق أي سعر.");
            if (!row.Input.ExpectedCurrentBasePriceId.HasValue && row.CurrentBase is not null && row.Input.ProductId.HasValue)
                throw new ApplicationConflictException($"اعمل معاينة جديدة لسعر «{row.Product!.NameAr}» قبل التطبيق؛ المعاينة هي اللي بتثبت السعر الحالي. لم يتم تطبيق أي سعر.");
        }

        var now = clock.UtcNow;
        var batch = new ProductPriceBulkBatch
        {
            Id = Guid.NewGuid(), IdempotencyKey = key, RequestFingerprint = fingerprint, Reason = reason,
            ChangedCount = preview.ChangedCount, UnchangedCount = preview.UnchangedCount,
            ResultJson = "{}", CreatedByUserId = currentUser.UserId!.Value, CreatedAtUtc = now
        };
        db.ProductPriceBulkBatches.Add(batch);
        var labelIds = new List<Guid>();
        var warnings = new List<string>();
        foreach (var row in resolved.Where(x => x.CurrentBase?.Price != x.NewPrice))
        {
            var product = row.Product!;
            var packaging = row.Packaging!;
            var baseLevel = row.BaseLevel!;
            var active = await db.ProductSalePrices
                .Where(x => x.CatalogProductId == product.Id && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
                .ToListAsync(cancellationToken);
            foreach (var old in active.Where(x => x.UnitDefinitionId == baseLevel.UnitDefinitionId))
            {
                old.Status = SalePriceStatus.Retired;
                old.EffectiveToUtc = now;
            }
            var newBase = new ProductSalePrice
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = baseLevel.UnitDefinitionId,
                Price = row.NewPrice!.Value, PriceKind = SalePriceKind.Base, Currency = "EGP",
                Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedByUserId = currentUser.UserId,
                CreatedAtUtc = now, CatalogProduct = product, UnitDefinition = baseLevel.UnitDefinition
            };
            db.ProductSalePrices.Add(newBase);
            foreach (var smaller in packaging.Levels.Where(x => x.LevelOrder > 1 && x.Sellable).OrderBy(x => x.LevelOrder))
            {
                var existingPrice = active.FirstOrDefault(x => x.UnitDefinitionId == smaller.UnitDefinitionId);
                if (existingPrice is { PriceKind: SalePriceKind.ManualFixed })
                {
                    if (ProductPricingCalculator.ManualFixedWarning(smaller.UnitDefinition.NameAr, existingPrice.Price, row.NewPrice.Value, smaller.UnitsPerReferenceUnit) is { } warning)
                        warnings.Add($"{product.NameAr}: {warning}");
                    continue;
                }
                if (existingPrice is not null) { existingPrice.Status = SalePriceStatus.Retired; existingPrice.EffectiveToUtc = now; }
                db.ProductSalePrices.Add(new ProductSalePrice
                {
                    Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = smaller.UnitDefinitionId,
                    Price = ProductPricingCalculator.ToStoredDecimal(ProductPricingCalculator.DerivedUnitPrice(row.NewPrice.Value, smaller.UnitsPerReferenceUnit)),
                    PriceKind = SalePriceKind.Derived, BaseUnitDefinitionId = baseLevel.UnitDefinitionId, Currency = "EGP",
                    Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedByUserId = currentUser.UserId,
                    CreatedAtUtc = now, CatalogProduct = product, UnitDefinition = smaller.UnitDefinition
                });
            }
            var label = await CreateLabelItemAsync(product, baseLevel.UnitDefinition, newBase, 1, null, null,
                "BulkPrice", batch.Id.ToString(), cancellationToken);
            labelIds.Add(label.Id);
            audit.Record(new AuditEventData("PRODUCT_SALE_PRICE_CREATED", "products", "bulk_price_update", "SUCCESS",
                ActorUserId: currentUser.UserId, ResourceType: "catalog_product", ResourceId: product.Id.ToString(), Reason: reason,
                Before: AuditEvidence.Fields(("publicPriceText", row.CurrentBase?.Price.ToString("0.####", CultureInfo.InvariantCulture))),
                After: AuditEvidence.Fields(("publicPriceText", row.NewPrice.Value.ToString("0.####", CultureInfo.InvariantCulture)), ("batchId", batch.Id), ("labelQueueItemId", label.Id))));
        }
        var response = new BulkPriceApplyResponse(batch.Id, preview.ChangedCount, preview.UnchangedCount, labelIds, warnings, false);
        batch.ResultJson = JsonSerializer.Serialize(response);
        audit.Record(new AuditEventData("PRODUCT_PRICES_BULK_APPLIED", "products", "bulk_price_apply", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: "product_price_bulk_batch", ResourceId: batch.Id.ToString(), Reason: reason,
            After: AuditEvidence.Fields(("changedCount", preview.ChangedCount), ("unchangedCount", preview.UnchangedCount), ("labelCount", labelIds.Count))));
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return response;
    }

    public async Task<PagedResult<ProductLabelQueueItemResponse>> QueryLabelQueueAsync(string? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Require("products.barcode.manage");
        var pageRequest = new PageRequest(page, Math.Clamp(pageSize, 1, 100));
        var query = db.ProductLabelPrintQueueItems.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ProductLabelQueueStatus>(status, true, out var parsed))
                throw Validation("status", "حالة قائمة الليبل غير صالحة.");
            query = query.Where(x => x.Status == parsed);
        }
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(x => x.Status).ThenBy(x => x.CreatedAtUtc).ThenBy(x => x.Id)
            .Skip(pageRequest.Skip).Take(pageRequest.PageSize).ToListAsync(cancellationToken);
        var identity = await labelConfig.ReadAsync(cancellationToken);
        var productIds = rows.Select(x => x.CatalogProductId).Distinct().ToArray();
        var unitIds = rows.Select(x => x.UnitDefinitionId).Distinct().ToArray();
        var products = productIds.Length == 0 ? new Dictionary<Guid, CatalogProduct>() : await db.CatalogProducts.AsNoTracking()
            .Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var units = unitIds.Length == 0 ? new Dictionary<Guid, UnitDefinition>() : await db.UnitDefinitions.AsNoTracking()
            .Where(x => unitIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var items = rows.Select(row => MapLabel(row, products.GetValueOrDefault(row.CatalogProductId), units.GetValueOrDefault(row.UnitDefinitionId), identity)).ToList();
        return new PagedResult<ProductLabelQueueItemResponse>(items, pageRequest.Page, pageRequest.PageSize, total);
    }

    public async Task<ProductLabelQueueItemResponse> EnqueueLabelAsync(EnqueueLabelRequest request, CancellationToken cancellationToken = default)
        => (await EnqueueLabelsAsync([request], cancellationToken))[0];

    public async Task<IReadOnlyList<ProductLabelQueueItemResponse>> EnqueueLabelsAsync(IReadOnlyList<EnqueueLabelRequest> requests, CancellationToken cancellationToken = default)
    {
        Require("products.barcode.manage");
        if (requests.Count is < 1 or > 1000) throw Validation("items", "اختار من ليبل إلى 1000 ليبل.");
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var created = new List<ProductLabelPrintQueueItem>();
        foreach (var request in requests)
        {
            if (request.Quantity is < 1 or > 1000) throw Validation("quantity", "عدد الليبل لازم يكون من 1 إلى 1000.");
            var product = await db.CatalogProducts.SingleOrDefaultAsync(x => x.Id == request.ProductId, cancellationToken)
                ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
            var packaging = await LoadApprovedPackagingAsync(product.Id, cancellationToken, tracked: true)
                ?? throw new ApplicationBlockedException("الصنف لا يملك وحدات معتمدة لطباعة الليبل.", ["PRODUCT-PACKAGING-APPROVAL"]);
            var level = request.UnitDefinitionId.HasValue
                ? packaging.Levels.SingleOrDefault(x => x.UnitDefinitionId == request.UnitDefinitionId.Value && x.Sellable)
                : packaging.Levels.OrderBy(x => x.LevelOrder).FirstOrDefault(x => x.Sellable);
            if (level is null) throw Validation("unitDefinitionId", "اختار وحدة بيع معتمدة لليبل.");
            var now = clock.UtcNow;
            var price = await db.ProductSalePrices.AsNoTracking()
                .Where(x => x.CatalogProductId == product.Id && x.UnitDefinitionId == level.UnitDefinitionId
                    && x.Status == SalePriceStatus.Active && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now))
                .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefaultAsync(cancellationToken)
                ?? throw new ApplicationBlockedException("لا يوجد سعر بيع ساري للوحدة دي؛ حدد السعر قبل طباعة الليبل.", ["PRODUCT-PRICE-MISSING"]);
            var source = Clean(request.Source) ?? "Manual";
            if (source is not ("Manual" or "Purchase")) throw Validation("source", "مصدر الليبل اليدوي غير صالح.");
            var sourceReference = Clean(request.SourceReferenceId);
            ProductLabelPrintQueueItem? existing = null;
            if (sourceReference is not null)
            {
                existing = await db.ProductLabelPrintQueueItems.SingleOrDefaultAsync(x => x.Status == ProductLabelQueueStatus.Pending
                    && x.CatalogProductId == product.Id && x.ProductSalePriceId == price.Id && x.Source == source
                    && x.SourceReferenceId == sourceReference, cancellationToken);
            }
            if (existing is not null)
            {
                existing.Quantity = Math.Min(1000, Math.Max(existing.Quantity, request.Quantity));
                existing.ExpiryDateSnapshot = request.ExpiryDate ?? existing.ExpiryDateSnapshot;
                existing.BatchReferenceSnapshot = Clean(request.BatchReference) ?? existing.BatchReferenceSnapshot;
                existing.ItemCodeSnapshot ??= await ProductLabelCodes.ResolveItemCodeAsync(db, product, cancellationToken);
                if (source == "Purchase" && existing.SupplierCodeSnapshot is null)
                {
                    var known = await ProductLabelCodes.ResolveSupplierAsync(db, request.SupplierId, cancellationToken);
                    existing.SupplierIdSnapshot = known.SupplierId;
                    existing.SupplierCodeSnapshot = known.SupplierCode;
                }
                created.Add(existing);
                continue;
            }
            var item = await CreateLabelItemAsync(product, level.UnitDefinition, price, request.Quantity,
                request.ExpiryDate, Clean(request.BatchReference), source, sourceReference, cancellationToken,
                source == "Purchase" ? request.SupplierId : null);
            created.Add(item);
            audit.Record(new AuditEventData("PRODUCT_LABEL_QUEUED", "products", "label_queue_add", "SUCCESS",
                ActorUserId: currentUser.UserId, ResourceType: "product_label_queue_item", ResourceId: item.Id.ToString(),
                After: AuditEvidence.Fields(("productId", product.Id), ("unitDefinitionId", level.UnitDefinitionId), ("quantity", request.Quantity), ("source", source))));
        }
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        var identity = await labelConfig.ReadAsync(cancellationToken);
        var result = new List<ProductLabelQueueItemResponse>();
        foreach (var item in created)
        {
            var product = await db.CatalogProducts.AsNoTracking().SingleAsync(x => x.Id == item.CatalogProductId, cancellationToken);
            var unit = await db.UnitDefinitions.AsNoTracking().SingleAsync(x => x.Id == item.UnitDefinitionId, cancellationToken);
            result.Add(MapLabel(item, product, unit, identity));
        }
        return result;
    }

    public Task<int> MarkLabelsPrintedAsync(LabelQueueActionRequest request, CancellationToken cancellationToken = default)
        => ChangeLabelStatusAsync(request, ProductLabelQueueStatus.Printed, cancellationToken);

    public Task<int> CancelLabelsAsync(LabelQueueActionRequest request, CancellationToken cancellationToken = default)
        => ChangeLabelStatusAsync(request, ProductLabelQueueStatus.Cancelled, cancellationToken);

    private async Task<int> ChangeLabelStatusAsync(LabelQueueActionRequest request, ProductLabelQueueStatus status, CancellationToken ct)
    {
        Require("products.barcode.manage");
        var ids = request.Ids.Distinct().ToArray();
        if (ids.Length is < 1 or > 1000) throw Validation("ids", "اختار من ليبل إلى 1000 ليبل.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var rows = await db.ProductLabelPrintQueueItems.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
        if (rows.Count != ids.Length) throw new ApplicationNotFoundException("في ليبل مختار غير موجود؛ حدّث القائمة.");
        var now = clock.UtcNow;
        var changed = 0;
        foreach (var row in rows)
        {
            if (row.Status == status) continue;
            if (row.Status == ProductLabelQueueStatus.Cancelled)
                throw new ApplicationConflictException("في ليبل ملغي مختار؛ حدّث القائمة واختار الليبل المنتظر فقط.");
            if (status == ProductLabelQueueStatus.Cancelled && row.Status == ProductLabelQueueStatus.Printed)
                throw new ApplicationConflictException("الليبل ده اتطبع بالفعل ومش هيتلغي؛ لو الطباعة باظت اطبعه تاني من حالة اتطبع.");
            row.Status = status;
            if (status == ProductLabelQueueStatus.Printed) { row.PrintedByUserId = currentUser.UserId; row.PrintedAtUtc = now; }
            else { row.CancelledByUserId = currentUser.UserId; row.CancelledAtUtc = now; }
            changed++;
            audit.Record(new AuditEventData(status == ProductLabelQueueStatus.Printed ? "PRODUCT_LABEL_PRINTED" : "PRODUCT_LABEL_CANCELLED",
                "products", status == ProductLabelQueueStatus.Printed ? "label_printed" : "label_cancelled", "SUCCESS",
                ActorUserId: currentUser.UserId, ResourceType: "product_label_queue_item", ResourceId: row.Id.ToString(),
                After: AuditEvidence.Fields(("productId", row.CatalogProductId), ("quantity", row.Quantity))));
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return changed;
    }

    public async Task<ProductAlternativeDataResponse> GetAlternativeDataAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        Require("products.catalog.view");
        var product = await db.CatalogProducts.AsNoTracking().Include(x => x.ActiveIngredients)
            .SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var token = await db.CatalogProducts.AsNoTracking().Where(x => x.Id == productId)
            .Select(x => EF.Property<uint>(x, "xmin")).SingleAsync(cancellationToken);
        return MapAlternativeData(product, token);
    }

    public async Task<ProductAlternativeDataResponse> UpdateAlternativeDataAsync(Guid productId, UpdateAlternativeDataRequest request, CancellationToken cancellationToken = default)
    {
        Require("products.edit");
        var form = Clean(request.DosageFormCode);
        if (form is not null && !AlternativeMatching.DosageForms.ContainsKey(form))
            throw Validation("dosageFormCode", "اختار الشكل الدوائي من القائمة المعتمدة.");
        var ingredients = new List<(ActiveIngredientRequest Input, decimal? Strength, string Normalized, string MatchKey, string StrengthText)>();
        foreach (var input in request.Ingredients)
        {
            var name = Clean(input.IngredientName) ?? throw Validation("ingredients", "اسم المادة الفعالة مطلوب.");
            decimal? strength = null;
            if (!string.IsNullOrWhiteSpace(input.StrengthValueText))
            {
                if (!decimal.TryParse(input.StrengthValueText.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed)
                    || parsed <= 0 || decimal.Round(parsed, 6, MidpointRounding.AwayFromZero) != parsed)
                    throw Validation("ingredients", $"تركيز «{name}» لازم يكون رقمًا موجبًا حتى 6 خانات عشرية.");
                strength = parsed;
            }
            var unit = Clean(input.StrengthUnitCode)?.ToLowerInvariant();
            if (request.Documented && !AlternativeMatching.TryCanonicalStrength(strength, unit, out _, out _))
                throw Validation("ingredients", $"عشان توثق بدائل «{name}» لازم التركيز ووحدته يكونوا واضحين (mg أو g أو mcg أو ml أو iu أو %).");
            var strengthText = Clean(input.StrengthText)
                ?? (strength.HasValue ? $"{strength.Value.ToString("0.######", CultureInfo.InvariantCulture)} {unit}" : "تركيز غير موثق");
            ingredients.Add((input, strength, AlternativeMatching.NormalizeIngredient(name),
                AlternativeMatching.MatchKey(name, strength, unit), strengthText));
        }
        if (ingredients.GroupBy(x => x.MatchKey).Any(x => x.Count() > 1))
            throw Validation("ingredients", "المادة الفعالة بنفس التركيز مكررة.");
        if (request.Documented && (form is null || ingredients.Count == 0))
            throw Validation("documented", "التوثيق يحتاج مادة فعالة وتركيز وشكل دوائي؛ الاسم العلمي المرشح لوحده لا يكفي.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var product = await db.CatalogProducts.Include(x => x.ActiveIngredients)
            .SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        if (request.ConcurrencyToken.HasValue)
            db.Entry(product).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken.Value;
        var before = AuditEvidence.Fields(("dosageFormCode", product.DosageFormCode), ("status", product.AlternativeDataStatus.ToString()),
            ("ingredients", string.Join(";", product.ActiveIngredients.Select(x => x.MatchKey).OrderBy(x => x))));
        var now = clock.UtcNow;
        db.ProductActiveIngredients.RemoveRange(product.ActiveIngredients);
        // Flush deletes before inserts: replacing an ingredient with the same
        // canonical match key would otherwise violate the unique index.
        await db.SaveChangesAsync(cancellationToken);
        product.ActiveIngredients = ingredients.Select(item => new ProductActiveIngredient
        {
            Id = Guid.NewGuid(), CatalogProductId = product.Id, IngredientName = item.Input.IngredientName.Trim(),
            IngredientNormalized = item.Normalized, StrengthValue = item.Strength,
            StrengthUnitCode = Clean(item.Input.StrengthUnitCode)?.ToLowerInvariant(), StrengthText = item.StrengthText,
            MatchKey = item.MatchKey, CreatedAtUtc = now, UpdatedAtUtc = now, CatalogProduct = product
        }).ToList();
        foreach (var ingredient in product.ActiveIngredients) db.ProductActiveIngredients.Add(ingredient);
        product.DosageFormCode = form;
        product.AlternativeDataStatus = request.Documented ? AlternativeDataStatus.Documented : AlternativeDataStatus.Undocumented;
        product.AlternativeDataVerifiedByUserId = request.Documented ? currentUser.UserId : null;
        product.AlternativeDataVerifiedAtUtc = request.Documented ? now : null;
        product.UpdatedByUserId = currentUser.UserId;
        product.UpdatedAtUtc = now;
        audit.Record(new AuditEventData("PRODUCT_ALTERNATIVE_DATA_UPDATED", "products", "alternative_data_edit", "SUCCESS",
            ActorUserId: currentUser.UserId, ResourceType: "catalog_product", ResourceId: product.Id.ToString(), Before: before,
            After: AuditEvidence.Fields(("dosageFormCode", form), ("status", product.AlternativeDataStatus.ToString()),
                ("ingredients", string.Join(";", ingredients.Select(x => x.MatchKey).OrderBy(x => x))))));
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("بيانات الصنف اتغيرت من مستخدم آخر؛ حدّث الصفحة وراجعها."); }
        await tx.CommitAsync(cancellationToken);
        return await GetAlternativeDataAsync(productId, cancellationToken);
    }

    private async Task<List<ResolvedRow>> ResolveBulkRowsAsync(IReadOnlyList<BulkPriceRowRequest> rows, CancellationToken ct, bool tracked = false)
    {
        if (rows.Count is < 1 or > 1000) throw Validation("rows", "اختار من صنف إلى 1000 صنف.");
        var productIds = rows.Where(x => x.ProductId.HasValue).Select(x => x.ProductId!.Value).Distinct().ToArray();
        var barcodes = rows.Where(x => !string.IsNullOrWhiteSpace(x.Barcode)).Select(x => NormalizeIdentifier(x.Barcode!)).Distinct().ToArray();
        var identifiers = barcodes.Length == 0 ? [] : await db.ProductIdentifiers.AsNoTracking()
            .Where(x => barcodes.Contains(x.NormalizedValue) && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION"
                && (x.Kind == "PrintBarcode" || x.Kind == "ProductCode" || x.Kind == "FastCode" || x.Kind == "InternalCode"))
            .ToListAsync(ct);
        var resolvedIds = productIds.Concat(identifiers.Select(x => x.CatalogProductId)).Distinct().ToArray();
        var productsQuery = tracked ? db.CatalogProducts.AsQueryable() : db.CatalogProducts.AsNoTracking();
        var products = resolvedIds.Length == 0 ? new Dictionary<Guid, CatalogProduct>() : await productsQuery
            .Where(x => resolvedIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var packagingQuery = tracked ? db.ProductPackagingDefinitions.AsQueryable() : db.ProductPackagingDefinitions.AsNoTracking();
        var packagings = resolvedIds.Length == 0 ? new Dictionary<Guid, ProductPackagingDefinition>() : await packagingQuery
            .Include(x => x.Levels).ThenInclude(x => x.UnitDefinition)
            .Where(x => resolvedIds.Contains(x.CatalogProductId) && x.Status == PackagingDefinitionStatus.Approved)
            .ToDictionaryAsync(x => x.CatalogProductId, ct);
        var activePrices = resolvedIds.Length == 0 ? [] : await db.ProductSalePrices.AsNoTracking()
            .Where(x => resolvedIds.Contains(x.CatalogProductId) && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
            .ToListAsync(ct);
        var barcodeRows = resolvedIds.Length == 0 ? [] : await db.ProductIdentifiers.AsNoTracking()
            .Where(x => resolvedIds.Contains(x.CatalogProductId) && x.Kind == "PrintBarcode" && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
            .OrderBy(x => x.RawValue).ToListAsync(ct);
        var productBarcodes = barcodeRows.GroupBy(x => x.CatalogProductId)
            .ToDictionary(x => x.Key, x => x.First().RawValue);

        var resolved = new List<ResolvedRow>();
        foreach (var (input, index) in rows.Select((row, i) => (row, i)))
        {
            if (input.RowNumber <= 0) input.RowNumber = index + 1;
            var errors = new List<string>();
            var warnings = new List<string>();
            CatalogProduct? product = null;
            if (input.ProductId.HasValue)
            {
                products.TryGetValue(input.ProductId.Value, out product);
                if (product is null) errors.Add("الصنف غير موجود.");
            }
            else if (!string.IsNullOrWhiteSpace(input.Barcode))
            {
                var barcode = input.Barcode.Trim();
                if (barcode[0] is '=' or '+' or '-' or '@') errors.Add("الباركود يبدأ برمز صيغة غير آمن؛ راجع الملف.");
                var matches = identifiers.Where(x => x.NormalizedValue == NormalizeIdentifier(barcode))
                    .Select(x => x.CatalogProductId).Distinct().ToArray();
                if (matches.Length == 0) errors.Add("الباركود غير موجود أو غير معتمد.");
                else if (matches.Length > 1) errors.Add("الباركود مرتبط بأكثر من صنف؛ صلح التكرار قبل تحديث السعر.");
                else products.TryGetValue(matches[0], out product);
            }
            else errors.Add("اختار الصنف أو اكتب الباركود.");

            decimal? newPrice = null;
            if (!decimal.TryParse(input.NewPublicPriceText?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed)
                || parsed <= 0 || decimal.Round(parsed, 4, MidpointRounding.AwayFromZero) != parsed)
                errors.Add("سعر الجمهور الجديد لازم يكون رقمًا موجبًا حتى 4 خانات عشرية، من غير صيغ.");
            else newPrice = parsed;

            ProductPackagingDefinition? packaging = null;
            ProductPackagingLevel? baseLevel = null;
            ProductSalePrice? currentBase = null;
            if (product is not null)
            {
                if (product.Lifecycle != ProductLifecycle.Active) errors.Add("الصنف غير نشط؛ فعّله قبل تحديث سعره.");
                packagings.TryGetValue(product.Id, out packaging);
                baseLevel = packaging?.Levels.OrderBy(x => x.LevelOrder).FirstOrDefault();
                if (packaging is null || baseLevel is null) errors.Add("الصنف لا يملك وحدات معتمدة.");
                else if (!baseLevel.Sellable) errors.Add("الوحدة الكاملة ليست وحدة بيع معتمدة.");
                else
                {
                    currentBase = activePrices.FirstOrDefault(x => x.CatalogProductId == product.Id
                        && x.UnitDefinitionId == baseLevel.UnitDefinitionId && x.PriceKind == SalePriceKind.Base)
                        ?? activePrices.FirstOrDefault(x => x.CatalogProductId == product.Id && x.UnitDefinitionId == baseLevel.UnitDefinitionId);
                    foreach (var smaller in packaging.Levels.Where(x => x.LevelOrder > 1 && x.Sellable))
                    {
                        var manual = activePrices.FirstOrDefault(x => x.CatalogProductId == product.Id
                            && x.UnitDefinitionId == smaller.UnitDefinitionId && x.PriceKind == SalePriceKind.ManualFixed);
                        if (manual is not null && newPrice.HasValue
                            && ProductPricingCalculator.ManualFixedWarning(smaller.UnitDefinition.NameAr, manual.Price, newPrice.Value, smaller.UnitsPerReferenceUnit) is { } warning)
                            warnings.Add(warning);
                    }
                }
            }
            resolved.Add(new ResolvedRow(input, product, packaging, baseLevel, currentBase, newPrice,
                product is null ? Clean(input.Barcode) : productBarcodes.GetValueOrDefault(product.Id) ?? Clean(input.Barcode), errors, warnings));
        }
        foreach (var duplicate in resolved.Where(x => x.Product is not null).GroupBy(x => x.Product!.Id).Where(x => x.Count() > 1))
            foreach (var row in duplicate) row.Errors.Add("الصنف مكرر في نفس التحديث؛ خليه مرة واحدة.");
        return resolved;
    }

    private static BulkPricePreviewResponse MapPreview(IReadOnlyList<ResolvedRow> resolved)
    {
        var rows = resolved.Select(row =>
        {
            var unchanged = row.Errors.Count == 0 && row.CurrentBase is not null && row.NewPrice.HasValue && row.CurrentBase.Price == row.NewPrice.Value;
            return new BulkPricePreviewRow(row.Input.RowNumber, row.Product?.Id, row.Product?.NameAr, row.Barcode,
                row.BaseLevel?.UnitDefinition.NameAr, row.CurrentBase?.Id,
                row.CurrentBase?.Price.ToString("0.####", CultureInfo.InvariantCulture),
                row.NewPrice?.ToString("0.####", CultureInfo.InvariantCulture) ?? row.Input.NewPublicPriceText,
                row.CurrentBase is not null && row.NewPrice.HasValue
                    ? (row.NewPrice.Value - row.CurrentBase.Price).ToString("0.####", CultureInfo.InvariantCulture) : null,
                row.Errors.Count == 0, unchanged, row.Errors.Count == 0 && !unchanged, row.Errors, row.Warnings);
        }).ToList();
        return new BulkPricePreviewResponse(rows, rows.Count(x => x.IsValid), rows.Count(x => x.IsValid && !x.IsUnchanged),
            rows.Count(x => x.IsUnchanged), rows.Count(x => !x.IsValid));
    }

    private async Task<ProductLabelPrintQueueItem> CreateLabelItemAsync(
        CatalogProduct product, UnitDefinition unit, ProductSalePrice price, int quantity,
        DateOnly? expiry, string? batch, string source, string? sourceReference, CancellationToken ct,
        Guid? supplierId = null)
    {
        var identifier = await db.ProductIdentifiers.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id && x.Kind == "PrintBarcode"
                && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
            .OrderBy(x => x.RawValue).FirstOrDefaultAsync(ct);
        var item = new ProductLabelPrintQueueItem
        {
            Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = unit.Id,
            ProductSalePriceId = price.Id, PriceTextSnapshot = price.Price.ToString("0.####", CultureInfo.InvariantCulture),
            BarcodeValueSnapshot = identifier?.RawValue, BarcodeKind = identifier?.Kind,
            ItemCodeSnapshot = await ProductLabelCodes.ResolveItemCodeAsync(db, product, ct),
            SupplierIdSnapshot = (await ProductLabelCodes.ResolveSupplierAsync(db, supplierId, ct)).SupplierId,
            SupplierCodeSnapshot = (await ProductLabelCodes.ResolveSupplierAsync(db, supplierId, ct)).SupplierCode,
            ExpiryDateSnapshot = expiry, BatchReferenceSnapshot = batch, Quantity = quantity,
            Status = ProductLabelQueueStatus.Pending, Source = source, SourceReferenceId = sourceReference,
            CreatedByUserId = currentUser.UserId!.Value, CreatedAtUtc = clock.UtcNow
        };
        db.ProductLabelPrintQueueItems.Add(item);
        return item;
    }

    private async Task<ProductPackagingDefinition?> LoadApprovedPackagingAsync(Guid productId, CancellationToken ct, bool tracked = false)
    {
        var query = db.ProductPackagingDefinitions.Include(x => x.Levels).ThenInclude(x => x.UnitDefinition).AsQueryable();
        if (!tracked) query = query.AsNoTracking();
        return await query.Where(x => x.CatalogProductId == productId && x.Status == PackagingDefinitionStatus.Approved)
            .OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(ct);
    }

    private static ProductLabelQueueItemResponse MapLabel(ProductLabelPrintQueueItem row, CatalogProduct? product,
        UnitDefinition? unit, BarcodeLabelIdentity identity)
    {
        var barcode = row.BarcodeValueSnapshot;
        var printable = !string.IsNullOrWhiteSpace(barcode) && barcode.Length <= 80 && barcode.All(ch => ch is >= '!' and <= '~');
        return new ProductLabelQueueItemResponse(row.Id, row.CatalogProductId, product?.NameAr ?? "صنف غير متاح", product?.NameEn,
            row.UnitDefinitionId, unit?.NameAr ?? "وحدة غير متاحة", row.ProductSalePriceId, row.PriceTextSnapshot,
            barcode, row.BarcodeKind, string.IsNullOrWhiteSpace(barcode), printable, row.ExpiryDateSnapshot,
            row.BatchReferenceSnapshot, row.Quantity, row.Status.ToString(), row.Source, row.SourceReferenceId,
            row.CreatedAtUtc, row.PrintedAtUtc, identity.PharmacyName, identity.PharmacyPhone,
            row.ItemCodeSnapshot, row.SupplierCodeSnapshot, identity.Layout);
    }

    private static ProductAlternativeDataResponse MapAlternativeData(CatalogProduct product, uint token) => new(
        product.Id, product.NameAr, product.ScientificNameCandidate, product.DosageFormCode,
        product.DosageFormCode is not null && AlternativeMatching.DosageForms.TryGetValue(product.DosageFormCode, out var form) ? form : null,
        product.AlternativeDataStatus.ToString(),
        product.ActiveIngredients.OrderBy(x => x.IngredientName).Select(x => new ActiveIngredientResponse(x.Id, x.IngredientName,
            x.StrengthValue?.ToString("0.######", CultureInfo.InvariantCulture), x.StrengthUnitCode, x.StrengthText)).ToList(),
        product.AlternativeDataVerifiedByUserId, product.AlternativeDataVerifiedAtUtc, token);

    private static string Fingerprint(BulkPriceApplyRequest request, string reason)
    {
        var canonical = string.Join("\n", request.Rows.OrderBy(x => x.RowNumber).Select(x =>
            $"{x.RowNumber}|{x.ProductId}|{x.Barcode?.Trim().ToUpperInvariant()}|{x.NewPublicPriceText.Trim()}|{x.ExpectedCurrentBasePriceId}")) + "\n" + reason;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private void Require(string permission)
    {
        if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException();
    }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string NormalizeIdentifier(string value) => value.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();
    private static ApplicationValidationException Validation(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
}
