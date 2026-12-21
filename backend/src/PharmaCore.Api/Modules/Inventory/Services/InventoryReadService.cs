using System.Globalization;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.DTOs;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;

namespace PharmaCore.Api.Modules.Inventory.Services;

public sealed class InventoryReadService(
    PharmaCoreDbContext dbContext,
    IProductsCatalogReader productsReader,
    IProductPackagingReader packagingReader,
    IClock clock,
    IPharmacyCalendar pharmacyCalendar) : IInventoryReadService
{
    public async Task<PagedResult<InventoryStockItemResponse>> QueryStockAsync(QueryInventoryStockRequest request, CancellationToken cancellationToken = default)
    {
        var products = await productsReader.SearchAsync(new QueryProductsRequest
        {
            Page = request.Page,
            PageSize = request.PageSize,
            Search = request.Search,
            Lifecycle = request.Lifecycle
        }, cancellationToken);

        if (request.StoreLocationId.HasValue && !await dbContext.StoreLocations.AsNoTracking().AnyAsync(item => item.Id == request.StoreLocationId.Value, cancellationToken))
            throw new ApplicationNotFoundException("المخزن غير موجود.");

        var productIds = products.Items.Select(item => item.Id).ToArray();
        var positions = productIds.Length == 0
            ? []
            : await LoadPositionsAsync(productIds, request.StoreLocationId, cancellationToken);
        var packaging = new Dictionary<Guid, ProductPackagingSnapshotResponse?>();
        foreach (var productId in productIds) packaging[productId] = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken);
        var items = products.Items.Select(product => MapProduct(product, positions.Where(position => position.CatalogProductId == product.Id).ToList(), request.StoreLocationId, packaging[product.Id])).ToList();
        return new PagedResult<InventoryStockItemResponse>(items, products.Page, products.PageSize, products.TotalCount);
    }

    public async Task<InventoryStockDetailResponse> GetStockAsync(Guid productId, Guid? storeLocationId = null, CancellationToken cancellationToken = default)
    {
        var product = await productsReader.GetAsync(productId, cancellationToken);
        var packaging = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken);
        var positions = await LoadPositionsAsync([productId], storeLocationId, cancellationToken);
        var item = MapProduct(product, positions, storeLocationId, packaging);
        var hasBalance = positions.Any(position => position.Balance is not null);
        var decisionGates = new[]
        {
            new InventoryDecisionGateResponse("INV-D03", "OPEN", "مصدر رصيد البداية والـcutover لم يُعتمد بعد."),
            new InventoryDecisionGateResponse("INV-D04", "OPEN", "سياسة الدقة والتحويل التشغيلي لم تُعتمد بعد."),
            new InventoryDecisionGateResponse("INV-D06", "OPEN", "سياسة إثبات الوحدة والـbatch/expiry لم تُغلق بعد.")
        };
        var positionIds = positions.Select(item => item.Id).ToArray();
        var positionTokens = positionIds.Length == 0
            ? []
            : await dbContext.StockIdentities.AsNoTracking()
                .Where(position => positionIds.Contains(position.Id))
                .Select(position => new { position.Id, Token = EF.Property<uint>(position, "xmin") })
                .ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        return new InventoryStockDetailResponse(item, hasBalance ? "ESTABLISHED" : "NOT_ESTABLISHED", hasBalance ? "الرصيد المعروض من قراءة الرصيد المعتمد لكل هوية مخزون، بدون تجميع بين وحدات أو تشغيلات مختلفة." : "لا يوجد رصيد معتمد لكل هوية قبل اعتماد مصدر الرصيد وسياسة الوحدات.", packaging, positions.Select(position => MapPosition(position, positionTokens[position.Id], packaging)).ToList(), decisionGates);
    }

    public async Task<IReadOnlyDictionary<Guid, InventoryStockDetailResponse>> GetStockForProductsAsync(IReadOnlyCollection<ProductCatalogReferenceResponse> products, Guid storeLocationId, CancellationToken cancellationToken = default)
    {
        var productList = products.ToList();
        if (productList.Count == 0) return new Dictionary<Guid, InventoryStockDetailResponse>();
        if (!await dbContext.StoreLocations.AsNoTracking().AnyAsync(item => item.Id == storeLocationId, cancellationToken)) throw new ApplicationNotFoundException("المخزن غير موجود.");

        var productIds = productList.Select(item => item.Id).Distinct().ToArray();
        var positions = await LoadPositionsAsync(productIds, storeLocationId, cancellationToken);
        var packaging = await packagingReader.GetApprovedSnapshotsAsync(productIds, cancellationToken);
        var positionIds = positions.Select(item => item.Id).ToArray();
        var positionTokens = positionIds.Length == 0
            ? new Dictionary<Guid, uint>()
            : await dbContext.StockIdentities.AsNoTracking()
                .Where(position => positionIds.Contains(position.Id))
                .Select(position => new { position.Id, Token = EF.Property<uint>(position, "xmin") })
                .ToDictionaryAsync(item => item.Id, item => item.Token, cancellationToken);
        var decisionGates = new[]
        {
            new InventoryDecisionGateResponse("INV-D03", "OPEN", "مصدر رصيد البداية والـcutover لم يُعتمد بعد."),
            new InventoryDecisionGateResponse("INV-D04", "OPEN", "سياسة الدقة والتحويل التشغيلي لم تُعتمد بعد."),
            new InventoryDecisionGateResponse("INV-D06", "OPEN", "سياسة إثبات الوحدة والـbatch/expiry لم تُغلق بعد.")
        };

        return productList.ToDictionary(product => product.Id, product =>
        {
            var productPositions = positions.Where(position => position.CatalogProductId == product.Id).ToList();
            var productPackaging = packaging[product.Id];
            var item = MapProduct(product, productPositions, storeLocationId, productPackaging);
            var hasBalance = productPositions.Any(position => position.Balance is not null);
            return new InventoryStockDetailResponse(item, hasBalance ? "ESTABLISHED" : "NOT_ESTABLISHED", hasBalance ? "الرصيد المعروض من قراءة الرصيد المعتمد لكل هوية مخزون، بدون تجميع بين وحدات أو تشغيلات مختلفة." : "لا يوجد رصيد معتمد لكل هوية قبل اعتماد مصدر الرصيد وسياسة الوحدات.", productPackaging, productPositions.Select(position => MapPosition(position, positionTokens[position.Id], productPackaging)).ToList(), decisionGates);
        });
    }

    public async Task<SellableStockQuantityResponse> GetSellableQuantityAsync(Guid productId, Guid storeLocationId, Guid unitDefinitionId, CancellationToken cancellationToken = default)
    {
        var positions = await LoadPositionsAsync([productId], storeLocationId, cancellationToken);
        if (positions.Count == 0) return new(false, null, "Unknown");
        var snapshot = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken);
        var targetLevel = snapshot?.Levels.SingleOrDefault(level => level.Unit.Id == unitDefinitionId && level.Sellable);
        if (targetLevel is null || !ExactRational.TryParseDecimal(targetLevel.UnitsPerReferenceUnit, out var targetFactor))
            return new(false, null, "Unknown");

        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var total = ExactRational.Zero;
        foreach (var position in positions)
        {
            if (position.StoreLocation.Lifecycle != StoreLocationLifecycle.Active
                || position.ExpiryDate is DateOnly expired && expired < today) continue;

            // A missing/unresolved baseline, legacy unit identity, or unresolved batch is not zero stock.
            if (position.Provenance != "MODERN" || position.Balance is null
                || position.Balance.Status is InventoryStockStatus.NotEstablished or InventoryStockStatus.UnresolvedStore
                    or InventoryStockStatus.UnresolvedUnit or InventoryStockStatus.BlockedPendingApproval)
                return new(false, null, "Unknown");

            if (position.Balance.Status == InventoryStockStatus.EstablishedZero) continue;
            var validBatch = position.BatchIdentityStatus switch
            {
                BatchIdentityStatus.Absent => position.ExpiryDate is null,
                BatchIdentityStatus.Verified or BatchIdentityStatus.ExpiryOnly => position.ExpiryDate.HasValue,
                _ => false,
            };
            if (!validBatch) return new(false, null, "Unknown");
            if (position.Balance.Status != InventoryStockStatus.Available) return new(false, null, "Unknown");
            if (!TryReadExact(position.Balance.ExactQuantityNumerator, position.Balance.ExactQuantityDenominator, position.Balance.Quantity, out var quantity))
                return new(false, null, "Unknown");
            var fromLevel = snapshot!.Levels.Where(level => level.Unit.Id == position.UnitDefinitionId).OrderBy(level => level.LevelOrder).FirstOrDefault();
            if (fromLevel is null || !ExactRational.TryParseDecimal(fromLevel.UnitsPerReferenceUnit, out var fromFactor))
                return new(false, null, "Unknown");
            total = total.Add(PackagingQuantityConverter.Convert(quantity, fromFactor, targetFactor));
        }

        var text = ExactRational.FormatAuthoritative(total.Numerator.ToString(CultureInfo.InvariantCulture), total.Denominator.ToString(CultureInfo.InvariantCulture), null)!;
        return new(true, text, total.IsZero ? "OutOfStock" : "Available");
    }

    public async Task<StockIdentityResponse> ResolveSaleStockIdentityAsync(Guid productId, Guid storeLocationId, Guid unitDefinitionId, CancellationToken cancellationToken = default)
    {
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var candidates = await dbContext.StockIdentities.AsNoTracking().Include(x => x.StoreLocation).Include(x => x.Balance)
            .Where(x => x.CatalogProductId == productId && x.StoreLocationId == storeLocationId && x.UnitDefinitionId == unitDefinitionId && x.Provenance == "MODERN" && x.StoreLocation.Lifecycle == StoreLocationLifecycle.Active && x.Balance != null && x.Balance.Status == InventoryStockStatus.Available && (x.ExpiryDate == null || x.ExpiryDate >= today) && (x.BatchIdentityStatus == BatchIdentityStatus.Verified || x.BatchIdentityStatus == BatchIdentityStatus.Absent || x.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly))
            .OrderBy(x => x.Id).ToListAsync(cancellationToken);
        if (candidates.Count == 0) throw new ApplicationConflictException("لا توجد هوية مخزون واحدة مؤهلة للبيع في المخزن المختار.");
        if (candidates.Count > 1) throw new ApplicationConflictException("يوجد أكثر من batch/صلاحية مؤهلة؛ يجب اختيار هوية المخزون صراحة قبل البيع.");
        var item = candidates[0]; var packaging = await packagingReader.GetApprovedSnapshotAsync(productId, cancellationToken); var token = await dbContext.StockIdentities.AsNoTracking().Where(x => x.Id == item.Id).Select(x => EF.Property<uint>(x, "xmin")).SingleAsync(cancellationToken); return MapPosition(item, token, packaging);
    }

    private async Task<List<StockIdentity>> LoadPositionsAsync(Guid[] productIds, Guid? storeLocationId, CancellationToken cancellationToken)
    {
        var query = dbContext.StockIdentities.AsNoTracking().Include(item => item.StoreLocation).Include(item => item.Balance).Where(item => productIds.Contains(item.CatalogProductId));
        if (storeLocationId.HasValue) query = query.Where(item => item.StoreLocationId == storeLocationId.Value);
        return await query.OrderBy(item => item.CatalogProductId).ThenBy(item => item.StoreLocationId).ThenBy(item => item.Id).ToListAsync(cancellationToken);
    }

    private InventoryStockItemResponse MapProduct(ProductCatalogReferenceResponse product, IReadOnlyList<StockIdentity> positions, Guid? requestedStoreId, ProductPackagingSnapshotResponse? packaging)
    {
        var reasons = new List<string>();
        var storeScopeStatus = requestedStoreId.HasValue ? "FILTERED_STORE" : "ALL_STORES";
        if (positions.Count == 0)
        {
            reasons.Add("INVENTORY_BASELINE_NOT_APPROVED");
            reasons.Add(requestedStoreId.HasValue ? "NO_POSITION_IN_SELECTED_STORE" : "STORE_SCOPE_NOT_ESTABLISHED");
            if (product.UnitEvidenceStatus != UnitEvidenceStatus.Approved) reasons.Add("UNIT_EVIDENCE_UNRESOLVED");
            return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, "NOT_ESTABLISHED", null, null, storeScopeStatus, "NO_APPROVED_OPENING_BALANCE", reasons);
        }

        var distinctUnits = positions.Select(item => item.UnitDefinitionId).Distinct().Count();
        if (positions.Count > 1 && distinctUnits > 1)
        {
            reasons.Add("MULTIPLE_STOCK_POSITIONS_REQUIRE_EXPLICIT_UNIT_OR_BATCH_SCOPE");
            reasons.Add("INVENTORY_BASELINE_NOT_APPROVED");
            return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, "UNRESOLVED_UNIT", null, null, storeScopeStatus, "MULTIPLE_POSITIONS", reasons);
        }

        if (positions.Count > 1)
        {
            if (requestedStoreId.HasValue && distinctUnits == 1 && positions.All(p => p.StoreLocationId == requestedStoreId.Value))
            {
                var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
                var saleable = positions.Where(p => p.Provenance == "MODERN" && p.StoreLocation.Lifecycle == StoreLocationLifecycle.Active && p.Balance?.Status == InventoryStockStatus.Available && (p.ExpiryDate is null || p.ExpiryDate >= today) && p.BatchIdentityStatus is BatchIdentityStatus.Absent or BatchIdentityStatus.Verified or BatchIdentityStatus.ExpiryOnly).ToList();
                var quantityTotal = saleable.Sum(p => p.Balance!.Quantity ?? 0m);
                reasons.Add("MULTIPLE_STOCK_POSITIONS_REQUIRE_EXPLICIT_BATCH_OR_EXPIRY_SCOPE");
                return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage,
                    saleable.Count > 0 && quantityTotal > 0 ? "AVAILABLE" : "UNAVAILABLE", FormatOperational(quantityTotal), distinctUnits == 1 ? positions[0].UnitDefinitionId.ToString() : null,
                    "FILTERED_STORE", "LEGACY_OPENING_SNAPSHOT", reasons, requestedStoreId, positions[0].StoreLocation.NameAr, null, null, BatchIdentityStatus.NotSupplied, positions[0].UnitDefinitionId, saleable.Select(p => p.Balance!.AsOfUtc).Max(), FormatOperational(quantityTotal), null);
            }
            reasons.Add("MULTIPLE_STOCK_POSITIONS_REQUIRE_EXPLICIT_BATCH_OR_EXPIRY_SCOPE");
            reasons.Add("INVENTORY_BASELINE_NOT_APPROVED");
            return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, "NOT_ESTABLISHED", null, null, storeScopeStatus, "MULTIPLE_POSITIONS", reasons);
        }

        var position = positions[0];
        var status = position.Provenance == "LEGACY_EVIDENCE" ? InventoryStockStatus.UnresolvedUnit : position.Balance?.Status ?? (position.StoreLocation.Lifecycle == StoreLocationLifecycle.Active ? InventoryStockStatus.NotEstablished : InventoryStockStatus.UnresolvedStore);
        if (position.ExpiryDate is DateOnly expiry && expiry < pharmacyCalendar.GetBusinessDate(clock.UtcNow))
            return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, "UNAVAILABLE", position.Balance?.Quantity?.ToString(CultureInfo.InvariantCulture), position.UnitDefinitionId.ToString(), requestedStoreId.HasValue ? "FILTERED_STORE" : "SINGLE_POSITION", position.Balance?.EvidenceSource ?? "NO_APPROVED_OPENING_BALANCE", ["EXPIRED_POSITION_NOT_SELLABLE"], position.StoreLocationId, position.StoreLocation.NameAr, position.Id, position.ExpiryDate, position.BatchIdentityStatus, position.UnitDefinitionId, position.Balance?.AsOfUtc, FormatOperational(position.Balance?.Quantity), FormatPackagingDisplay(position, packaging), position.Balance?.ExactQuantityNumerator, position.Balance?.ExactQuantityDenominator);
        if (position.Balance is null) reasons.Add("INVENTORY_BASELINE_NOT_APPROVED");
        if (position.Provenance == "LEGACY_EVIDENCE") reasons.Add("LEGACY_UNIT_MAPPING_REQUIRES_RECONCILIATION");
        var quantity = position.Balance is null ? null : FormatQuantity(position.Balance.ExactQuantityNumerator, position.Balance.ExactQuantityDenominator, position.Balance.Quantity);
        return new InventoryStockItemResponse(product.Id, product.NameAr, product.NameEn, product.Lifecycle, product.PrimaryIdentifier, product.IdentifierCount, product.HasAmbiguousIdentifier, product.UnitEvidenceStatus, product.UnitEvidenceMessage, status.ToString().ToUpperInvariant(), quantity, position.Balance is null ? null : position.UnitDefinitionId.ToString(), requestedStoreId.HasValue ? "FILTERED_STORE" : "SINGLE_POSITION", position.Balance?.EvidenceSource ?? "NO_APPROVED_OPENING_BALANCE", reasons, position.StoreLocationId, position.StoreLocation.NameAr, position.Id, position.ExpiryDate, position.BatchIdentityStatus, position.UnitDefinitionId, position.Balance?.AsOfUtc, FormatOperational(position.Balance?.Quantity), FormatPackagingDisplay(position, packaging), position.Balance?.ExactQuantityNumerator, position.Balance?.ExactQuantityDenominator);
    }

    private static StockIdentityResponse MapPosition(StockIdentity item, uint concurrencyToken, ProductPackagingSnapshotResponse? packaging)
    {
        var status = item.Provenance == "LEGACY_EVIDENCE" ? InventoryStockStatus.UnresolvedUnit : item.Balance?.Status ?? (item.StoreLocation.Lifecycle == StoreLocationLifecycle.Active ? InventoryStockStatus.NotEstablished : InventoryStockStatus.UnresolvedStore);
        var quantity = item.Balance is null ? null : FormatQuantity(item.Balance.ExactQuantityNumerator, item.Balance.ExactQuantityDenominator, item.Balance.Quantity);
        return new StockIdentityResponse(item.Id, item.CatalogProductId, item.StoreLocationId, item.UnitDefinitionId, item.ExpiryDate, item.BatchIdentityStatus, item.BatchReference, item.LegacyCounterId, item.Provenance, item.SourceIdentityKey, item.LegacySourceSystem, item.LegacySourceTable, item.LegacySourceId, status, quantity, item.Balance?.EvidenceSource ?? "NO_APPROVED_OPENING_BALANCE", item.Balance?.AsOfUtc, concurrencyToken, item.Balance?.ExactQuantityNumerator, item.Balance?.ExactQuantityDenominator, FormatOperational(item.Balance?.Quantity), FormatPackagingDisplay(item, packaging));
    }

    private static string FormatDecimal(decimal value) => ExactRational.FormatDecimal(value);
    private static string? FormatOperational(decimal? value) => value.HasValue ? FormatDecimal(value.Value) : null;
    private static string? FormatQuantity(string? numerator, string? denominator, decimal? operational)
        => ExactRational.FormatAuthoritative(numerator, denominator, operational);

    private static string? FormatPackagingDisplay(StockIdentity identity, ProductPackagingSnapshotResponse? packaging)
    {
        if (identity.Balance is null || packaging is null || !TryReadExact(identity.Balance.ExactQuantityNumerator, identity.Balance.ExactQuantityDenominator, identity.Balance.Quantity, out var quantity)) return null;
        // A legacy dictionary may reuse the same unit definition at multiple package
        // levels. The stock unit is explicitly source unit1, so prefer its level 1.
        var identityLevel = packaging.Levels.Where(level => level.Unit.Id == identity.UnitDefinitionId).OrderBy(level => level.LevelOrder).FirstOrDefault();
        if (identityLevel is null || !ExactRational.TryParseDecimal(identityLevel.UnitsPerReferenceUnit, out var identityFactor)) return null;
        var referenceQuantity = PackagingQuantityConverter.Convert(quantity, identityFactor, ExactRational.FromDecimal(1m));
        var negative = referenceQuantity.IsNegative;
        if (negative) referenceQuantity = referenceQuantity.Multiply(ExactRational.FromDecimal(-1m));
        var remaining = referenceQuantity;
        var parts = new List<string>();
        foreach (var level in packaging.Levels.OrderBy(item => item.LevelOrder))
        {
            if (!ExactRational.TryParseDecimal(level.UnitsPerReferenceUnit, out var factor)) continue;
            var scaled = remaining.Multiply(factor);
            var whole = scaled.Numerator / scaled.Denominator;
            parts.Add($"{whole.ToString(CultureInfo.InvariantCulture)} {level.Unit.NameAr}");
            if (whole != 0) remaining = remaining.Subtract(PackagingQuantityConverter.Convert(new ExactRational(whole, 1), factor, ExactRational.FromDecimal(1m)));
        }
        if (!remaining.IsZero) parts.Add($"{remaining} من الوحدة المرجعية");
        return (negative ? "-" : string.Empty) + string.Join("، ", parts);
    }

    private static bool TryReadExact(string? numerator, string? denominator, decimal? fallback, out ExactRational value)
    {
        if (BigInteger.TryParse(numerator, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)
            && BigInteger.TryParse(denominator, NumberStyles.None, CultureInfo.InvariantCulture, out var d)
            && ExactRational.TryCreate(n, d, out value)) return true;
        if (fallback.HasValue) { value = ExactRational.FromDecimal(fallback.Value); return true; }
        value = ExactRational.Zero;
        return false;
    }
}
