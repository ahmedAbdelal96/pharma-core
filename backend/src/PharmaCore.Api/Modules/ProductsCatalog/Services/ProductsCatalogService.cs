using System.Data;
using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.DTOs;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Errors;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.ProductsCatalog.Services;

public sealed class ProductsCatalogService(
    PharmaCoreDbContext dbContext,
    IAuditService auditService,
    IAuditQueryService auditQuery,
    ICurrentUserContext currentUser,
    IClock clock) : IProductsCatalogService, IProductsCatalogReader
{
    private static readonly IReadOnlySet<string> IdentifierKinds = new HashSet<string>(StringComparer.Ordinal)
    {
        "ProductCode", "FastCode", "InternalCode", "PrintBarcode", "Other"
    };

    public async Task<PagedResult<ProductListResponse>> QueryAsync(QueryProductsRequest request, CancellationToken cancellationToken = default)
    {
        var query = dbContext.CatalogProducts.AsNoTracking();
        var search = Clean(request.Search);
        if (request.Lifecycle.HasValue) query = query.Where(item => item.Lifecycle == request.Lifecycle.Value);
        if (!string.IsNullOrWhiteSpace(request.IdentifierKind)) query = query.Where(item => item.Identifiers.Any(identifier => identifier.ReviewState != "REJECTED" && identifier.ReviewState != "COLLISION" && identifier.Kind == request.IdentifierKind));

        if (search is not null)
        {
            var normalized = NormalizeIdentifier(search);
            var matchingProductIds = query.Where(item => EF.Functions.ILike(item.NameAr, $"%{search}%")).Select(item => item.Id)
                .Union(query.Where(item => item.NameEn != null && EF.Functions.ILike(item.NameEn, $"%{search}%")).Select(item => item.Id))
                .Union(query.Where(item => item.ScientificNameCandidate != null && EF.Functions.ILike(item.ScientificNameCandidate, $"%{search}%")).Select(item => item.Id))
                .Union(query.Where(item => item.LegacySourceId == search).Select(item => item.Id))
                .Union(dbContext.ProductIdentifiers.AsNoTracking()
                    .Where(identifier => identifier.ReviewState != "REJECTED" && identifier.ReviewState != "COLLISION" && identifier.NormalizedValue == normalized)
                    .Select(identifier => identifier.CatalogProductId))
                .Union(dbContext.ProductIdentifiers.AsNoTracking()
                    .Where(identifier => identifier.ReviewState != "REJECTED" && identifier.ReviewState != "COLLISION" && EF.Functions.ILike(identifier.RawValue, $"%{search}%"))
                    .Select(identifier => identifier.CatalogProductId));
            query = query.Where(item => matchingProductIds.Contains(item.Id));
        }

        var page = new PageRequest(request.Page, request.PageSize);
        var total = await query.CountAsync(cancellationToken);
        var products = await query.OrderBy(item => item.NameAr).ThenBy(item => item.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        var productIds = products.Select(item => item.Id).ToArray();
        var identifiers = await dbContext.ProductIdentifiers.AsNoTracking().Where(item => productIds.Contains(item.CatalogProductId)).OrderBy(item => item.Kind).ThenBy(item => item.RawValue).ToListAsync(cancellationToken);
        var collisions = await GetCollisionCountsAsync(identifiers.Select(item => item.NormalizedValue).Distinct().ToArray(), cancellationToken);
        var tokens = await dbContext.CatalogProducts.AsNoTracking().Where(item => productIds.Contains(item.Id)).Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") }).ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        var items = products.Select(product => MapList(product, identifiers.Where(item => item.CatalogProductId == product.Id).ToList(), collisions, tokens[product.Id])).ToList();
        return new PagedResult<ProductListResponse>(items, page.Page, page.PageSize, total);
    }

    public async Task<ProductResponse> GetAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        var product = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var identifiers = await dbContext.ProductIdentifiers.AsNoTracking().Where(item => item.CatalogProductId == productId).OrderBy(item => item.Kind).ThenBy(item => item.RawValue).ToListAsync(cancellationToken);
        var collisions = await GetCollisionCountsAsync(identifiers.Select(item => item.NormalizedValue).Distinct().ToArray(), cancellationToken);
        return Map(product, identifiers, collisions, await GetTokenAsync(productId, cancellationToken), CanViewLegacyEvidence());
    }

    async Task<PagedResult<ProductCatalogReferenceResponse>> IProductsCatalogReader.SearchAsync(QueryProductsRequest request, CancellationToken cancellationToken)
    {
        var result = await QueryAsync(request, cancellationToken);
        return new PagedResult<ProductCatalogReferenceResponse>(result.Items.Select(MapReference).ToList(), result.Page, result.PageSize, result.TotalCount);
    }

    async Task<ProductCatalogReferenceResponse> IProductsCatalogReader.GetAsync(Guid productId, CancellationToken cancellationToken)
        => MapReference(await GetAsync(productId, cancellationToken));

    private static ProductCatalogReferenceResponse MapReference(ProductListResponse product)
        => new(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.UnitEvidenceStatus, UnitEvidenceMessage(product.UnitEvidenceStatus), product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.IsExpiryTracked);

    private static ProductCatalogReferenceResponse MapReference(ProductResponse product)
        => new(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.UnitEvidence.Status, product.UnitEvidence.Message, product.Identifiers.FirstOrDefault()?.RawValue, product.Identifiers.Count, product.Identifiers.Any(item => item.ConflictStatus == "AMBIGUOUS"), product.IsExpiryTracked);

    private static string UnitEvidenceMessage(UnitEvidenceStatus status)
        => status == UnitEvidenceStatus.Approved ? "وصف العبوة معتمد للاستخدام المحدد فقط." : "وحدة الصنف غير محسومة؛ لا يمكن اعتماد رصيد أو تحويل.";

    public async Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken = default)
    {
        ValidateProduct(request.NameAr, request.NameEn, request.ScientificNameCandidate);
        ValidateLifecycle(request.Lifecycle);
        RejectSourceIdentityOnManualWorkflow(request.LegacySourceSystem, request.LegacySourceTable, request.LegacySourceId);
        var identifiers = ValidateIdentifiers(request.Identifiers ?? [], allowExistingIds: false);
        if (identifiers.Count > 0) EnsureIdentifierPermission();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        var now = clock.UtcNow;
        var product = new CatalogProduct
        {
            Id = Guid.NewGuid(),
            NameAr = request.NameAr.Trim(),
            NameEn = Clean(request.NameEn),
            ScientificNameCandidate = Clean(request.ScientificNameCandidate),
            Notes = Clean(request.Notes),
            Lifecycle = request.Lifecycle,
            IsExpiryTracked = request.IsExpiryTracked,
            CreatedByUserId = currentUser.UserId,
            UpdatedByUserId = currentUser.UserId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            UnitEvidenceStatus = UnitEvidenceStatus.Unresolved
        };
        dbContext.CatalogProducts.Add(product);
        AddIdentifiers(product, identifiers, now);
        auditService.Record(new AuditEventData("PRODUCT_CREATED", "products", "product_create", "SUCCESS", ResourceType: "catalog_product", ResourceId: product.Id.ToString(), SourceReference: SourceReference(product), After: SafeEvidence(product, identifiers)));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(product.Id, cancellationToken);
    }

    public async Task<ProductResponse> UpdateAsync(Guid productId, UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        ValidateProduct(request.NameAr, request.NameEn, request.ScientificNameCandidate);
        if (request.Lifecycle.HasValue) throw new ApplicationForbiddenException("تغيير حالة الصنف يتم من خلال إجراء الإيقاف أو الاستعادة مع تسجيل السبب.");
        RejectSourceIdentityOnManualWorkflow(request.LegacySourceSystem, request.LegacySourceTable, request.LegacySourceId);
        var product = await dbContext.CatalogProducts.SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var existingIdentifiers = await dbContext.ProductIdentifiers.Where(item => item.CatalogProductId == productId).ToListAsync(cancellationToken);
        var identifiers = request.Identifiers is null ? null : ValidateIdentifiers(request.Identifiers, allowExistingIds: true);
        if (identifiers is not null) EnsureIdentifierPermission();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        dbContext.Entry(product).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        var before = SafeEvidence(product, existingIdentifiers);
        product.NameAr = request.NameAr.Trim();
        product.NameEn = Clean(request.NameEn);
        product.ScientificNameCandidate = Clean(request.ScientificNameCandidate);
        product.Notes = Clean(request.Notes);
        if (request.IsExpiryTracked.HasValue) product.IsExpiryTracked = request.IsExpiryTracked.Value;
        product.UpdatedByUserId = currentUser.UserId;
        product.UpdatedAtUtc = clock.UtcNow;
        IReadOnlyList<ProductIdentifier> afterIdentifiers = existingIdentifiers;
        if (identifiers is not null)
        {
            afterIdentifiers = ApplyIdentifierUpdate(product, existingIdentifiers, identifiers, product.UpdatedAtUtc);
        }

        auditService.Record(new AuditEventData("PRODUCT_UPDATED", "products", "product_edit", "SUCCESS", ResourceType: "catalog_product", ResourceId: product.Id.ToString(), SourceReference: SourceReference(product), Before: before, After: SafeEvidence(product, afterIdentifiers)));
        await SaveWithConcurrencyAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(productId, cancellationToken);
    }

    public async Task<ProductResponse> RetireAsync(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken = default)
        => await ChangeLifecycleAsync(productId, ProductLifecycle.Retired, request, "PRODUCT_RETIRED", "product_retire", cancellationToken);

    public async Task<ProductResponse> RestoreAsync(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken = default)
    {
        var product = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        if (product.UnitEvidenceStatus != UnitEvidenceStatus.Approved) throw new ApplicationBlockedException("وحدة الصنف لم تُعتمد بعد.", ["PRODUCT-UNIT-APPROVAL"]);
        var definition = await dbContext.ProductPackagingDefinitions.AsNoTracking().Include(item => item.Levels)
            .Where(item => item.CatalogProductId == productId && item.Status == PackagingDefinitionStatus.Approved)
            .OrderByDescending(item => item.VersionNumber).FirstOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد لهذا الصنف.", ["PRODUCT-PACKAGING-APPROVAL"]);
        var sellableUnitIds = definition.Levels.Where(item => item.Sellable).Select(item => item.UnitDefinitionId).Distinct().ToArray();
        if (sellableUnitIds.Length == 0) throw new ApplicationBlockedException("تعريف العبوة لا يحتوي على وحدة بيع معتمدة.", ["PRODUCT-SELLING-UNIT-MISSING"]);
        var now = clock.UtcNow;
        var pricedUnitIds = await dbContext.ProductSalePrices.AsNoTracking()
            .Where(item => item.CatalogProductId == productId && item.Status == SalePriceStatus.Active && item.EffectiveFromUtc <= now && (item.EffectiveToUtc == null || item.EffectiveToUtc > now) && sellableUnitIds.Contains(item.UnitDefinitionId))
            .Select(item => item.UnitDefinitionId).Distinct().ToArrayAsync(cancellationToken);
        if (sellableUnitIds.Except(pricedUnitIds).Any()) throw new ApplicationBlockedException("في وحدة بيع من غير سعر ساري.", ["PRODUCT-PRICE-MISSING"]);
        return await ChangeLifecycleAsync(productId, ProductLifecycle.Active, request, "PRODUCT_RESTORED", "product_restore", cancellationToken);
    }

    public async Task<ProductResponse> ActivateAsync(Guid productId, ChangeProductLifecycleRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("products.edit")) throw new ApplicationForbiddenException();
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reason"] = ["سبب اعتماد الصنف للبيع مطلوب."] });
        var product = await dbContext.CatalogProducts.SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        if (product.Lifecycle != ProductLifecycle.Draft) throw new ApplicationConflictException("اعتماد البيع متاح للأصناف الموجودة في حالة مسودة فقط.");
        if (product.UnitEvidenceStatus != UnitEvidenceStatus.Approved) throw new ApplicationBlockedException("وحدة الصنف لم تُعتمد بعد.", ["PRODUCT-UNIT-APPROVAL"]);

        var definition = await dbContext.ProductPackagingDefinitions.Include(item => item.Levels)
            .Where(item => item.CatalogProductId == productId && item.Status == PackagingDefinitionStatus.Approved)
            .OrderByDescending(item => item.VersionNumber).FirstOrDefaultAsync(cancellationToken)
            ?? throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد لهذا الصنف.", ["PRODUCT-PACKAGING-APPROVAL"]);
        var sellableUnitIds = definition.Levels.Where(item => item.Sellable).Select(item => item.UnitDefinitionId).Distinct().ToArray();
        if (sellableUnitIds.Length == 0) throw new ApplicationBlockedException("تعريف العبوة لا يحتوي على وحدة بيع معتمدة.", ["PRODUCT-SELLING-UNIT-MISSING"]);
        var now = clock.UtcNow;
        var pricedUnitIds = await dbContext.ProductSalePrices.AsNoTracking()
            .Where(item => item.CatalogProductId == productId && item.Status == SalePriceStatus.Active && item.EffectiveFromUtc <= now && (item.EffectiveToUtc == null || item.EffectiveToUtc > now) && sellableUnitIds.Contains(item.UnitDefinitionId))
            .Select(item => item.UnitDefinitionId).Distinct().ToArrayAsync(cancellationToken);
        if (sellableUnitIds.Except(pricedUnitIds).Any()) throw new ApplicationBlockedException("في وحدة بيع من غير سعر ساري.", ["PRODUCT-PRICE-MISSING"]);

        var identifiers = await dbContext.ProductIdentifiers.AsNoTracking().Where(item => item.CatalogProductId == productId).ToListAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        dbContext.Entry(product).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        var before = SafeEvidence(product, identifiers);
        product.Lifecycle = ProductLifecycle.Active;
        product.UpdatedByUserId = currentUser.UserId;
        product.UpdatedAtUtc = now;
        auditService.Record(new AuditEventData("PRODUCT_ACTIVATED", "products", "product_activate", "SUCCESS", ResourceType: "catalog_product", ResourceId: product.Id.ToString(), Reason: request.Reason.Trim(), SourceReference: SourceReference(product), Before: before, After: SafeEvidence(product, identifiers)));
        await SaveWithConcurrencyAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(productId, cancellationToken);
    }

    public async Task<ProductIdentifierResolutionResponse> ResolveIdentifierAsync(string? value, string? kind, CancellationToken cancellationToken = default)
    {
        var raw = Clean(value) ?? throw new ApplicationValidationException(new Dictionary<string, string[]> { ["value"] = [ProductsCatalogErrors.EmptyIdentifier] });
        var normalized = NormalizeIdentifier(raw);
        var canonicalKind = NormalizeKind(kind, allowNull: true);
        var query = dbContext.ProductIdentifiers.AsNoTracking().Where(item => item.NormalizedValue == normalized && item.ReviewState != "REJECTED");
        if (canonicalKind is not null) query = query.Where(item => item.Kind == canonicalKind);
        var matches = await query.Join(dbContext.CatalogProducts.AsNoTracking(), identifier => identifier.CatalogProductId, product => product.Id, (identifier, product) => new ProductIdentifierMatchResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, identifier.Kind, identifier.RawValue, product.LegacySourceId)).ToListAsync(cancellationToken);
        matches = matches.GroupBy(item => new { item.ProductId, item.Kind, item.RawValue }).Select(group => group.First()).OrderBy(item => item.NameAr).ThenBy(item => item.ProductId).ToList();
        var outcome = matches.Count switch { 0 => "NO_MATCH", 1 => "SINGLE_MATCH", _ => "AMBIGUOUS_MATCHES" };
        return new ProductIdentifierResolutionResponse(outcome, normalized, matches);
    }

    public async Task<IReadOnlyList<ProductSalePriceResponse>> GetPricesAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId, cancellationToken)
            ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var prices = await dbContext.ProductSalePrices.AsNoTracking().Include(x => x.UnitDefinition)
            .Where(x => x.CatalogProductId == productId)
            .OrderBy(x => x.UnitDefinitionId).ThenByDescending(x => x.EffectiveFromUtc)
            .ToListAsync(cancellationToken);
        var tokens = await dbContext.ProductSalePrices.AsNoTracking().Where(x => x.CatalogProductId == productId)
            .Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") })
            .ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken);
        var definition = await LoadApprovedDefinitionAsync(productId, cancellationToken);
        return prices.Select(price => MapPrice(price, tokens[price.Id], definition, prices)).ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<ProductSalePriceResponse>>> GetPricesAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        var ids = productIds.Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<Guid, IReadOnlyList<ProductSalePriceResponse>>();
        var prices = await dbContext.ProductSalePrices.AsNoTracking().Include(x => x.UnitDefinition)
            .Where(x => ids.Contains(x.CatalogProductId))
            .OrderBy(x => x.CatalogProductId).ThenBy(x => x.UnitDefinitionId).ThenByDescending(x => x.EffectiveFromUtc)
            .ToListAsync(cancellationToken);
        var tokens = await dbContext.ProductSalePrices.AsNoTracking().Where(x => ids.Contains(x.CatalogProductId))
            .Select(x => new { x.Id, Token = EF.Property<uint>(x, "xmin") })
            .ToDictionaryAsync(x => x.Id, x => x.Token, cancellationToken);
        var definitions = await dbContext.ProductPackagingDefinitions.AsNoTracking()
            .Include(x => x.Levels).ThenInclude(x => x.UnitDefinition)
            .Where(x => ids.Contains(x.CatalogProductId) && x.Status == PackagingDefinitionStatus.Approved)
            .ToDictionaryAsync(x => x.CatalogProductId, cancellationToken);
        var byProduct = prices.GroupBy(x => x.CatalogProductId).ToDictionary(x => x.Key, x => x.ToList());
        return ids.ToDictionary(id => id, id => (IReadOnlyList<ProductSalePriceResponse>)(byProduct.TryGetValue(id, out var rows)
            ? rows.Select(price => MapPrice(price, tokens[price.Id], definitions.GetValueOrDefault(id), rows)).ToList()
            : []));
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
    {
        var ids = productIds.Distinct().ToArray();
        if (ids.Length == 0) return new Dictionary<Guid, string>();
        return await dbContext.CatalogProducts.AsNoTracking()
            .Where(item => ids.Contains(item.Id))
            .Select(item => new { item.Id, item.NameAr })
            .ToDictionaryAsync(item => item.Id, item => item.NameAr, cancellationToken);
    }

    public async Task<IReadOnlyList<SellablePriceReferenceResponse>> GetApprovedPricesAsync(IReadOnlyCollection<ProductSalePriceLookup> lookups, CancellationToken cancellationToken = default)
    {
        var requested = lookups.ToList();
        if (requested.Count == 0) return [];
        var productIds = requested.Select(item => item.ProductId).Distinct().ToArray();
        var products = await dbContext.CatalogProducts.AsNoTracking()
            .Where(item => productIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, cancellationToken);
        var packaging = await dbContext.ProductPackagingDefinitions.AsNoTracking()
            .Include(item => item.Levels)
            .ThenInclude(item => item.UnitDefinition)
            .Where(item => productIds.Contains(item.CatalogProductId) && item.Status == PackagingDefinitionStatus.Approved)
            .ToDictionaryAsync(item => item.CatalogProductId, cancellationToken);
        var prices = await dbContext.ProductSalePrices.AsNoTracking()
            .Include(item => item.UnitDefinition)
            .Where(item => productIds.Contains(item.CatalogProductId) && item.Status == SalePriceStatus.Active)
            .ToListAsync(cancellationToken);
        var now = clock.UtcNow;
        var result = new List<SellablePriceReferenceResponse>(requested.Count);
        foreach (var lookup in requested)
        {
            if (!products.TryGetValue(lookup.ProductId, out var product)) throw new ApplicationNotFoundException("الصنف غير موجود.");
            if (product.Lifecycle != ProductLifecycle.Active) throw new ApplicationBlockedException("الصنف غير نشط للبيع.", ["PRODUCT-INACTIVE"]);
            if (!packaging.TryGetValue(lookup.ProductId, out var definition)) throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد لهذا الصنف.", ["PRODUCT-PACKAGING-APPROVAL"]);
            var level = definition.Levels.SingleOrDefault(item => item.UnitDefinitionId == lookup.UnitDefinitionId && item.Sellable) ?? throw new ApplicationValidationException(new Dictionary<string, string[]> { ["unitDefinitionId"] = ["الوحدة ليست وحدة بيع معتمدة للصنف."] });
            var price = prices.Where(item => item.CatalogProductId == lookup.ProductId && item.UnitDefinitionId == lookup.UnitDefinitionId && item.EffectiveFromUtc <= now && (item.EffectiveToUtc is null || item.EffectiveToUtc > now) && (!lookup.PriceId.HasValue || item.Id == lookup.PriceId.Value)).OrderByDescending(item => item.EffectiveFromUtc).FirstOrDefault() ?? throw new ApplicationBlockedException("لا يوجد سعر بيع معتمد للوحدة المختارة.", ["PRODUCT-PRICE-MISSING"]);
            result.Add(MapSellablePrice(price, definition, prices.Where(item => item.CatalogProductId == lookup.ProductId).ToList()));
        }
        return result;
    }

    public async Task<ProductSalePriceResponse> CreatePriceAsync(Guid productId, CreateProductSalePriceRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("products.prices.edit")) throw new ApplicationForbiddenException();
        if (!TryParseMoney(request.PriceText, out var enteredPrice)) throw Validation("priceText", "السعر يجب أن يكون رقمًا عشريًا موجبًا حتى 4 منازل، من غير تقريب.");
        if (!string.Equals(request.Currency?.Trim(), "EGP", StringComparison.OrdinalIgnoreCase)) throw Validation("currency", "العملة التشغيلية المعتمدة حاليًا هي الجنيه المصري فقط.");
        var product = await dbContext.CatalogProducts.SingleOrDefaultAsync(x => x.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        var unit = await dbContext.UnitDefinitions.SingleOrDefaultAsync(x => x.Id == request.UnitDefinitionId, cancellationToken) ?? throw new ApplicationNotFoundException("الوحدة غير موجودة.");
        var packaging = await LoadApprovedDefinitionAsync(productId, cancellationToken, tracked: true)
            ?? throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد لهذا الصنف.", ["PRODUCT-PACKAGING-APPROVAL"]);
        var level = packaging.Levels.SingleOrDefault(x => x.UnitDefinitionId == unit.Id && x.Sellable)
            ?? throw Validation("unitDefinitionId", "الوحدة ليست وحدة بيع معتمدة للصنف.");
        var baseLevel = packaging.Levels.OrderBy(x => x.LevelOrder).First();
        if (request.BaseUnitDefinitionId.HasValue && request.BaseUnitDefinitionId.Value != baseLevel.UnitDefinitionId)
            throw Validation("baseUnitDefinitionId", "الوحدة الأساسية يجب أن تكون الوحدة الكاملة للصنف.");
        var now = request.EffectiveFromUtc?.ToUniversalTime() ?? clock.UtcNow;
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var active = await dbContext.ProductSalePrices.Where(x => x.CatalogProductId == productId && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null).ToListAsync(cancellationToken);
        var activeBase = active.FirstOrDefault(x => x.UnitDefinitionId == baseLevel.UnitDefinitionId);
        var kind = request.PriceKind ?? (level.LevelOrder == 1
            ? SalePriceKind.Base
            : activeBase is not null && enteredPrice == ProductPricingCalculator.ToStoredDecimal(ProductPricingCalculator.DerivedUnitPrice(activeBase.Price, level.UnitsPerReferenceUnit))
                ? SalePriceKind.Derived
                : SalePriceKind.ManualFixed);
        // Frontend sends Manual for the base unit too; that is the Base price.
        if (level.LevelOrder == 1 && kind == SalePriceKind.ManualFixed) kind = SalePriceKind.Base;
        if (level.LevelOrder == 1 && kind != SalePriceKind.Base)
            throw Validation("priceKind", "سعر الوحدة الكاملة هو السعر الأساسي دائمًا.");
        if (level.LevelOrder > 1 && kind == SalePriceKind.Base)
            throw Validation("priceKind", "السعر الأساسي يكون للوحدة الكاملة فقط؛ الوحدة الأصغر سعرها مشتق أو ثابت يدويًا.");
        if (kind == SalePriceKind.Derived && activeBase is null)
            throw new ApplicationBlockedException("لا يوجد سعر أساسي للوحدة الكاملة لاشتقاق سعر الوحدة الأصغر منه.", ["PRODUCT-PRICE-MISSING"]);

        var warnings = new List<string>();
        decimal storedPrice;
        if (kind == SalePriceKind.Derived)
        {
            storedPrice = ProductPricingCalculator.ToStoredDecimal(ProductPricingCalculator.DerivedUnitPrice(activeBase!.Price, level.UnitsPerReferenceUnit));
        }
        else
        {
            storedPrice = enteredPrice;
            if (kind == SalePriceKind.ManualFixed && activeBase is not null
                && ProductPricingCalculator.ManualFixedWarning(unit.NameAr, storedPrice, activeBase.Price, level.UnitsPerReferenceUnit) is { } warning)
                warnings.Add(warning);
        }

        foreach (var old in active.Where(x => x.UnitDefinitionId == unit.Id)) { old.Status = SalePriceStatus.Retired; old.EffectiveToUtc = now; }
        var entity = new ProductSalePrice
        {
            Id = Guid.NewGuid(), CatalogProductId = productId, UnitDefinitionId = unit.Id, Price = storedPrice,
            PriceKind = kind, BaseUnitDefinitionId = kind == SalePriceKind.Base ? null : baseLevel.UnitDefinitionId,
            Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now,
            CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow, CatalogProduct = product, UnitDefinition = unit
        };
        dbContext.ProductSalePrices.Add(entity);

        if (kind == SalePriceKind.Base)
        {
            // Refresh derived smaller-unit prices from the new base; a manual
            // fixed price is preserved untouched and only warned about.
            foreach (var smaller in packaging.Levels.Where(x => x.LevelOrder > 1 && x.Sellable).OrderBy(x => x.LevelOrder))
            {
                var existing = active.FirstOrDefault(x => x.UnitDefinitionId == smaller.UnitDefinitionId);
                if (existing is { PriceKind: SalePriceKind.ManualFixed })
                {
                    if (ProductPricingCalculator.ManualFixedWarning(smaller.UnitDefinition.NameAr, existing.Price, storedPrice, smaller.UnitsPerReferenceUnit) is { } warning)
                        warnings.Add(warning);
                    continue;
                }
                if (existing is not null) { existing.Status = SalePriceStatus.Retired; existing.EffectiveToUtc = now; }
                dbContext.ProductSalePrices.Add(new ProductSalePrice
                {
                    Id = Guid.NewGuid(), CatalogProductId = productId, UnitDefinitionId = smaller.UnitDefinitionId,
                    Price = ProductPricingCalculator.ToStoredDecimal(ProductPricingCalculator.DerivedUnitPrice(storedPrice, smaller.UnitsPerReferenceUnit)),
                    PriceKind = SalePriceKind.Derived, BaseUnitDefinitionId = baseLevel.UnitDefinitionId,
                    Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now,
                    CreatedByUserId = currentUser.UserId, CreatedAtUtc = clock.UtcNow,
                    CatalogProduct = product, UnitDefinition = smaller.UnitDefinition
                });
            }
        }

        if (kind == SalePriceKind.Base && activeBase?.Price != storedPrice)
        {
            var identifier = await dbContext.ProductIdentifiers.AsNoTracking()
                .Where(x => x.CatalogProductId == productId && x.Kind == "PrintBarcode" && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
                .OrderBy(x => x.RawValue).FirstOrDefaultAsync(cancellationToken);
            dbContext.ProductLabelPrintQueueItems.Add(new ProductLabelPrintQueueItem
            {
                Id = Guid.NewGuid(), CatalogProductId = productId, UnitDefinitionId = unit.Id, ProductSalePriceId = entity.Id,
                PriceTextSnapshot = storedPrice.ToString("0.####", CultureInfo.InvariantCulture),
                BarcodeValueSnapshot = identifier?.RawValue, BarcodeKind = identifier?.Kind,
                ItemCodeSnapshot = await ProductLabelCodes.ResolveItemCodeAsync(dbContext, product, cancellationToken), Quantity = 1,
                Status = ProductLabelQueueStatus.Pending, Source = "SinglePrice", SourceReferenceId = entity.Id.ToString(),
                CreatedByUserId = currentUser.UserId!.Value, CreatedAtUtc = clock.UtcNow
            });
        }
        auditService.Record(new AuditEventData("PRODUCT_SALE_PRICE_CREATED", "products", "sale_price_create", "SUCCESS", ResourceType: "product_sale_price", ResourceId: entity.Id.ToString(), After: AuditEvidence.Fields(("productId", productId), ("unitDefinitionId", unit.Id), ("priceText", storedPrice.ToString("0.####", CultureInfo.InvariantCulture)), ("priceKind", kind.ToString()), ("baseUnitDefinitionId", entity.BaseUnitDefinitionId), ("currency", "EGP"))));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var allPrices = await dbContext.ProductSalePrices.AsNoTracking().Include(x => x.UnitDefinition).Where(x => x.CatalogProductId == productId).ToListAsync(cancellationToken);
        var saved = allPrices.Single(x => x.Id == entity.Id);
        var token = dbContext.Entry(entity).Property<uint>("xmin").CurrentValue;
        return MapPrice(saved, token, packaging, allPrices) with { Warnings = warnings };
    }

    public async Task<SellablePriceReferenceResponse> GetApprovedPriceAsync(Guid productId, Guid unitDefinitionId, Guid? priceId = null, CancellationToken cancellationToken = default)
    {
        var product = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        if (product.Lifecycle != ProductLifecycle.Active) throw new ApplicationBlockedException("الصنف غير نشط للبيع.", ["PRODUCT-INACTIVE"]);
        var now = clock.UtcNow;
        var packaging = await LoadApprovedDefinitionAsync(productId, cancellationToken) ?? throw new ApplicationBlockedException("لا يوجد تعريف عبوة معتمد للصنف.", ["PRODUCT-PACKAGING-APPROVAL"]);
        var level = packaging.Levels.SingleOrDefault(x => x.UnitDefinitionId == unitDefinitionId && x.Sellable) ?? throw new ApplicationValidationException(new Dictionary<string, string[]> { ["unitDefinitionId"] = ["الوحدة ليست وحدة بيع معتمدة للصنف."] });
        var prices = await dbContext.ProductSalePrices.AsNoTracking().Include(x => x.UnitDefinition)
            .Where(x => x.CatalogProductId == productId && x.Status == SalePriceStatus.Active && x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc > now))
            .ToListAsync(cancellationToken);
        var price = prices.Where(x => x.UnitDefinitionId == unitDefinitionId && (!priceId.HasValue || x.Id == priceId.Value))
            .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault()
            ?? throw new ApplicationBlockedException("لا يوجد سعر بيع معتمد للوحدة المختارة.", ["PRODUCT-PRICE-MISSING"]);
        return MapSellablePrice(price, packaging, prices);
    }

    async Task<ProductIdentifierResolutionResponse> IProductsCatalogReader.ResolveIdentifierAsync(string value, string? kind, CancellationToken cancellationToken)
        => await ResolveIdentifierAsync(value, kind, cancellationToken);

    async Task<SellablePriceReferenceResponse> IProductsCatalogReader.GetApprovedPriceAsync(Guid productId, Guid unitDefinitionId, Guid? priceId, CancellationToken cancellationToken)
        => await GetApprovedPriceAsync(productId, unitDefinitionId, priceId, cancellationToken);

    async Task<IReadOnlyList<ProductSalePriceResponse>> IProductsCatalogReader.GetPricesAsync(Guid productId, CancellationToken cancellationToken)
        => await GetPricesAsync(productId, cancellationToken);

    public async Task<IReadOnlyList<DuplicateProductCandidateResponse>> FindDuplicateCandidatesAsync(string? nameAr, string? nameEn, Guid? excludeId, CancellationToken cancellationToken = default)
    {
        var cleanAr = Clean(nameAr);
        var cleanEn = Clean(nameEn);
        if (cleanAr is null && cleanEn is null) return [];
        var query = dbContext.CatalogProducts.AsNoTracking().AsQueryable();
        if (excludeId.HasValue) query = query.Where(item => item.Id != excludeId.Value);
        query = query.Where(item => (cleanAr != null && item.NameAr == cleanAr) || (cleanEn != null && item.NameEn != null && item.NameEn == cleanEn));
        return await query.OrderBy(item => item.NameAr).Take(10).Select(item => new DuplicateProductCandidateResponse(item.Id, item.NameAr, item.NameEn, item.LegacySourceId, item.Lifecycle, cleanAr != null && item.NameAr == cleanAr ? "EXACT_ARABIC_NAME" : "EXACT_ENGLISH_NAME")).ToListAsync(cancellationToken);
    }

    public async Task<ProductHistoryResponse> GetHistoryAsync(Guid productId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        _ = await dbContext.CatalogProducts.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        if (!currentUser.UserId.HasValue) throw new ApplicationUnauthorizedException();
        var result = await auditQuery.QueryAsync(currentUser.UserId.Value, new AuditQueryRequest(page, pageSize, Search: productId.ToString(), Module: "products"), cancellationToken);
        return new ProductHistoryResponse(result.Items, result.Page, result.PageSize, result.TotalCount, result.TotalPages);
    }

    public async Task<QuickCreateProductResponse> QuickCreateAsync(QuickCreateProductRequest request, CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("products.create") && !currentUser.HasPermission("purchases.create"))
            throw new ApplicationForbiddenException("تحتاج صلاحية إضافة صنف أو إنشاء فاتورة شراء للإضافة السريعة.");
        ValidateProduct(request.NameAr, request.NameEn, null);
        // Frontend unit contract: priceText + priceKind Manual|Derived.
        for (var index = 0; index < request.Units.Count; index++)
        {
            var unitInput = request.Units[index];
            var kindText = unitInput.PriceKind?.Trim().ToLowerInvariant();
            if (kindText is not (null or "" or "manual" or "derived" or "base" or "manualfixed"))
                throw Validation($"units[{index}].priceKind", "نوع السعر لازم يكون Manual أو Derived.");
            if (!string.IsNullOrWhiteSpace(unitInput.PriceText))
            {
                if (!ProductPricingCalculator.TryParseExactPrice(unitInput.PriceText, out var exactPrice)
                    || !exactPrice.TryToDecimal(out var priceValue) || decimal.GetBits(priceValue)[3] >> 16 > 4)
                    throw Validation($"units[{index}].priceText", "سعر الوحدة لازم يكون رقمًا عشريًا موجبًا حتى 4 منازل.");
                if (index == 0) request.PublicPrice = priceValue;
                else if (kindText is "manual" or "manualfixed") unitInput.ManualPrice = priceValue;
                // Derived smaller unit: priceText is display only; server derives exact.
            }
            else if (index > 0 && kindText is "manual" or "manualfixed" && unitInput.ManualPrice is null)
            {
                throw Validation($"units[{index}].priceText", "اكتب السعر اليدوي الثابت للوحدة الأصغر أو اختر السعر التلقائي.");
            }
        }
        if (request.PublicPrice <= 0 || decimal.GetBits(request.PublicPrice)[3] >> 16 > 4)
            throw Validation("publicPrice", "سعر جمهور الوحدة الكاملة يجب أن يكون موجبًا حتى 4 منازل عشرية.");
        if (request.Units.Count is < 1 or > 3)
            throw Validation("units", "الصنف يحتاج من وحدة واحدة إلى 3 وحدات مرنة.");

        // Resolve flexible units: factor = units inside one full unit.
        var factors = new List<decimal>();
        decimal previousFactor = 1m;
        for (var index = 0; index < request.Units.Count; index++)
        {
            var unit = request.Units[index];
            if (unit.UnitDefinitionId is null && string.IsNullOrWhiteSpace(unit.NameAr))
                throw Validation($"units[{index}]", "اختر وحدة موجودة أو اكتب اسم الوحدة.");
            decimal factor;
            if (index == 0)
            {
                factor = unit.UnitsPerReferenceUnit ?? 1m;
                if (factor != 1m) throw Validation($"units[{index}].unitsPerReferenceUnit", "الوحدة الكاملة معاملها 1 دائمًا.");
            }
            else if (unit.UnitsPerReferenceUnit.HasValue)
            {
                factor = unit.UnitsPerReferenceUnit.Value;
            }
            else if (unit.CountInsidePreviousUnit.HasValue)
            {
                factor = previousFactor * unit.CountInsidePreviousUnit.Value;
            }
            else
            {
                throw Validation($"units[{index}]", "اكتب عدد الوحدة دي داخل الوحدة الكاملة أو داخل الوحدة اللي قبلها.");
            }
            if (factor <= 0 || (index > 0 && factor <= previousFactor))
                throw Validation($"units[{index}]", "كل وحدة أصغر لازم يكون عددها داخل الوحدة الكاملة أكبر من الوحدة اللي قبلها.");
            if (unit.ManualPrice.HasValue && (unit.ManualPrice.Value <= 0 || decimal.GetBits(unit.ManualPrice.Value)[3] >> 16 > 4))
                throw Validation($"units[{index}].manualPrice", "السعر اليدوي الثابت يجب أن يكون موجبًا حتى 4 منازل عشرية.");
            factors.Add(factor);
            previousFactor = factor;
        }
        var requestedUnitIds = request.Units.Where(x => x.UnitDefinitionId.HasValue).Select(x => x.UnitDefinitionId!.Value).ToList();
        if (requestedUnitIds.Distinct().Count() != requestedUnitIds.Count)
            throw Validation("units", "لا يمكن تكرار نفس الوحدة في الصنف.");
        var requestedNames = request.Units.Where(x => x.UnitDefinitionId is null).Select(x => x.NameAr!.Trim()).ToList();
        if (requestedNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != requestedNames.Count)
            throw Validation("units", "لا يمكن تكرار نفس اسم الوحدة في الصنف.");

        var barcode = Clean(request.Barcode);
        var warnings = new List<string>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (barcode is not null)
        {
            var normalized = NormalizeIdentifier(barcode);
            var duplicates = await dbContext.ProductIdentifiers.AsNoTracking()
                .Where(x => x.NormalizedValue == normalized && x.ReviewState != "REJECTED")
                .Join(dbContext.CatalogProducts.AsNoTracking(), identifier => identifier.CatalogProductId, product => product.Id,
                    (identifier, product) => product.NameAr)
                .Distinct().ToListAsync(cancellationToken);
            if (duplicates.Count > 0)
                throw new ApplicationConflictException($"الباركود {barcode} مسجل بالفعل على صنف «{string.Join("»، «", duplicates)}». اختر الصنف الموجود بدل إنشاء صنف مكرر.");
        }
        var nameAr = request.NameAr.Trim();
        if (await dbContext.CatalogProducts.AsNoTracking().AnyAsync(x => x.NameAr == nameAr, cancellationToken))
            warnings.Add($"يوجد صنف بنفس الاسم «{nameAr}» بالفعل؛ تم إنشاء الصنف الجديد كما طلبت، راجع التكرار لو لم يكن مقصودًا.");

        var now = clock.UtcNow;
        var units = new List<UnitDefinition>();
        foreach (var input in request.Units)
        {
            UnitDefinition? unit = null;
            if (input.UnitDefinitionId.HasValue)
            {
                unit = await dbContext.UnitDefinitions.SingleOrDefaultAsync(x => x.Id == input.UnitDefinitionId.Value, cancellationToken)
                    ?? throw new ApplicationNotFoundException("إحدى الوحدات المختارة غير موجودة.");
                if (unit.Lifecycle != UnitDefinitionLifecycle.Active)
                    throw Validation("units", $"الوحدة «{unit.NameAr}» موقوفة ولا يمكن استخدامها في صنف جديد.");
            }
            else
            {
                var unitName = input.NameAr!.Trim();
                unit = await dbContext.UnitDefinitions
                    .Where(x => x.NameAr == unitName)
                    .OrderByDescending(x => x.Lifecycle == UnitDefinitionLifecycle.Active)
                    .FirstOrDefaultAsync(cancellationToken);
                if (unit is null)
                {
                    unit = new UnitDefinition
                    {
                        Id = Guid.NewGuid(), NameAr = unitName, Lifecycle = UnitDefinitionLifecycle.Active,
                        Provenance = "MODERN", CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId,
                        CreatedAtUtc = now, UpdatedAtUtc = now
                    };
                    dbContext.UnitDefinitions.Add(unit);
                }
                else if (unit.Lifecycle != UnitDefinitionLifecycle.Active)
                {
                    unit.Lifecycle = UnitDefinitionLifecycle.Active;
                    unit.UpdatedByUserId = currentUser.UserId;
                    unit.UpdatedAtUtc = now;
                }
            }
            if (units.Any(x => x.Id == unit.Id)) throw Validation("units", "لا يمكن تكرار نفس الوحدة في الصنف.");
            units.Add(unit);
        }

        var product = new CatalogProduct
        {
            Id = Guid.NewGuid(), NameAr = nameAr, NameEn = Clean(request.NameEn),
            Lifecycle = ProductLifecycle.Active, IsExpiryTracked = request.IsExpiryTracked,
            UnitEvidenceStatus = UnitEvidenceStatus.Approved,
            CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        dbContext.CatalogProducts.Add(product);
        if (barcode is not null)
        {
            dbContext.ProductIdentifiers.Add(new ProductIdentifier
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, Kind = "PrintBarcode",
                RawValue = barcode, NormalizedValue = NormalizeIdentifier(barcode),
                Provenance = "MODERN", ReviewState = "APPROVED", CreatedAtUtc = now, UpdatedAtUtc = now
            });
        }
        var definition = new ProductPackagingDefinition
        {
            Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = 1,
            Status = PackagingDefinitionStatus.Approved, ValidationStatus = PackagingValidationStatus.Valid,
            Provenance = "MODERN", EffectiveFromUtc = now, ApprovedByUserId = currentUser.UserId,
            CreatedByUserId = currentUser.UserId, UpdatedByUserId = currentUser.UserId,
            CreatedAtUtc = now, UpdatedAtUtc = now, ApprovalReason = "إضافة سريعة من فاتورة مشتريات",
            Levels = units.Select((unit, index) => new ProductPackagingLevel
            {
                Id = Guid.NewGuid(), LevelOrder = index + 1, UnitDefinitionId = unit.Id,
                UnitsPerReferenceUnit = factors[index], Sellable = request.Units[index].Sellable ?? true, Purchasable = request.Units[index].Purchasable ?? true,
                SourceEvidenceStatus = "MODERN_EXPLICIT"
            }).ToList()
        };
        dbContext.ProductPackagingDefinitions.Add(definition);

        var unitResponses = new List<QuickProductUnitResponse>();
        for (var index = 0; index < units.Count; index++)
        {
            var manual = request.Units[index].ManualPrice;
            var kind = index == 0 ? SalePriceKind.Base : manual.HasValue ? SalePriceKind.ManualFixed : SalePriceKind.Derived;
            var exact = kind == SalePriceKind.ManualFixed
                ? ExactRational.FromDecimal(manual!.Value)
                : ProductPricingCalculator.DerivedUnitPrice(request.PublicPrice, factors[index]);
            var stored = ProductPricingCalculator.ToStoredDecimal(exact);
            dbContext.ProductSalePrices.Add(new ProductSalePrice
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = units[index].Id,
                Price = stored, PriceKind = kind,
                BaseUnitDefinitionId = index == 0 ? null : units[0].Id,
                Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now,
                CreatedByUserId = currentUser.UserId, CreatedAtUtc = now,
                CatalogProduct = product, UnitDefinition = units[index]
            });
            var warning = kind == SalePriceKind.ManualFixed
                ? ProductPricingCalculator.ManualFixedWarning(units[index].NameAr, manual!.Value, request.PublicPrice, factors[index])
                : null;
            if (warning is not null) warnings.Add(warning);
            unitResponses.Add(new QuickProductUnitResponse(
                units[index].Id, units[index].NameAr, index + 1,
                factors[index].ToString("G29", CultureInfo.InvariantCulture),
                SalePriceKindAliasJsonConverter.PriceKindText(kind),
                index == 0 ? null : units[0].Id,
                ProductPricingCalculator.DisplayText(exact),
                exact.Numerator.ToString(CultureInfo.InvariantCulture),
                exact.Denominator.ToString(CultureInfo.InvariantCulture), warning,
                units[index].NameAr, kind,
                request.Units[index].Sellable ?? true, request.Units[index].Purchasable ?? true));
        }

        auditService.Record(new AuditEventData("PRODUCT_QUICK_CREATED", "products", "product_quick_create", "SUCCESS",
            ResourceType: "catalog_product", ResourceId: product.Id.ToString(),
            After: AuditEvidence.Fields(("nameAr", product.NameAr), ("barcode", barcode), ("isExpiryTracked", product.IsExpiryTracked),
                ("publicPrice", request.PublicPrice), ("units", units.Select((unit, index) => $"{unit.NameAr}:{factors[index].ToString(CultureInfo.InvariantCulture)}").ToArray()))));
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new QuickCreateProductResponse(product.Id, product.Id, product.NameAr, product.NameEn, barcode,
            product.IsExpiryTracked, product.Lifecycle, definition.Id, definition.VersionNumber,
            units[0].Id, request.PublicPrice.ToString("0.####", CultureInfo.InvariantCulture),
            unitResponses, warnings, request.PublicPrice);
    }

    private async Task<ProductPackagingDefinition?> LoadApprovedDefinitionAsync(Guid productId, CancellationToken cancellationToken, bool tracked = false)
    {
        var query = tracked ? dbContext.ProductPackagingDefinitions : dbContext.ProductPackagingDefinitions.AsNoTracking();
        return await query.Include(x => x.Levels).ThenInclude(x => x.UnitDefinition)
            .SingleOrDefaultAsync(x => x.CatalogProductId == productId && x.Status == PackagingDefinitionStatus.Approved, cancellationToken);
    }

    private ProductSalePriceResponse MapPrice(ProductSalePrice price, uint token, ProductPackagingDefinition? definition, IReadOnlyList<ProductSalePrice> productPrices)
    {
        var (exact, derivedText, different, warning) = PriceExactness(price, definition, productPrices);
        return new ProductSalePriceResponse(price.Id, price.CatalogProductId, price.UnitDefinitionId, price.UnitDefinition.NameAr,
            price.Price.ToString("0.####", CultureInfo.InvariantCulture), price.Currency, price.Status,
            price.EffectiveFromUtc, price.EffectiveToUtc, price.CreatedByUserId, price.CreatedAtUtc, token,
            SalePriceKindAliasJsonConverter.PriceKindText(price.PriceKind), price.BaseUnitDefinitionId,
            exact?.Numerator.ToString(CultureInfo.InvariantCulture), exact?.Denominator.ToString(CultureInfo.InvariantCulture),
            derivedText, price.PriceKind, different, warning);
    }

    private SellablePriceReferenceResponse MapSellablePrice(ProductSalePrice price, ProductPackagingDefinition definition, IReadOnlyList<ProductSalePrice> productPrices)
    {
        var (exact, _, _, warning) = PriceExactness(price, definition, productPrices);
        return new SellablePriceReferenceResponse(price.Id, price.CatalogProductId, price.UnitDefinitionId, price.UnitDefinition.NameAr,
            price.Price.ToString("0.####", CultureInfo.InvariantCulture), price.Currency, definition.Id, definition.VersionNumber,
            SalePriceKindAliasJsonConverter.PriceKindText(price.PriceKind), price.BaseUnitDefinitionId,
            exact?.Numerator.ToString(CultureInfo.InvariantCulture), exact?.Denominator.ToString(CultureInfo.InvariantCulture), warning, price.PriceKind);
    }

    private static (ExactRational? Exact, string? DerivedText, bool Different, string? Warning) PriceExactness(
        ProductSalePrice price, ProductPackagingDefinition? definition, IReadOnlyList<ProductSalePrice> productPrices)
    {
        if (definition is null) return (ExactRational.FromDecimal(price.Price), null, false, null);
        var level = definition.Levels.SingleOrDefault(x => x.UnitDefinitionId == price.UnitDefinitionId);
        var baseLevel = definition.Levels.OrderBy(x => x.LevelOrder).FirstOrDefault();
        if (level is null || baseLevel is null || level.LevelOrder == 1)
            return (ExactRational.FromDecimal(price.Price), null, false, null);
        var basePrice = productPrices
            .Where(x => x.UnitDefinitionId == baseLevel.UnitDefinitionId && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
            .OrderByDescending(x => x.EffectiveFromUtc).FirstOrDefault();
        if (basePrice is null) return (ExactRational.FromDecimal(price.Price), null, false, null);
        var derived = ProductPricingCalculator.DerivedUnitPrice(basePrice.Price, level.UnitsPerReferenceUnit);
        var derivedText = ProductPricingCalculator.DisplayText(derived);
        if (price.PriceKind == SalePriceKind.Derived)
            return (derived, derivedText, false, null);
        var warning = ProductPricingCalculator.ManualFixedWarning(price.UnitDefinition.NameAr, price.Price, basePrice.Price, level.UnitsPerReferenceUnit);
        return (ExactRational.FromDecimal(price.Price), derivedText, warning is not null, warning);
    }

    private async Task<ProductResponse> ChangeLifecycleAsync(Guid productId, ProductLifecycle lifecycle, ChangeProductLifecycleRequest request, string eventType, string action, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["reason"] = ["سبب تغيير حالة الصنف مطلوب."] });
        var product = await dbContext.CatalogProducts.SingleOrDefaultAsync(item => item.Id == productId, cancellationToken) ?? throw new ApplicationNotFoundException("الصنف غير موجود.");
        if (product.Lifecycle == lifecycle) throw new ApplicationConflictException(lifecycle == ProductLifecycle.Retired ? "الصنف متوقف بالفعل." : "الصنف نشط بالفعل.");
        var identifiers = await dbContext.ProductIdentifiers.AsNoTracking().Where(item => item.CatalogProductId == productId).ToListAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        dbContext.Entry(product).Property<uint>("xmin").OriginalValue = request.ConcurrencyToken;
        var before = SafeEvidence(product, identifiers);
        product.Lifecycle = lifecycle;
        product.UpdatedByUserId = currentUser.UserId;
        product.UpdatedAtUtc = clock.UtcNow;
        auditService.Record(new AuditEventData(eventType, "products", action, "SUCCESS", ResourceType: "catalog_product", ResourceId: product.Id.ToString(), Reason: request.Reason.Trim(), SourceReference: SourceReference(product), Before: before, After: SafeEvidence(product, identifiers)));
        await SaveWithConcurrencyAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(productId, cancellationToken);
    }

    private static ProductListResponse MapList(CatalogProduct product, IReadOnlyList<ProductIdentifier> identifiers, IReadOnlyDictionary<string, int> collisions, uint token)
        => new(product.Id, product.LegacySourceSystem, product.LegacySourceTable, product.LegacySourceId, product.NameAr, product.NameEn, product.ScientificNameCandidate, product.Lifecycle, product.UnitEvidenceStatus, identifiers.FirstOrDefault()?.RawValue, identifiers.Count, identifiers.Any(item => collisions.GetValueOrDefault(item.NormalizedValue) > 1), token, product.IsExpiryTracked);

    private ProductResponse Map(CatalogProduct product, IReadOnlyList<ProductIdentifier> identifiers, IReadOnlyDictionary<string, int> collisions, uint token, bool includeLegacyEvidence)
    {
        var unitEvidence = new UnitEvidenceResponse(product.UnitEvidenceStatus, includeLegacyEvidence ? product.LegacyUnit1Raw : null, includeLegacyEvidence ? product.LegacyUnit1Part2Raw : null, includeLegacyEvidence ? product.LegacyUnit1Part3Raw : null, includeLegacyEvidence ? product.LegacySaleUnitRaw : null, product.UnitEvidenceStatus == UnitEvidenceStatus.Approved ? "وصف العبوة معتمد للاستخدام المحدد فقط." : "بيانات العبوة القديمة محفوظة كدليل ولم يتم اعتماد تحويل علبة أو شريط أو قرص.");
        var identifierResponses = identifiers.Select(item => new ProductIdentifierResponse(item.Id, item.Kind, item.RawValue, item.NormalizedValue, item.SourceField, item.Provenance, item.ReviewState, collisions.GetValueOrDefault(item.NormalizedValue) > 1 ? "AMBIGUOUS" : "CLEAR", includeLegacyEvidence ? item.LegacySourceSystem : null, includeLegacyEvidence ? item.LegacySourceTable : null, includeLegacyEvidence ? item.LegacySourceId : null)).ToList();
        var flags = includeLegacyEvidence ? new Dictionary<string, string?>(StringComparer.Ordinal) { ["active"] = product.LegacyActiveRaw, ["deleted"] = product.LegacyDeletedRaw, ["productDrug"] = product.LegacyProductDrugRaw, ["productHasExpire"] = product.LegacyProductHasExpireRaw, ["amountZero"] = product.LegacyAmountZeroRaw, ["productMinus"] = product.LegacyProductMinusRaw, ["productMade"] = product.LegacyProductMadeRaw } : new Dictionary<string, string?>(StringComparer.Ordinal);
        var references = includeLegacyEvidence ? new Dictionary<string, long?>(StringComparer.Ordinal) { ["companyId"] = product.LegacyCompanyId, ["groupId"] = product.LegacyGroupId, ["descriptionId"] = product.LegacyDescriptionId, ["doseId"] = product.LegacyDoseId, ["siteId"] = product.LegacySiteId } : new Dictionary<string, long?>(StringComparer.Ordinal);
        var evidenceCandidates = includeLegacyEvidence ? new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["companyNameAr"] = product.LegacyCompanyNameArCandidate, ["companyNameEn"] = product.LegacyCompanyNameEnCandidate,
            ["groupNameAr"] = product.LegacyGroupNameArCandidate, ["groupNameEn"] = product.LegacyGroupNameEnCandidate,
            ["descriptionNameAr"] = product.LegacyDescriptionNameArCandidate, ["descriptionNameEn"] = product.LegacyDescriptionNameEnCandidate,
            ["unit1Name"] = product.LegacyUnit1NameCandidate, ["unit2Name"] = product.LegacyUnit2NameCandidate, ["unit3Name"] = product.LegacyUnit3NameCandidate,
            ["unit2Raw"] = product.LegacyUnit2Raw, ["unit3Raw"] = product.LegacyUnit3Raw, ["unit1SaleRaw"] = product.LegacyUnit1SaleRaw,
            ["sellPrice"] = product.LegacySellPriceCandidate, ["buyPrice"] = product.LegacyBuyPriceCandidate, ["taxPrice"] = product.LegacyTaxPriceCandidate
        } : new Dictionary<string, string?>(StringComparer.Ordinal);
        return new ProductResponse(product.Id, product.LegacySourceSystem, product.LegacySourceTable, product.LegacySourceId, product.NameAr, product.NameEn, product.ScientificNameCandidate, product.Notes, product.Lifecycle, unitEvidence, identifierResponses, flags, references, evidenceCandidates, product.CreatedByUserId, product.UpdatedByUserId, product.CreatedAtUtc, product.UpdatedAtUtc, token, product.IsExpiryTracked);
    }

    private bool CanViewLegacyEvidence() => currentUser.HasPermission("legacy.staging.view") || currentUser.HasPermission("products.import");

    private void AddIdentifiers(CatalogProduct product, IReadOnlyList<ValidatedIdentifier> identifiers, DateTimeOffset now)
    {
        foreach (var identifier in identifiers)
        {
            dbContext.ProductIdentifiers.Add(new ProductIdentifier { Id = identifier.Id ?? Guid.NewGuid(), CatalogProductId = product.Id, Kind = identifier.Kind, RawValue = identifier.RawValue, NormalizedValue = identifier.NormalizedValue, SourceField = identifier.SourceField, Provenance = "MODERN", ReviewState = "APPROVED", CreatedAtUtc = now, UpdatedAtUtc = now });
        }
    }

    private IReadOnlyList<ProductIdentifier> ApplyIdentifierUpdate(CatalogProduct product, IReadOnlyList<ProductIdentifier> existing, IReadOnlyList<ValidatedIdentifier> requested, DateTimeOffset now)
    {
        var requestedIds = requested.Where(item => item.Id.HasValue).Select(item => item.Id!.Value).ToHashSet();
        var existingById = existing.ToDictionary(item => item.Id);
        var legacyRemoved = existing.Where(item => !requestedIds.Contains(item.Id) && !string.Equals(item.Provenance, "MODERN", StringComparison.OrdinalIgnoreCase)).ToList();
        if (legacyRemoved.Count > 0) throw new ApplicationConflictException("لا يمكن حذف معرّف مصدر قديم من تعديل يدوي؛ استخدم مسار مراجعة الاستيراد المصرح.");

        foreach (var current in existing.Where(item => !requestedIds.Contains(item.Id))) dbContext.ProductIdentifiers.Remove(current);
        var result = new List<ProductIdentifier>();
        foreach (var item in requested)
        {
            if (item.Id is null)
            {
                var created = new ProductIdentifier { Id = Guid.NewGuid(), CatalogProductId = product.Id, Kind = item.Kind, RawValue = item.RawValue, NormalizedValue = item.NormalizedValue, SourceField = item.SourceField, Provenance = "MODERN", ReviewState = "APPROVED", CreatedAtUtc = now, UpdatedAtUtc = now };
                dbContext.ProductIdentifiers.Add(created);
                result.Add(created);
                continue;
            }

            if (!existingById.TryGetValue(item.Id.Value, out var current)) throw new ApplicationConflictException("المعرّف المطلوب تعديله لا ينتمي للصنف الحالي.");
            current.Kind = item.Kind;
            current.RawValue = item.RawValue;
            current.NormalizedValue = item.NormalizedValue;
            current.SourceField = item.SourceField;
            current.UpdatedAtUtc = now;
            result.Add(current);
        }
        return result;
    }

    private void AddIdentifiers(CatalogProduct product, IReadOnlyList<ProductIdentifier> identifiers, DateTimeOffset now)
    {
        foreach (var identifier in identifiers) dbContext.ProductIdentifiers.Add(new ProductIdentifier { Id = Guid.NewGuid(), CatalogProductId = product.Id, Kind = identifier.Kind, RawValue = identifier.RawValue, NormalizedValue = identifier.NormalizedValue, SourceField = identifier.SourceField, Provenance = identifier.Provenance, ReviewState = identifier.ReviewState, LegacySourceSystem = identifier.LegacySourceSystem, LegacySourceTable = identifier.LegacySourceTable, LegacySourceId = identifier.LegacySourceId, CreatedAtUtc = now, UpdatedAtUtc = now });
    }

    private static IReadOnlyList<ValidatedIdentifier> ValidateIdentifiers(IReadOnlyList<UpsertProductIdentifierRequest> requests, bool allowExistingIds)
    {
        var result = new List<ValidatedIdentifier>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var seenIds = new HashSet<Guid>();
        foreach (var request in requests)
        {
            if (!allowExistingIds && request.Id.HasValue) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["identifiers"] = ["معرّف الصنف يُنشأ تلقائيًا ولا يُقبل من طلب الإضافة."] });
            if (request.Id.HasValue && !seenIds.Add(request.Id.Value)) throw new ApplicationConflictException("لا يمكن تكرار نفس المعرّف في طلب التعديل.");
            var kind = NormalizeKind(request.Kind, allowNull: false)!;
            var raw = Clean(request.RawValue) ?? throw new ApplicationValidationException(new Dictionary<string, string[]> { ["identifiers"] = [ProductsCatalogErrors.EmptyIdentifier] });
            var normalized = NormalizeIdentifier(raw);
            if (!seen.Add($"{kind}:{normalized}")) throw new ApplicationConflictException(ProductsCatalogErrors.DuplicateIdentifierInProduct);
            result.Add(new ValidatedIdentifier(request.Id, kind, raw, normalized, Clean(request.SourceField)));
        }
        return result;
    }

    private static void ValidateProduct(string nameAr, string? nameEn, string? scientificNameCandidate)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(nameAr)) errors["nameAr"] = ["اسم الصنف بالعربية مطلوب."];
        if (nameAr?.Trim().Length > 200) errors["nameAr"] = ["اسم الصنف بالعربية طويل أكثر من اللازم."];
        if (nameEn?.Trim().Length > 200) errors["nameEn"] = ["الاسم بالإنجليزية طويل أكثر من اللازم."];
        if (scientificNameCandidate?.Trim().Length > 200) errors["scientificNameCandidate"] = ["المادة الفعالة المرشحة طويلة أكثر من اللازم."];
        if (errors.Count > 0) throw new ApplicationValidationException(errors);
    }

    private static void ValidateLifecycle(ProductLifecycle lifecycle)
    {
        if (!Enum.IsDefined(lifecycle)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["lifecycle"] = ["حالة الصنف غير معتمدة."] });
    }

    private static void RejectSourceIdentityOnManualWorkflow(string? system, string? table, string? id)
    {
        var count = new[] { system, table, id }.Count(value => !string.IsNullOrWhiteSpace(value));
        if (count == 0) return;
        throw new ApplicationForbiddenException("هوية المصدر القديمة لا تُنشأ أو تُغيّر من شاشة الأصناف؛ استخدم مسار الاستيراد والمطابقة المصرح.");
    }

    private void EnsureIdentifierPermission()
    {
        if (!currentUser.HasPermission("products.barcode.manage")) throw new ApplicationForbiddenException(ProductsCatalogErrors.IdentifierPermissionRequired);
    }

    private async Task<uint> GetTokenAsync(Guid productId, CancellationToken cancellationToken)
        => (await dbContext.CatalogProducts.AsNoTracking()
            .Where(item => item.Id == productId)
            .Select(item => new { item.Id, Token = EF.Property<uint>(item, "xmin") })
            .SingleAsync(cancellationToken)).Token;

    private async Task<IReadOnlyDictionary<string, int>> GetCollisionCountsAsync(IReadOnlyList<string> normalizedValues, CancellationToken cancellationToken)
        => await dbContext.ProductIdentifiers.AsNoTracking().Where(item => normalizedValues.Contains(item.NormalizedValue) && item.ReviewState != "REJECTED").GroupBy(item => item.NormalizedValue).Select(group => new { group.Key, Count = group.Select(item => item.CatalogProductId).Distinct().Count() }).ToDictionaryAsync(item => item.Key, item => item.Count, cancellationToken);

    private async Task SaveWithConcurrencyAsync(CancellationToken cancellationToken)
    {
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ApplicationConflictException("الصنف اتعدل من مستخدم آخر. أعد تحميل البيانات وراجع التعديل قبل الحفظ.");
        }
        catch (DbUpdateException exception) when (exception.InnerException?.Message.Contains("catalog_products", StringComparison.OrdinalIgnoreCase) == true) { throw new ApplicationConflictException("تعذر حفظ الصنف بسبب تعارض في هوية المصدر."); }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool TryParseMoney(string? value, out decimal money)
    {
        money = 0m;
        if (!decimal.TryParse(value?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out money) || money <= 0m) return false;
        return decimal.GetBits(money)[3] >> 16 <= 4;
    }

    private static ApplicationValidationException Validation(string field, string message)
        => new(new Dictionary<string, string[]> { [field] = [message] });

    private static string NormalizeIdentifier(string value) => value.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();

    private static string? NormalizeKind(string? value, bool allowNull)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (allowNull) return null;
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["kind"] = [ProductsCatalogErrors.InvalidIdentifierKind] });
        }
        var canonical = IdentifierKinds.FirstOrDefault(item => string.Equals(item, value.Trim(), StringComparison.OrdinalIgnoreCase));
        if (canonical is null) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["kind"] = [ProductsCatalogErrors.InvalidIdentifierKind] });
        return canonical;
    }

    private static string? SourceReference(CatalogProduct product) => product.LegacySourceSystem is null ? null : $"{product.LegacySourceSystem}:{product.LegacySourceTable}:{product.LegacySourceId}";

    private static AuditEvidence SafeEvidence(CatalogProduct product, IEnumerable<ProductIdentifier> identifiers)
        => SafeEvidence(product, identifiers.Select(item => new IdentifierAuditValue(item.Kind, item.RawValue, item.SourceField, item.Provenance, item.ReviewState)));

    private static AuditEvidence SafeEvidence(CatalogProduct product, IEnumerable<ValidatedIdentifier> identifiers)
        => SafeEvidence(product, identifiers.Select(item => new IdentifierAuditValue(item.Kind, item.RawValue, item.SourceField, "MODERN", "APPROVED")));

    private static AuditEvidence SafeEvidence(CatalogProduct product, IEnumerable<IdentifierAuditValue> identifiers)
        => AuditEvidence.Fields(("nameAr", product.NameAr), ("nameEn", product.NameEn), ("scientificNameCandidate", product.ScientificNameCandidate), ("lifecycle", product.Lifecycle.ToString()), ("isExpiryTracked", product.IsExpiryTracked), ("legacySourceSystem", product.LegacySourceSystem), ("legacySourceTable", product.LegacySourceTable), ("legacySourceId", product.LegacySourceId), ("identifiers", identifiers.ToArray()));

    private sealed record ValidatedIdentifier(Guid? Id, string Kind, string RawValue, string NormalizedValue, string? SourceField);

    private sealed record IdentifierAuditValue(string Kind, string RawValue, string? SourceField, string Provenance, string ReviewState);
}
