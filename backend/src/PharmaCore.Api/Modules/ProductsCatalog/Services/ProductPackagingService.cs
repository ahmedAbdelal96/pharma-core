using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.ProductsCatalog.Services;

public sealed class ProductPackagingService(
    PharmaCoreDbContext dbContext,
    IAuditService auditService,
    ICurrentUserContext currentUser,
    IClock clock) : IProductPackagingService, IProductPackagingReader
{
    public async Task<LegacyCatalogReadinessResult> OperationalizeLegacyProductsAsync(
        IReadOnlyList<LegacyCatalogUnitCandidate> units,
        IReadOnlyList<LegacyCatalogProductCandidate> products,
        CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var sourceSystem = await dbContext.CatalogProducts.Where(item => products.Select(candidate => candidate.ProductId).Contains(item.Id)).Select(item => item.LegacySourceSystem).FirstOrDefaultAsync(cancellationToken) ?? "legacy-pharmacy-sqlserver";
        var sourceUnits = units.ToDictionary(item => item.SourceRecordId, StringComparer.Ordinal);
        var existingUnits = await dbContext.UnitDefinitions
            .Where(item => item.LegacySourceSystem == sourceSystem && item.LegacySourceTable == "Product_units" && item.LegacySourceId != null)
            .ToDictionaryAsync(item => item.LegacySourceId!, StringComparer.Ordinal, cancellationToken);
        foreach (var candidate in units)
        {
            if (string.IsNullOrWhiteSpace(candidate.NameAr)) continue;
            if (existingUnits.TryGetValue(candidate.SourceRecordId, out var existing))
            {
                if (existing.LegacyDeletedRaw != candidate.DeletedRaw) existing.LegacyDeletedRaw = candidate.DeletedRaw;
                if (candidate.IsReferenced) existing.Lifecycle = UnitDefinitionLifecycle.Active;
                continue;
            }
            var unit = new UnitDefinition
            {
                Id = Guid.NewGuid(), NameAr = candidate.NameAr.Trim(), NameEn = string.IsNullOrWhiteSpace(candidate.NameEn) ? null : candidate.NameEn.Trim(),
                Lifecycle = candidate.IsReferenced ? UnitDefinitionLifecycle.Active : UnitDefinitionLifecycle.Inactive,
                Provenance = "LEGACY", LegacySourceSystem = sourceSystem, LegacySourceTable = "Product_units",
                LegacySourceId = candidate.SourceRecordId, LegacyDeletedRaw = candidate.DeletedRaw, CreatedAtUtc = now, UpdatedAtUtc = now
            };
            dbContext.UnitDefinitions.Add(unit);
            existingUnits.Add(candidate.SourceRecordId, unit);
        }
        await dbContext.SaveChangesAsync(cancellationToken);

        var productIds = products.Select(item => item.ProductId).Distinct().ToArray();
        var productRows = await dbContext.CatalogProducts.Where(item => productIds.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        var definitionsByProduct = await dbContext.ProductPackagingDefinitions.Include(item => item.Levels)
            .Where(item => productIds.Contains(item.CatalogProductId) && item.Status == PackagingDefinitionStatus.Approved)
            .ToDictionaryAsync(item => item.CatalogProductId, cancellationToken);
        var versionsByProduct = await dbContext.ProductPackagingDefinitions.Where(item => productIds.Contains(item.CatalogProductId))
            .GroupBy(item => item.CatalogProductId).Select(group => new { ProductId = group.Key, Version = group.Max(item => item.VersionNumber) })
            .ToDictionaryAsync(item => item.ProductId, item => item.Version, cancellationToken);
        var activePrices = await dbContext.ProductSalePrices.Where(item => productIds.Contains(item.CatalogProductId) && item.Status == SalePriceStatus.Active && item.EffectiveToUtc == null)
            .ToDictionaryAsync(item => (item.CatalogProductId, item.UnitDefinitionId), cancellationToken);
        var ready = 0; var unresolved = 0; var packagingCount = 0; var priceCount = 0; var secondaryReview = 0;
        var definitionsToSupersede = new List<ProductPackagingDefinition>();
        var definitionsToAdd = new List<ProductPackagingDefinition>();
        var productOperationalChangeCount = 0;
        foreach (var candidate in products)
        {
            if (!productRows.TryGetValue(candidate.ProductId, out var product)) { unresolved++; continue; }
            var previousLifecycle = product.Lifecycle;
            var previousUnitEvidenceStatus = product.UnitEvidenceStatus;
            var previousOperationalStatus = product.LegacyOperationalStatus;
            var previousReviewReason = product.LegacyOperationalReviewReason;
            if (product.UpdatedByUserId.HasValue || product.LegacyOperationalStatus == "MANUAL")
            {
                if (product.Lifecycle == ProductLifecycle.Active) ready++; else unresolved++;
                continue;
            }
            var activeSource = candidate.ActiveRaw == "1" && candidate.DeletedRaw == "1";
            var unitIds = new[] { candidate.Unit1SourceId, candidate.Unit2SourceId, candidate.Unit3SourceId };
            UnitDefinition? baseUnit = null;
            var hasUnit = candidate.Unit1SourceId is not null && sourceUnits.TryGetValue(candidate.Unit1SourceId, out var baseSource) && baseSource.IsApproved
                && existingUnits.TryGetValue(candidate.Unit1SourceId, out baseUnit);
            var baseValid = activeSource && candidate.HasUniqueProductCode && hasUnit && Decimal(candidate.Price1Raw) is > 0;
            if (!baseValid || product.NameAr.Trim().Length == 0)
            {
                product.Lifecycle = ProductLifecycle.Draft;
                product.LegacyOperationalStatus = activeSource ? "REVIEW" : "INACTIVE";
                product.LegacyOperationalReviewReason = !activeSource ? "Legacy lifecycle flags do not establish current active eligibility." : "Missing unique product code, approved base unit, or explicit positive base selling price.";
                unresolved++;
                continue;
            }

            definitionsByProduct.TryGetValue(product.Id, out var existingDefinition);
            if (existingDefinition is not null && existingDefinition.Provenance != "LEGACY_VERIFIED")
            {
                product.LegacyOperationalStatus = "MANUAL";
                product.LegacyOperationalReviewReason = "Existing manually approved packaging is preserved; review product lifecycle and price readiness separately.";
                if (product.Lifecycle == ProductLifecycle.Active) ready++; else unresolved++;
                continue;
            }

            var desiredLevels = new List<(UnitDefinition Unit, decimal Factor, decimal? Price, bool Sellable)>
            {
                (baseUnit!, 1m, Decimal(candidate.Price1Raw), true)
            };
            var secondaryNeedsReview = false;
            var previousUnits = new HashSet<Guid> { baseUnit!.Id };
            var slot2Present = HasUnitSlot(candidate.Unit2SourceId);
            var slot3Present = HasUnitSlot(candidate.Unit3SourceId);
            if (slot2Present)
            {
                if (TrySecondary(2, candidate.Unit2SourceId, candidate.Factor2Raw, candidate.Price2Raw, sourceUnits, existingUnits, out var level2)
                    && !previousUnits.Contains(level2.Unit.Id))
                {
                    desiredLevels.Add(level2);
                    previousUnits.Add(level2.Unit.Id);
                    if (!level2.Price.HasValue) secondaryNeedsReview = true;
                }
                else secondaryNeedsReview = true;
            }
            if (slot3Present)
            {
                if (slot2Present && desiredLevels.Count == 2 && TrySecondary(3, candidate.Unit3SourceId, candidate.Factor3Raw, candidate.Price3Raw, sourceUnits, existingUnits, out var level3)
                    && !previousUnits.Contains(level3.Unit.Id))
                {
                    desiredLevels.Add(level3);
                    if (!level3.Price.HasValue) secondaryNeedsReview = true;
                }
                else secondaryNeedsReview = true;
            }
            if (secondaryNeedsReview) secondaryReview++;

            var definitionChanged = existingDefinition is null || !HasSameLevels(existingDefinition, desiredLevels);
            if (definitionChanged)
            {
                if (existingDefinition is not null)
                {
                    existingDefinition.Status = PackagingDefinitionStatus.Superseded;
                    existingDefinition.EffectiveToUtc = now;
                    existingDefinition.UpdatedByUserId = currentUser.UserId;
                    existingDefinition.UpdatedAtUtc = now;
                    definitionsToSupersede.Add(existingDefinition);
                }
                var definition = new ProductPackagingDefinition
                {
                    Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = versionsByProduct.GetValueOrDefault(product.Id) + 1,
                    Status = PackagingDefinitionStatus.Approved, ValidationStatus = PackagingValidationStatus.Valid, Provenance = "LEGACY_VERIFIED",
                    EffectiveFromUtc = now, ApprovedByUserId = currentUser.UserId, CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId,
                    CreatedAtUtc = now, UpdatedAtUtc = now, ApprovalReason = "Verified source unit IDs, conversion factors, and direct selling prices imported from a read-only legacy backup.",
                    Levels = desiredLevels.Select((level, index) => new ProductPackagingLevel
                    {
                        Id = Guid.NewGuid(), LevelOrder = index + 1, UnitDefinitionId = level.Unit.Id, UnitsPerReferenceUnit = level.Factor,
                        Sellable = level.Sellable, Purchasable = false, SourceEvidenceStatus = level.Price.HasValue ? "LEGACY_FACTOR_PRICE_VERIFIED" : "LEGACY_FACTOR_PRICE_REVIEW"
                    }).ToList()
                };
                definitionsToAdd.Add(definition);
                definitionsByProduct[product.Id] = definition;
                versionsByProduct[product.Id] = definition.VersionNumber;
            }

            foreach (var level in desiredLevels.Where(item => item.Sellable && item.Price.HasValue))
            {
                if (activePrices.ContainsKey((product.Id, level.Unit.Id))) continue;
                var activePrice = new ProductSalePrice { Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = level.Unit.Id, Price = level.Price!.Value, Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now, CreatedAtUtc = now, CreatedByUserId = currentUser.UserId };
                dbContext.ProductSalePrices.Add(activePrice);
                activePrices.Add((product.Id, level.Unit.Id), activePrice);
                priceCount++;
            }

            product.Lifecycle = ProductLifecycle.Active;
            product.UnitEvidenceStatus = UnitEvidenceStatus.Approved;
            product.LegacyOperationalStatus = "READY";
            product.LegacyOperationalReviewReason = secondaryNeedsReview ? "Primary unit and price are ready; a secondary source unit, factor, or explicit price requires review." : null;
            if (product.Lifecycle != previousLifecycle || product.UnitEvidenceStatus != previousUnitEvidenceStatus
                || product.LegacyOperationalStatus != previousOperationalStatus || product.LegacyOperationalReviewReason != previousReviewReason)
                productOperationalChangeCount++;
            ready++;
        }
        if (definitionsToSupersede.Count > 0) await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ProductPackagingDefinitions.AddRange(definitionsToAdd);
        await dbContext.SaveChangesAsync(cancellationToken);
        var operationalChangeCount = definitionsToAdd.Count + priceCount + productOperationalChangeCount;
        packagingCount = await dbContext.ProductPackagingDefinitions.CountAsync(item => productIds.Contains(item.CatalogProductId) && item.Status == PackagingDefinitionStatus.Approved, cancellationToken);
        priceCount = await dbContext.ProductSalePrices.CountAsync(item => productIds.Contains(item.CatalogProductId) && item.Status == SalePriceStatus.Active && item.EffectiveFromUtc <= now && (item.EffectiveToUtc == null || item.EffectiveToUtc > now), cancellationToken);
        return new LegacyCatalogReadinessResult(ready, unresolved, packagingCount, priceCount, existingUnits.Count, secondaryReview, 0, products.Count(item => item.UsesEnglishNameFallback), operationalChangeCount);
    }

    private static bool TrySecondary(int levelOrder, string? sourceUnitId, string? factorRaw, string? priceRaw,
        IReadOnlyDictionary<string, LegacyCatalogUnitCandidate> sourceUnits, IReadOnlyDictionary<string, UnitDefinition> targetUnits,
        out (UnitDefinition Unit, decimal Factor, decimal? Price, bool Sellable) level)
    {
        level = default;
        if (!HasUnitSlot(sourceUnitId) || !decimal.TryParse(factorRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var factor) || factor <= 0
            || !sourceUnits.TryGetValue(sourceUnitId!, out var sourceUnit) || !sourceUnit.IsApproved
            || !targetUnits.TryGetValue(sourceUnitId!, out var unit) || unit.Lifecycle != UnitDefinitionLifecycle.Active) return false;
        var price = Decimal(priceRaw);
        level = (unit, factor, price is > 0 ? price : null, price is > 0);
        return true;
    }

    private static bool HasSameLevels(ProductPackagingDefinition definition, IReadOnlyList<(UnitDefinition Unit, decimal Factor, decimal? Price, bool Sellable)> levels)
    {
        var existing = definition.Levels.OrderBy(item => item.LevelOrder).ToArray();
        return existing.Length == levels.Count && existing.Select((item, index) => item.LevelOrder == index + 1
            && item.UnitDefinitionId == levels[index].Unit.Id && item.UnitsPerReferenceUnit == levels[index].Factor
            && item.Sellable == levels[index].Sellable && !item.Purchasable).All(item => item);
    }

    private static bool HasUnitSlot(string? sourceUnitId) => !string.IsNullOrWhiteSpace(sourceUnitId) && !string.Equals(sourceUnitId.Trim(), "0", StringComparison.Ordinal);
    private static decimal? Decimal(string? raw) => decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
    public async Task<PagedResult<UnitDefinitionResponse>> QueryUnitsAsync(QueryUnitDefinitionsRequest request, CancellationToken cancellationToken = default)
    {
        var query = dbContext.UnitDefinitions.AsNoTracking();
        var search = Clean(request.Search);
        if (search is not null) query = query.Where(item => EF.Functions.ILike(item.NameAr, $"%{search}%") || (item.NameEn != null && EF.Functions.ILike(item.NameEn, $"%{search}%")) || (item.Code != null && EF.Functions.ILike(item.Code, $"%{search}%")));
        if (request.Lifecycle.HasValue) query = query.Where(item => item.Lifecycle == request.Lifecycle.Value);
        var page = new PageRequest(request.Page, request.PageSize);
        var total = await query.CountAsync(cancellationToken);
        var canViewLegacyEvidence = CanViewLegacyEvidence();
        var units = await query.OrderBy(item => item.NameAr).ThenBy(item => item.Id).Skip(page.Skip).Take(page.PageSize)
            .Select(item => new UnitDefinitionResponse(item.Id, item.NameAr, item.NameEn, item.Code, item.Lifecycle, item.Provenance,
                canViewLegacyEvidence ? item.LegacySourceId : null, EF.Property<uint>(item, "xmin")))
            .ToListAsync(cancellationToken);
        return new PagedResult<UnitDefinitionResponse>(units, page.Page, page.PageSize, total);
    }

    public async Task<UnitDefinitionResponse> CreateUnitAsync(CreateUnitDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePermission("products.packaging.edit");
        var name = Clean(request.NameAr) ?? throw new ApplicationValidationException(new Dictionary<string, string[]> { ["nameAr"] = ["اسم الوحدة بالعربية مطلوب."] });
        var code = Clean(request.Code);
        if (code is not null && await dbContext.UnitDefinitions.AnyAsync(item => item.Code == code, cancellationToken)) throw new ApplicationConflictException("كود الوحدة مستخدم بالفعل.");
        var now = clock.UtcNow;
        var unit = new UnitDefinition { Id = Guid.NewGuid(), NameAr = name, NameEn = Clean(request.NameEn), Code = code, Lifecycle = UnitDefinitionLifecycle.Active, Provenance = "MODERN", CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        dbContext.UnitDefinitions.Add(unit);
        auditService.Record(new AuditEventData("PRODUCT_UNIT_CREATED", "products", "packaging_unit_create", "SUCCESS", ResourceType: "unit_definition", ResourceId: unit.Id.ToString(), After: SafeUnit(unit)));
        await dbContext.SaveChangesAsync(cancellationToken);
        return MapUnit(unit, dbContext.Entry(unit).Property<uint>("xmin").CurrentValue);
    }

    public async Task<UnitDefinitionResponse> UpdateUnitAsync(Guid unitId, UpdateUnitDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePermission("products.packaging.edit");
        var unit = await dbContext.UnitDefinitions.SingleOrDefaultAsync(item => item.Id == unitId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الوحدة غير موجودة.");
        var name = Clean(request.NameAr) ?? throw new ApplicationValidationException(new Dictionary<string, string[]> { ["nameAr"] = ["اسم الوحدة بالعربية مطلوب."] });
        var before = SafeUnit(unit);
        dbContext.Entry(unit).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        unit.NameAr = name;
        unit.NameEn = Clean(request.NameEn);
        if (request.Reactivate) unit.Lifecycle = UnitDefinitionLifecycle.Active;
        unit.UpdatedByUserId = currentUser.UserId;
        unit.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("PRODUCT_UNIT_UPDATED", "products", "packaging_unit_update", "SUCCESS", ResourceType: "unit_definition", ResourceId: unit.Id.ToString(), Before: before, After: SafeUnit(unit)));
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ApplicationConflictException("الوحدة اتعدلت من مستخدم تاني. حدّث الصفحة وحاول تاني.");
        }
        return MapUnit(unit, dbContext.Entry(unit).Property<uint>("xmin").CurrentValue);
    }

    public async Task<UnitDefinitionResponse> DeactivateUnitAsync(Guid unitId, uint concurrencyToken, CancellationToken cancellationToken = default)
    {
        EnsurePermission("products.packaging.edit");
        var unit = await dbContext.UnitDefinitions.SingleOrDefaultAsync(item => item.Id == unitId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الوحدة غير موجودة.");
        if (unit.Lifecycle == UnitDefinitionLifecycle.Inactive) return MapUnit(unit, dbContext.Entry(unit).Property<uint>("xmin").CurrentValue);
        if (await dbContext.ProductPackagingLevels.AnyAsync(level => level.UnitDefinitionId == unitId && level.ProductPackagingDefinition.Status == PackagingDefinitionStatus.Approved, cancellationToken)
            || await dbContext.ProductSalePrices.AnyAsync(price => price.UnitDefinitionId == unitId && price.Status == SalePriceStatus.Active && price.EffectiveToUtc == null, cancellationToken)
            || await dbContext.StockIdentities.AnyAsync(identity => identity.UnitDefinitionId == unitId, cancellationToken))
            throw new ApplicationConflictException("الوحدة مستخدمة في عبوة أو سعر أو رصيد مخزون. عدّل الأصناف المرتبطة الأول، وبعدها احذفها من الاختيارات.");
        var before = SafeUnit(unit);
        dbContext.Entry(unit).Property<uint>("xmin").OriginalValue = concurrencyToken;
        unit.Lifecycle = UnitDefinitionLifecycle.Inactive;
        unit.UpdatedByUserId = currentUser.UserId;
        unit.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData("PRODUCT_UNIT_DEACTIVATED", "products", "packaging_unit_deactivate", "SUCCESS", ResourceType: "unit_definition", ResourceId: unit.Id.ToString(), Before: before, After: SafeUnit(unit)));
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ApplicationConflictException("الوحدة اتعدلت من مستخدم تاني. حدّث الصفحة وحاول تاني.");
        }
        return MapUnit(unit, dbContext.Entry(unit).Property<uint>("xmin").CurrentValue);
    }

    public async Task<PagedResult<ProductPackagingHistoryItemResponse>> QueryHistoryAsync(Guid productId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var page = new PageRequest(pageNumber, pageSize);
        var query = dbContext.ProductPackagingDefinitions.AsNoTracking().Where(item => item.CatalogProductId == productId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.VersionNumber).Skip(page.Skip).Take(page.PageSize).Select(item => new ProductPackagingHistoryItemResponse(item.Id, item.VersionNumber, item.Status, item.ValidationStatus, item.EffectiveFromUtc, item.EffectiveToUtc, item.CreatedAtUtc, item.ApprovedByUserId)).ToListAsync(cancellationToken);
        return new PagedResult<ProductPackagingHistoryItemResponse>(items, page.Page, page.PageSize, total);
    }

    public async Task<ProductPackagingDefinitionResponse> GetAsync(Guid productId, Guid? definitionId = null, CancellationToken cancellationToken = default)
    {
        var query = dbContext.ProductPackagingDefinitions.AsNoTracking().Where(item => item.CatalogProductId == productId).Include(item => item.Levels).ThenInclude(item => item.UnitDefinition);
        var definition = definitionId.HasValue ? await query.SingleOrDefaultAsync(item => item.Id == definitionId.Value, cancellationToken) : await query.OrderByDescending(item => item.Status == PackagingDefinitionStatus.Approved).ThenByDescending(item => item.VersionNumber).FirstOrDefaultAsync(cancellationToken);
        if (definition is null) throw new ApplicationNotFoundException("لا توجد تعريفات عبوة للصنف حتى الآن.");
        var concurrencyToken = (await dbContext.ProductPackagingDefinitions.AsNoTracking()
            .Where(item => item.Id == definition.Id)
            .Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") })
            .SingleAsync(cancellationToken)).Token;
        return MapDefinition(definition, ValidateLevels(definition.Levels), concurrencyToken);
    }

    public async Task<ProductPackagingDefinitionResponse> CreateDraftAsync(Guid productId, CreatePackagingDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePermission("products.packaging.edit");
        _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var units = await ValidateRequestedLevelsAsync(request.Levels, cancellationToken);
        var validation = ValidateLevels(request.Levels, units);
        if (validation.Status == PackagingValidationStatus.Invalid) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = validation.Errors.ToArray() });
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var version = (await dbContext.ProductPackagingDefinitions.Where(item => item.CatalogProductId == productId).Select(item => (int?)item.VersionNumber).MaxAsync(cancellationToken) ?? 0) + 1;
        var now = clock.UtcNow;
        var definition = new ProductPackagingDefinition { Id = Guid.NewGuid(), CatalogProductId = productId, VersionNumber = version, Status = PackagingDefinitionStatus.Draft, ValidationStatus = validation.Status, Provenance = "MODERN", CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId, CreatedAtUtc = now, UpdatedAtUtc = now };
        definition.Levels = request.Levels.OrderBy(item => item.LevelOrder).Select(item => new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = definition.Id, UnitDefinitionId = item.UnitDefinitionId, LevelOrder = item.LevelOrder, UnitsPerReferenceUnit = item.UnitsPerReferenceUnit, Sellable = item.Sellable, Purchasable = item.Purchasable, SourceEvidenceStatus = "MODERN_EXPLICIT" }).ToList();
        dbContext.ProductPackagingDefinitions.Add(definition);
        auditService.Record(new AuditEventData("PRODUCT_PACKAGING_DRAFT_CREATED", "products", "packaging_draft_create", "SUCCESS", ResourceType: "product_packaging_definition", ResourceId: definition.Id.ToString(), Reason: Clean(request.Reason), After: SafeDefinition(definition, request.Levels, units)));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(productId, definition.Id, cancellationToken);
    }

    public async Task<ProductPackagingDefinitionResponse> ApproveAsync(Guid productId, Guid definitionId, ApprovePackagingDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        EnsurePermission("products.packaging.approve");
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reason"] = ["سبب اعتماد العبوة مطلوب."] });
        var definition = await dbContext.ProductPackagingDefinitions.Include(item => item.Levels).ThenInclude(item => item.UnitDefinition).SingleOrDefaultAsync(item => item.Id == definitionId && item.CatalogProductId == productId, cancellationToken) ?? throw new ApplicationNotFoundException("تعريف العبوة غير موجود.");
        if (definition.Status != PackagingDefinitionStatus.Draft) throw new ApplicationConflictException("لا يمكن اعتماد تعريف عبوة غير موجود في حالة مسودة.");
        var validation = ValidateLevels(definition.Levels);
        if (validation.Status != PackagingValidationStatus.Valid) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = validation.Errors.Count > 0 ? validation.Errors.ToArray() : ["تعريف العبوة يحتاج مراجعة قبل الاعتماد."] });
        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            dbContext.Entry(definition).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
            var product = await dbContext.CatalogProducts.SingleAsync(item => item.Id == productId, cancellationToken);
            var previous = await dbContext.ProductPackagingDefinitions.Where(item => item.CatalogProductId == productId && item.Status == PackagingDefinitionStatus.Approved && item.Id != definitionId).ToListAsync(cancellationToken);
            var before = SafeDefinition(definition, definition.Levels, definition.Levels.Select(item => item.UnitDefinition));
            foreach (var item in previous) { item.Status = PackagingDefinitionStatus.Superseded; item.EffectiveToUtc = clock.UtcNow; item.UpdatedAtUtc = clock.UtcNow; }
            // The partial unique index permits one approved version only. Persist the
            // supersession before promoting the new draft so PostgreSQL never has to
            // evaluate two Approved rows in one SaveChanges batch.
            await SaveWithConcurrencyAsync(cancellationToken);
            definition.Status = PackagingDefinitionStatus.Approved;
            definition.ValidationStatus = PackagingValidationStatus.Valid;
            definition.EffectiveFromUtc = clock.UtcNow;
            definition.ApprovedByUserId = currentUser.UserId;
            definition.UpdatedByUserId = currentUser.UserId;
            definition.UpdatedAtUtc = clock.UtcNow;
            definition.ApprovalReason = request.Reason.Trim();
            product.UnitEvidenceStatus = UnitEvidenceStatus.Approved;
            product.UpdatedByUserId = currentUser.UserId;
            product.UpdatedAtUtc = clock.UtcNow;
            auditService.Record(new AuditEventData("PRODUCT_PACKAGING_APPROVED", "products", "packaging_approve", "SUCCESS", ResourceType: "product_packaging_definition", ResourceId: definition.Id.ToString(), Reason: request.Reason.Trim(), Before: before, After: SafeDefinition(definition, definition.Levels, definition.Levels.Select(item => item.UnitDefinition))));
            await SaveWithConcurrencyAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            var concurrencyToken = (await dbContext.ProductPackagingDefinitions.AsNoTracking()
                .Where(item => item.Id == definition.Id)
                .Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") })
                .SingleAsync(cancellationToken)).Token;
            return MapDefinition(definition, validation, concurrencyToken);
        }
        catch (PostgresException exception) when (IsApprovalConcurrencyFailure(exception))
        {
            throw new ApplicationConflictException("تعذر اعتماد الإصدار بسبب اعتماد متزامن. أعد تحميل سجل الإصدارات وحاول مرة أخرى.");
        }
        catch (InvalidOperationException exception) when (FindPostgresException(exception) is { } postgres && IsApprovalConcurrencyFailure(postgres))
        {
            throw new ApplicationConflictException("تعذر اعتماد الإصدار بسبب اعتماد متزامن. أعد تحميل سجل الإصدارات وحاول مرة أخرى.");
        }
    }

    public async Task<PackagingConversionResponse> PreviewAsync(Guid productId, PackagingConversionRequest request, CancellationToken cancellationToken = default)
    {
        var definition = await FindDefinitionAsync(productId, request.DefinitionId, cancellationToken);
        var validation = ValidateLevels(definition.Levels);
        if (validation.Status != PackagingValidationStatus.Valid) return InvalidConversion(definition, request, validation.Errors.FirstOrDefault() ?? "تعريف العبوة غير صالح.");
        return Convert(definition, request);
    }

    public async Task<ProductPackagingSnapshotResponse?> GetApprovedSnapshotAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var definition = await dbContext.ProductPackagingDefinitions.AsNoTracking().Where(item => item.CatalogProductId == productId && item.Status == PackagingDefinitionStatus.Approved).Include(item => item.Levels).ThenInclude(item => item.UnitDefinition).SingleOrDefaultAsync(cancellationToken);
        return definition is null ? null : new ProductPackagingSnapshotResponse(productId, definition.Id, definition.VersionNumber, definition.Levels.OrderBy(item => item.LevelOrder).Select(MapLevel).ToList(), "تم حفظ تعريف العبوة والـconversion factor كلقطة ثابتة وقت الاعتماد.");
    }

    public async Task<IReadOnlyDictionary<Guid, ProductPackagingSnapshotResponse?>> GetApprovedSnapshotsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        var ids = productIds.Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<Guid, ProductPackagingSnapshotResponse?>();

        var definitions = await dbContext.ProductPackagingDefinitions.AsNoTracking()
            .Where(item => ids.Contains(item.CatalogProductId) && item.Status == PackagingDefinitionStatus.Approved)
            .Include(item => item.Levels)
            .ThenInclude(item => item.UnitDefinition)
            .ToListAsync(cancellationToken);
        var snapshots = definitions.ToDictionary(item => item.CatalogProductId, item => (ProductPackagingSnapshotResponse?)new ProductPackagingSnapshotResponse(item.CatalogProductId, item.Id, item.VersionNumber, item.Levels.OrderBy(level => level.LevelOrder).Select(MapLevel).ToList(), "تم حفظ تعريف العبوة والـconversion factor كلقطة ثابتة وقت الاعتماد."));
        return ids.ToDictionary(id => id, id => snapshots.TryGetValue(id, out var snapshot) ? snapshot : null);
    }

    public async Task<PackagingConversionResponse> ConvertAsync(Guid productId, PackagingConversionRequest request, CancellationToken cancellationToken = default)
    {
        request.DefinitionId = null;
        return await PreviewAsync(productId, request, cancellationToken);
    }

    private async Task<ProductPackagingDefinition> FindDefinitionAsync(Guid productId, Guid? definitionId, CancellationToken cancellationToken)
    {
        var query = dbContext.ProductPackagingDefinitions.Where(item => item.CatalogProductId == productId).Include(item => item.Levels).ThenInclude(item => item.UnitDefinition);
        var definition = definitionId.HasValue ? await query.SingleOrDefaultAsync(item => item.Id == definitionId.Value, cancellationToken) : await query.Where(item => item.Status == PackagingDefinitionStatus.Approved).SingleOrDefaultAsync(cancellationToken);
        if (definition is null) throw new ApplicationNotFoundException("لا يوجد تعريف عبوة معتمد لهذا الصنف.");
        return definition;
    }

    private async Task<IReadOnlyList<UnitDefinition>> ValidateRequestedLevelsAsync(IReadOnlyList<PackagingLevelRequest> levels, CancellationToken cancellationToken)
    {
        if (levels.Count is < 1 or > 3) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = ["العبوة تحتاج من مستوى إلى ثلاثة مستويات بالترتيب."] });
        var ids = levels.Select(item => item.UnitDefinitionId).ToArray();
        if (ids.Distinct().Count() != ids.Length) { /* repeated names are allowed; repeated rows are not */ }
        var units = await dbContext.UnitDefinitions.Where(item => ids.Contains(item.Id)).ToListAsync(cancellationToken);
        if (units.Count != ids.Distinct().Count()) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = ["إحدى الوحدات غير موجودة."] });
        if (units.Any(item => item.Lifecycle != UnitDefinitionLifecycle.Active)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["levels"] = ["لا يمكن استخدام وحدة موقوفة في تعريف جديد."] });
        return units;
    }

    private static PackagingValidationResponse ValidateLevels(IReadOnlyList<PackagingLevelRequest> levels, IReadOnlyList<UnitDefinition> units)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var ordered = levels.OrderBy(item => item.LevelOrder).ToList();
        if (ordered.Count is < 1 or > 3 || ordered.Select(item => item.LevelOrder).SequenceEqual(Enumerable.Range(1, ordered.Count)) is false) errors.Add("مستويات العبوة يجب أن تبدأ من 1 ومن غير فجوات.");
        if (ordered.Count > 0 && ordered[0].UnitsPerReferenceUnit != 1m) errors.Add("معامل المستوى الأول يجب أن يساوي 1 لأنه الوحدة المرجعية.");
        if (ordered.Any(item => item.UnitsPerReferenceUnit <= 0)) errors.Add("معامل التحويل يجب أن يكون أكبر من صفر.");
        if (ordered.Count == 3 && !IsIntegerRatio(ordered[2].UnitsPerReferenceUnit, ordered[1].UnitsPerReferenceUnit)) warnings.Add("المستوى الثالث لا ينتج عددًا صحيحًا من وحدات المستوى الثاني؛ سيظهر التحويل ككسر دقيق ولن يتم التقريب تلقائيًا.");
        if (units.Count != ordered.Select(item => item.UnitDefinitionId).Distinct().Count()) errors.Add("وحدة واحدة أو أكثر غير موجودة.");
        return new PackagingValidationResponse(errors.Count > 0 ? PackagingValidationStatus.Invalid : PackagingValidationStatus.Valid, errors, warnings);
    }

    private static PackagingValidationResponse ValidateLevels(IEnumerable<ProductPackagingLevel> levels)
    {
        var materialized = levels.ToList();
        return ValidateLevels(materialized.Select(item => new PackagingLevelRequest { LevelOrder = item.LevelOrder, UnitDefinitionId = item.UnitDefinitionId, UnitsPerReferenceUnit = item.UnitsPerReferenceUnit, Sellable = item.Sellable, Purchasable = item.Purchasable }).ToList(), materialized.Select(item => item.UnitDefinition).ToList());
    }

    private static PackagingConversionResponse Convert(ProductPackagingDefinition definition, PackagingConversionRequest request)
    {
        var from = definition.Levels.SingleOrDefault(item => item.LevelOrder == request.FromLevel);
        var to = definition.Levels.SingleOrDefault(item => item.LevelOrder == request.ToLevel);
        if (from is null || to is null) return InvalidConversion(definition, request, "المستوى المطلوب غير موجود في تعريف العبوة.");
        if (!ExactRational.TryParseDecimal(request.Quantity, out var inputQuantity) || inputQuantity.IsZero || inputQuantity.IsNegative) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["quantity"] = ["الكمية يجب أن تكون رقمًا عشريًا نصيًا أكبر من صفر وبدون تقريب."] });
        var result = PackagingQuantityConverter.Convert(inputQuantity, ExactRational.FromDecimal(from.UnitsPerReferenceUnit), ExactRational.FromDecimal(to.UnitsPerReferenceUnit));
        var exactDecimal = result.TryToDecimal(out var value);
        return new PackagingConversionResponse(exactDecimal ? "EXACT" : "EXACT_RATIONAL", request.Quantity.Trim(), request.FromLevel, request.ToLevel, result.Numerator.ToString(), result.Denominator.ToString(), exactDecimal ? FormatDecimal(value) : null, !exactDecimal, exactDecimal ? "النتيجة محسوبة بدقة من تعريف العبوة." : "النتيجة محفوظة ككسر دقيق؛ لا يتم التقريب تلقائيًا.", definition.Id, definition.VersionNumber);
    }

    private static PackagingConversionResponse InvalidConversion(ProductPackagingDefinition definition, PackagingConversionRequest request, string message)
        => new("UNRESOLVED", request.Quantity.Trim(), request.FromLevel, request.ToLevel, null, null, null, false, message, definition.Id, definition.VersionNumber);

    private ProductPackagingDefinitionResponse MapDefinition(ProductPackagingDefinition definition, PackagingValidationResponse validation, uint? concurrencyToken = null)
        => new(definition.Id, definition.CatalogProductId, definition.VersionNumber, definition.Status, definition.ValidationStatus, definition.Provenance, definition.EffectiveFromUtc, definition.EffectiveToUtc, definition.Levels.OrderBy(item => item.LevelOrder).Select(MapLevel).ToList(), validation, definition.CreatedByUserId, definition.ApprovedByUserId, definition.CreatedAtUtc, definition.UpdatedAtUtc, concurrencyToken ?? GetConcurrencyToken(definition));

    private UnitDefinitionResponse MapUnit(UnitDefinition unit, uint? concurrencyToken = null) => new(unit.Id, unit.NameAr, unit.NameEn, unit.Code, unit.Lifecycle, unit.Provenance, CanViewLegacyEvidence() ? unit.LegacySourceId : null, concurrencyToken);

    private ProductPackagingLevelResponse MapLevel(ProductPackagingLevel level) => new(level.Id, level.LevelOrder, MapUnit(level.UnitDefinition), FormatDecimal(level.UnitsPerReferenceUnit), level.Sellable, level.Purchasable, level.SourceEvidenceStatus);

    private uint GetConcurrencyToken(ProductPackagingDefinition definition) => dbContext.Entry(definition).Property<uint>("xmin").CurrentValue;

    private static object SafeUnit(UnitDefinition unit) => new { unit.Id, unit.NameAr, unit.NameEn, unit.Code, unit.Lifecycle, unit.Provenance };

    private static object SafeDefinition(ProductPackagingDefinition definition, IEnumerable<ProductPackagingLevel> levels, IEnumerable<UnitDefinition> units)
        => new { definition.Id, definition.CatalogProductId, definition.VersionNumber, definition.Status, levels = levels.Select(level => new { level.LevelOrder, unitId = level.UnitDefinitionId, unitName = units.FirstOrDefault(unit => unit.Id == level.UnitDefinitionId)?.NameAr, level.UnitsPerReferenceUnit, level.Sellable, level.Purchasable }).ToArray() };

    private static object SafeDefinition(ProductPackagingDefinition definition, IEnumerable<PackagingLevelRequest> levels, IEnumerable<UnitDefinition> units)
        => new { definition.Id, definition.CatalogProductId, definition.VersionNumber, definition.Status, levels = levels.Select(level => new { level.LevelOrder, unitId = level.UnitDefinitionId, unitName = units.FirstOrDefault(unit => unit.Id == level.UnitDefinitionId)?.NameAr, level.UnitsPerReferenceUnit, level.Sellable, level.Purchasable }).ToArray() };

    private void EnsurePermission(string permission)
    {
        if (!currentUser.HasPermission(permission)) throw new ApplicationForbiddenException("لا تملك الصلاحية المطلوبة لإدارة تعريفات العبوة.");
    }

    private bool CanViewLegacyEvidence() => currentUser.HasPermission("legacy.staging.view") || currentUser.HasPermission("products.import");

    private async Task SaveWithConcurrencyAsync(CancellationToken cancellationToken)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationConflictException("تعريف العبوة اتعدل من مستخدم آخر. أعد تحميل الصفحة وراجع النسخة الجديدة."); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException postgres && IsApprovalConcurrencyFailure(postgres)) { throw new ApplicationConflictException("تعذر اعتماد الإصدار بسبب اعتماد متزامن. أعد تحميل سجل الإصدارات وحاول مرة أخرى."); }
    }

    private static bool IsApprovalConcurrencyFailure(PostgresException exception)
        => exception.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation;

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres) return postgres;
        }
        return null;
    }

    private static bool IsIntegerRatio(decimal numerator, decimal denominator)
        => denominator != 0 && decimal.Truncate(numerator / denominator) == numerator / denominator;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string FormatDecimal(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);

}
