using System.Data;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R13 inventory: movement card, stocktake variances, shortages and
/// the improved expiry / slow-moving / valuation / losses surfaces. One
/// backend definition per number (dictionary §13): posted movements only,
/// Africa/Cairo business dates, exact rational quantities in one named unit,
/// unknown cost/value disclosed and never zero, cost/employee/supplier sides
/// masked (null) without their permission in rows, totals and exports.
/// Screen, print, CSV, XLSX and PDF consume these same DTO rows.</summary>
public sealed partial class ReportsService
{
    private static bool CanR13Cost(ISet<string> permissions) =>
        permissions.Contains("reports.cost.view") || permissions.Contains("purchases.financial.view");

    private static ExactRational R13Exact(string? numerator, string? denominator, decimal? fallback = null) =>
        ExactQty(numerator, denominator, fallback) ?? ExactRational.Zero;

    private static bool R13HasExact(string? numerator, string? denominator, decimal? fallback = null) =>
        ExactQty(numerator, denominator, fallback).HasValue;

    private static ExactRational R13Abs(ExactRational value) =>
        value.IsNegative ? value.Multiply(ExactRational.FromDecimal(-1m)) : value;

    private static int R13Compare(ExactRational left, ExactRational right) =>
        (left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator);

    private static ExactRational R13MaxZero(ExactRational value) =>
        value.IsNegative ? ExactRational.Zero : value;

    private static string LossReasonLabelAr(string? reason) => reason switch
    {
        "ExpiryWriteOff" => "هالك انتهاء صلاحية",
        "DamageWriteOff" => "هالك تلف",
        "DestructionWriteOff" => "إتلاف معتمد",
        "ShortageWriteOff" => "عجز معتمد",
        "OtherAuthorizedLoss" => "هالك معتمد آخر",
        "CountCorrection" => "تصحيح جرد (مش هالك)",
        null => "بدون سبب هالك",
        _ => reason,
    };

    private static string CostStatusLabelAr(string? status) => status switch
    {
        "Verified" or "Known" => "تكلفة معروفة",
        "VerifiedZero" => "صفر تكلفة مؤكد",
        "Partial" => "تكلفة جزئية",
        "Unknown" => "تكلفة غير محسومة",
        "Unavailable" => "دليل التكلفة غير متاح",
        null => "محجوب بالصلاحية",
        _ => status,
    };

    private void R13Page(int page, int pageSize)
    {
        if (page < 1) throw InvalidField("page", "رقم الصفحة غير صحيح.");
        R9PageSize(pageSize);
    }

    private static IReadOnlyList<T> R13PageItems<T>(IReadOnlyList<T> rows, int page, int pageSize) =>
        rows.Skip((page - 1) * pageSize).Take(pageSize).ToArray();

    /// <summary>Approved packaging levels per product (reference = level 1).</summary>
    private async Task<Dictionary<Guid, List<ProductPackagingLevel>>> ApprovedLevelsAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken ct)
    {
        if (productIds.Count == 0) return [];
        var definitions = await db.ProductPackagingDefinitions.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId) && x.Status == PackagingDefinitionStatus.Approved)
            .OrderByDescending(x => x.VersionNumber).ToListAsync(ct);
        var latest = definitions.GroupBy(x => x.CatalogProductId)
            .ToDictionary(g => g.Key, g => g.First());
        var definitionIds = latest.Values.Select(x => x.Id).ToArray();
        var levels = await db.ProductPackagingLevels.AsNoTracking()
            .Where(x => definitionIds.Contains(x.ProductPackagingDefinitionId))
            .OrderBy(x => x.LevelOrder).ToListAsync(ct);
        return latest.ToDictionary(pair => pair.Key,
            pair => levels.Where(x => x.ProductPackagingDefinitionId == pair.Value.Id).ToList());
    }

    private static ExactRational? LevelFactor(ProductPackagingLevel? level) =>
        level is not null && ExactRational.TryParseDecimal(
            level.UnitsPerReferenceUnit.ToString(CultureInfo.InvariantCulture), out var factor) && !factor.IsZero
            ? factor : null;

    /// <summary>Convert a quantity between two units of one product using only
    /// the approved packaging definition; null when conversion is unproven.</summary>
    private static ExactRational? ConvertApproved(
        IReadOnlyList<ProductPackagingLevel>? levels, Guid fromUnitId, Guid toUnitId, ExactRational quantity)
    {
        if (fromUnitId == toUnitId) return quantity;
        if (levels is null) return null;
        var from = LevelFactor(levels.FirstOrDefault(x => x.UnitDefinitionId == fromUnitId));
        var to = LevelFactor(levels.FirstOrDefault(x => x.UnitDefinitionId == toUnitId));
        if (from is null || to is null) return null;
        return PackagingQuantityConverter.Convert(quantity, from.Value, to.Value);
    }

    private sealed record R13Position(
        StockIdentity Identity, StockBalance? Balance, StoreLocation Store, bool Sellable);

    private async Task<List<R13Position>> LoadPositionsAsync(
        IReadOnlyCollection<Guid>? productIds, Guid? storeId, CancellationToken ct)
    {
        var businessDate = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var query = from identity in db.StockIdentities.AsNoTracking()
                    join store in db.StoreLocations.AsNoTracking()
                        on identity.StoreLocationId equals store.Id
                    join balance in db.StockBalances.AsNoTracking()
                        on identity.Id equals balance.StockIdentityId into balances
                    from balance in balances.DefaultIfEmpty()
                    select new { Identity = identity, Store = store, Balance = balance };
        if (productIds is { Count: > 0 }) query = query.Where(x => productIds.Contains(x.Identity.CatalogProductId));
        if (storeId.HasValue) query = query.Where(x => x.Identity.StoreLocationId == storeId.Value);
        var rows = await query.ToListAsync(ct);
        return rows.Select(row => new R13Position(row.Identity, row.Balance, row.Store,
            row.Balance is { Status: InventoryStockStatus.Available }
            && row.Store.Lifecycle == StoreLocationLifecycle.Active
            && row.Identity.Provenance == "MODERN"
            && ((row.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent && row.Identity.ExpiryDate is null)
                || (row.Identity.BatchIdentityStatus is BatchIdentityStatus.Verified or BatchIdentityStatus.ExpiryOnly
                    && row.Identity.ExpiryDate is { } expiry && expiry >= businessDate)))).ToList();
    }

    /// <summary>Sellable quantity of one product/store in one unit, with the
    /// exact rule of InventoryReadService.GetSellableQuantityAsync: any
    /// unresolved position makes the whole quantity unknown, never zero;
    /// expired / inactive-store positions are excluded, established zero is
    /// known zero. Conversion only through approved packaging.</summary>
    private static (bool Known, ExactRational Quantity, string Status) SellableQuantity(
        IReadOnlyList<R13Position> positions, IReadOnlyList<ProductPackagingLevel>? levels,
        Guid unitId, DateOnly businessDate)
    {
        if (positions.Count == 0) return (false, ExactRational.Zero, "Unknown");
        var targetLevel = levels?.FirstOrDefault(x => x.UnitDefinitionId == unitId && x.Sellable);
        if (targetLevel is null && positions.Any(x => x.Identity.UnitDefinitionId != unitId))
            return (false, ExactRational.Zero, "Unknown");
        var total = ExactRational.Zero;
        foreach (var position in positions)
        {
            if (position.Store.Lifecycle != StoreLocationLifecycle.Active
                || position.Identity.ExpiryDate is { } expired && expired < businessDate) continue;
            if (position.Identity.Provenance != "MODERN" || position.Balance is null
                || position.Balance.Status is InventoryStockStatus.NotEstablished
                    or InventoryStockStatus.UnresolvedStore or InventoryStockStatus.UnresolvedUnit
                    or InventoryStockStatus.BlockedPendingApproval)
                return (false, ExactRational.Zero, "Unknown");
            if (position.Balance.Status == InventoryStockStatus.EstablishedZero) continue;
            var validBatch = position.Identity.BatchIdentityStatus switch
            {
                BatchIdentityStatus.Absent => position.Identity.ExpiryDate is null,
                BatchIdentityStatus.Verified or BatchIdentityStatus.ExpiryOnly => position.Identity.ExpiryDate.HasValue,
                _ => false,
            };
            if (!validBatch || position.Balance.Status != InventoryStockStatus.Available)
                return (false, ExactRational.Zero, "Unknown");
            if (!R13HasExact(position.Balance.ExactQuantityNumerator,
                    position.Balance.ExactQuantityDenominator, position.Balance.Quantity))
                return (false, ExactRational.Zero, "Unknown");
            var quantity = R13Exact(position.Balance.ExactQuantityNumerator,
                position.Balance.ExactQuantityDenominator, position.Balance.Quantity);
            var converted = ConvertApproved(levels, position.Identity.UnitDefinitionId, unitId, quantity);
            if (converted is null) return (false, ExactRational.Zero, "Unknown");
            total = total.Add(converted.Value);
        }
        return (true, total, total.IsZero ? "OutOfStock" : "Available");
    }

    /// <summary>Known cost value per stock identity from remaining verified
    /// cost layers (the valuation definition); unknown stays disclosed.</summary>
    private async Task<Dictionary<Guid, (decimal KnownValue, int KnownLayers, int UnknownLayers)>>
        CostByIdentityAsync(IReadOnlyCollection<Guid> identityIds, CancellationToken ct)
    {
        if (identityIds.Count == 0) return [];
        var layers = await db.InventoryCostLayers.AsNoTracking()
            .Where(x => identityIds.Contains(x.StockIdentityId) && x.RemainingQuantityNumerator != "0")
            .ToListAsync(ct);
        return layers.GroupBy(x => x.StockIdentityId).ToDictionary(g => g.Key, g => (
            g.Where(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                .Sum(x => x.RemainingValue ?? 0m),
            g.Count(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero),
            g.Count(x => x.Status is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero))));
    }

    /// <summary>Active public price per (product, unit); missing price is
    /// unknown value, never zero.</summary>
    private async Task<Dictionary<(Guid ProductId, Guid UnitId), decimal>> ActivePricesAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken ct)
    {
        if (productIds.Count == 0) return [];
        var prices = await db.ProductSalePrices.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId)
                && x.Status == SalePriceStatus.Active && x.EffectiveToUtc == null)
            .OrderByDescending(x => x.EffectiveFromUtc).ToListAsync(ct);
        var result = new Dictionary<(Guid, Guid), decimal>();
        foreach (var price in prices)
            result.TryAdd((price.CatalogProductId, price.UnitDefinitionId), price.Price);
        return result;
    }

    private async Task<Dictionary<Guid, string?>> ItemCodesAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken ct)
    {
        if (productIds.Count == 0) return [];
        var identifiers = await db.ProductIdentifiers.AsNoTracking()
            .Where(x => productIds.Contains(x.CatalogProductId)).ToListAsync(ct);
        var legacy = await db.CatalogProducts.AsNoTracking()
            .Where(x => productIds.Contains(x.Id))
            .Select(x => new { x.Id, x.LegacySourceId }).ToListAsync(ct);
        return legacy.ToDictionary(x => x.Id, x =>
            ResolveItemCode(identifiers.Where(i => i.CatalogProductId == x.Id).ToArray(), x.LegacySourceId).Code);
    }

    private static string? SourcePath(string sourceModule, string sourceDocumentId, Guid productId)
    {
        if (!Guid.TryParse(sourceDocumentId, out var documentId)) return null;
        return sourceModule.ToLowerInvariant() switch
        {
            "sales" => $"/sales/invoices/{documentId}",
            "purchases" or "supplierspurchases" => $"/purchases/{documentId}",
            "inventory" => $"/reports/stock-movements?productId={productId}",
            _ => null,
        };
    }

    private static string SourceLabelAr(string sourceModule, string movementType) =>
        sourceModule.ToLowerInvariant() switch
        {
            "sales" => movementType == "SalesReturn" ? "مرتجع بيع" : "فاتورة بيع",
            "purchases" or "supplierspurchases" => movementType == "PurchaseReturn" ? "مرتجع مشتريات" : "فاتورة شراء / استلام",
            "inventory" => "حركة مخزون / جرد",
            _ => sourceModule,
        };

    // ---------- Movement card ----------

    public async Task<StockMovementsResponse> StockMovementsAsync(
        StockMovementsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R13Page(request.Page, request.PageSize);
        var (from, to) = R9Period(request.From, request.To);
        var includeCost = CanR13Cost(permissions);
        var includeEmployee = CanEmployee(permissions);
        StockMovementType? movementType = null;
        if (!string.IsNullOrWhiteSpace(request.MovementType))
        {
            if (!Enum.TryParse<StockMovementType>(request.MovementType, true, out var parsed)
                || !Enum.IsDefined(parsed))
                throw InvalidField("movementType", "نوع الحركة غير معروف.");
            movementType = parsed;
        }
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var search = NormalizeSearch(request.Search);

        var scope = db.StockMovements.AsNoTracking()
            .Where(x => x.State == StockMovementState.Posted);
        if (request.ProductId.HasValue) scope = scope.Where(x => x.CatalogProductId == request.ProductId.Value);
        if (request.StoreId.HasValue) scope = scope.Where(x => x.StoreLocationId == request.StoreId.Value);
        if (request.UnitId.HasValue)
            scope = scope.Where(x => db.StockIdentities.Any(i => i.Id == x.StockIdentityId
                && i.UnitDefinitionId == request.UnitId.Value));
        if (movementType.HasValue) scope = scope.Where(x => x.MovementType == movementType.Value);
        if (search is not null)
        {
            var pattern = $"%{EscapeLike(search)}%";
            scope = scope.Where(x => x.SourceDocumentId.Contains(search)
                || db.CatalogProducts.Any(p => p.Id == x.CatalogProductId
                    && (EF.Functions.ILike(p.NameAr, pattern, "\\")
                        || (p.NameEn != null && EF.Functions.ILike(p.NameEn, pattern, "\\"))))
                || db.ProductIdentifiers.Any(i => i.CatalogProductId == x.CatalogProductId
                    && EF.Functions.ILike(i.NormalizedValue, pattern, "\\"))
                || db.StockIdentities.Any(i => i.Id == x.StockIdentityId
                    && i.BatchReference != null && EF.Functions.ILike(i.BatchReference, pattern, "\\")));
        }

        var periodMovements = await scope
            .Where(x => x.EffectiveAtUtc >= fromUtc && x.EffectiveAtUtc < untilUtc)
            .OrderBy(x => x.EffectiveAtUtc).ThenBy(x => x.Id)
            .Take(10_001).ToListAsync(ct);
        if (periodMovements.Count > 10_000)
            throw ExportLimit("حركات الفترة أكبر من الحد الآمن (10,000 حركة). ضيّق الفترة أو اختار صنفًا/مخزنًا.");
        // Opening needs every posted movement before the period for the same
        // identities; bounded the same way so a number is never partial.
        var identityIds = periodMovements.Select(x => x.StockIdentityId).Distinct().ToArray();
        var priorMovements = identityIds.Length == 0
            ? new List<StockMovement>()
            : await db.StockMovements.AsNoTracking()
                .Where(x => x.State == StockMovementState.Posted
                    && identityIds.Contains(x.StockIdentityId) && x.EffectiveAtUtc < fromUtc)
                .OrderBy(x => x.EffectiveAtUtc).ThenBy(x => x.Id)
                .Take(50_001).ToListAsync(ct);
        if (priorMovements.Count > 50_000)
            throw ExportLimit("تاريخ الحركات قبل الفترة أكبر من الحد الآمن لحساب رصيد أول الفترة. اختار صنفًا محددًا.");

        var productIds = periodMovements.Select(x => x.CatalogProductId).Distinct().ToArray();
        var products = await db.CatalogProducts.AsNoTracking()
            .Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var identities = await db.StockIdentities.AsNoTracking()
            .Where(x => identityIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var balances = await db.StockBalances.AsNoTracking()
            .Where(x => identityIds.Contains(x.StockIdentityId))
            .ToDictionaryAsync(x => x.StockIdentityId, ct);
        var storeIds = periodMovements.Select(x => x.StoreLocationId).Distinct().ToArray();
        var stores = await db.StoreLocations.AsNoTracking()
            .Where(x => storeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var unitIds = identities.Values.Select(x => x.UnitDefinitionId)
            .Concat(periodMovements.Select(x => x.UnitDefinitionId)).Distinct().ToArray();
        var units = await db.UnitDefinitions.AsNoTracking()
            .Where(x => unitIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr, ct);
        var itemCodes = await ItemCodesAsync(productIds, ct);
        var actorNames = await UserNamesAsync(periodMovements.Select(x => x.ActorUserId), includeEmployee, ct);
        var levels = await ApprovedLevelsAsync(productIds, ct);

        static bool AffectsBalance(StockMovement movement) =>
            movement.MovementType is not (StockMovementType.SalesReturn or StockMovementType.PurchaseReturn)
            || movement.ReturnDisposition == ReturnStockDisposition.Available
            || movement.ReversalOfMovementId.HasValue;
        static ExactRational Effect(StockMovement movement) =>
            R13Exact(movement.ExactQuantityNumerator, movement.ExactQuantityDenominator, movement.Quantity);
        static ExactRational BalanceEffect(StockMovement movement) =>
            AffectsBalance(movement) ? Effect(movement) : ExactRational.Zero;

        var openingByIdentity = priorMovements.GroupBy(x => x.StockIdentityId)
            .ToDictionary(g => g.Key, g => g.Aggregate(ExactRational.Zero,
                (sum, x) => sum.Add(BalanceEffect(x))));
        var runningByIdentity = new Dictionary<Guid, ExactRational>(openingByIdentity);
        var runningAfter = new Dictionary<Guid, ExactRational>();
        foreach (var movement in periodMovements)
        {
            var current = runningByIdentity.GetValueOrDefault(movement.StockIdentityId);
            current = current.Add(BalanceEffect(movement));
            runningByIdentity[movement.StockIdentityId] = current;
            runningAfter[movement.Id] = current;
        }

        // Known cost per movement from cost-movement evidence (masked side).
        var costByMovement = new Dictionary<Guid, (decimal Known, bool HasUnknown, bool HasEvidence)>();
        if (includeCost && periodMovements.Count > 0)
        {
            var movementIds = periodMovements.Select(x => x.Id).ToArray();
            var costMovements = await db.InventoryCostMovements.AsNoTracking()
                .Where(x => x.StockMovementId.HasValue && movementIds.Contains(x.StockMovementId.Value))
                .ToListAsync(ct);
            costByMovement = costMovements.GroupBy(x => x.StockMovementId!.Value)
                .ToDictionary(g => g.Key, g => (
                    g.Where(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                        .Sum(x => x.Amount ?? 0m),
                    g.Any(x => x.Status is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)),
                    true));
        }

        StockMovementRowDto MapRow(StockMovement movement)
        {
            var identity = identities[movement.StockIdentityId];
            var product = products[movement.CatalogProductId];
            var effect = Effect(movement);
            var affects = AffectsBalance(movement);
            var cost = costByMovement.GetValueOrDefault(movement.Id);
            var costStatus = !includeCost ? null
                : !cost.HasEvidence ? "Unavailable"
                : cost.HasUnknown && cost.Known == 0m ? "Unknown"
                : cost.HasUnknown ? "Partial" : "Verified";
            return new StockMovementRowDto(
                movement.Id, movement.EffectiveAtUtc,
                pharmacyCalendar.GetBusinessDate(movement.EffectiveAtUtc).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                movement.CatalogProductId, product.NameAr, product.NameEn,
                itemCodes.GetValueOrDefault(movement.CatalogProductId),
                movement.StoreLocationId, stores.GetValueOrDefault(movement.StoreLocationId, "مخزن غير معروف"),
                movement.StockIdentityId, identity.UnitDefinitionId,
                units.GetValueOrDefault(identity.UnitDefinitionId, "وحدة غير معروفة"),
                identity.ExpiryDate, identity.BatchReference, identity.BatchIdentityStatus.ToString(),
                movement.MovementType.ToString(), MovementTypeLabelAr(movement.MovementType.ToString()),
                movement.ReversalOfMovementId.HasValue,
                movement.LossReason == InventoryLossReason.CountCorrection,
                movement.LossReason?.ToString(),
                movement.LossReason.HasValue ? LossReasonLabelAr(movement.LossReason.Value.ToString()) : null,
                QtyText(effect), effect.IsNegative ? "out" : effect.IsZero ? "zero" : "in", affects,
                affects ? null : "مرتجع غير متاح للبيع — لا يغيّر الرصيد القابل للبيع",
                movement.RequestedQuantityText,
                movement.UnitDefinitionId == identity.UnitDefinitionId ? null : movement.UnitDefinitionId,
                movement.UnitDefinitionId == identity.UnitDefinitionId
                    ? null : units.GetValueOrDefault(movement.UnitDefinitionId),
                QtyText(runningAfter[movement.Id]),
                R13HasExact(movement.BalanceBeforeExactNumerator, movement.BalanceBeforeExactDenominator)
                    ? QtyText(R13Exact(movement.BalanceBeforeExactNumerator, movement.BalanceBeforeExactDenominator)) : null,
                R13HasExact(movement.BalanceAfterExactNumerator, movement.BalanceAfterExactDenominator)
                    ? QtyText(R13Exact(movement.BalanceAfterExactNumerator, movement.BalanceAfterExactDenominator)) : null,
                movement.SourceModule, movement.SourceDocumentId, movement.SourceLineId,
                SourceLabelAr(movement.SourceModule, movement.MovementType.ToString()),
                SourcePath(movement.SourceModule, movement.SourceDocumentId, movement.CatalogProductId),
                includeEmployee ? movement.ActorUserId : null,
                UserName(actorNames, movement.ActorUserId, includeEmployee),
                movement.Reason,
                costStatus, includeCost ? CostStatusLabelAr(costStatus) : null,
                includeCost && cost.HasEvidence && (cost.Known != 0m || !cost.HasUnknown)
                    ? Fmt(cost.Known) : null);
        }

        var allRows = periodMovements.Select(MapRow).ToList();
        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var sorted = (request.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "product" => descending
                ? allRows.OrderByDescending(x => x.ProductNameAr, StringComparer.Ordinal).ThenByDescending(x => x.EffectiveAtUtc).ThenByDescending(x => x.MovementId).ToList()
                : allRows.OrderBy(x => x.ProductNameAr, StringComparer.Ordinal).ThenBy(x => x.EffectiveAtUtc).ThenBy(x => x.MovementId).ToList(),
            "quantity" => descending
                ? allRows.OrderByDescending(x => R13Abs(Effect(periodMovements.First(m => m.Id == x.MovementId)))).ThenByDescending(x => x.MovementId).ToList()
                : allRows.OrderBy(x => R13Abs(Effect(periodMovements.First(m => m.Id == x.MovementId)))).ThenBy(x => x.MovementId).ToList(),
            "occurred" or null or "" => descending
                ? allRows.OrderByDescending(x => x.EffectiveAtUtc).ThenByDescending(x => x.MovementId).ToList()
                : allRows.OrderBy(x => x.EffectiveAtUtc).ThenBy(x => x.MovementId).ToList(),
            _ => throw InvalidField("sortBy", "ترتيب كارت الحركة غير معروف."),
        };

        var byType = periodMovements
            .GroupBy(x => (Type: x.MovementType.ToString(), UnitId: identities[x.StockIdentityId].UnitDefinitionId))
            .Select(g => new StockMovementTypeTotalDto(
                g.Key.Type, MovementTypeLabelAr(g.Key.Type), g.Key.UnitId,
                units.GetValueOrDefault(g.Key.UnitId, "وحدة غير معروفة"), g.Count(),
                QtyText(g.Where(x => !Effect(x).IsNegative).Aggregate(ExactRational.Zero, (s, x) => s.Add(Effect(x)))),
                QtyText(R13Abs(g.Where(x => Effect(x).IsNegative).Aggregate(ExactRational.Zero, (s, x) => s.Add(Effect(x))))),
                QtyText(g.Aggregate(ExactRational.Zero, (s, x) => s.Add(BalanceEffect(x))))))
            .OrderBy(x => x.MovementTypeLabelAr, StringComparer.Ordinal)
            .ThenBy(x => x.UnitNameAr, StringComparer.Ordinal).ToArray();
        var knownCostMovements = costByMovement.Count(x => x.Value.HasEvidence && !x.Value.HasUnknown);
        var totals = new StockMovementsTotalsDto(
            periodMovements.Count, productIds.Length, identityIds.Length, byType,
            UnitQuantities(periodMovements.Select(x => (
                identities[x.StockIdentityId].UnitDefinitionId,
                units.GetValueOrDefault(identities[x.StockIdentityId].UnitDefinitionId, "وحدة غير معروفة"),
                BalanceEffect(x)))).Select(x => new R13UnitQuantityDto(x.UnitId, x.UnitNameAr, x.QuantityText)).ToArray(),
            periodMovements.Count(x => x.ReversalOfMovementId.HasValue),
            periodMovements.Count(x => x.LossReason == InventoryLossReason.CountCorrection),
            periodMovements.Count(x => !AffectsBalance(x)),
            includeCost && costByMovement.Count > 0
                ? Fmt(costByMovement.Values.Sum(x => x.Known)) : null,
            includeCost ? knownCostMovements : null,
            includeCost ? periodMovements.Count - knownCostMovements : null);

        var identitySummaries = identityIds.Select(identityId =>
        {
            var identity = identities[identityId];
            var movements = periodMovements.Where(x => x.StockIdentityId == identityId).ToArray();
            var opening = openingByIdentity.GetValueOrDefault(identityId);
            var inQty = movements.Where(x => AffectsBalance(x) && !Effect(x).IsNegative
                    && x.MovementType != StockMovementType.Adjustment && !x.ReversalOfMovementId.HasValue)
                .Aggregate(ExactRational.Zero, (s, x) => s.Add(Effect(x)));
            var outQty = R13Abs(movements.Where(x => AffectsBalance(x) && Effect(x).IsNegative
                    && x.MovementType != StockMovementType.Adjustment && !x.ReversalOfMovementId.HasValue)
                .Aggregate(ExactRational.Zero, (s, x) => s.Add(Effect(x))));
            var adjustmentNet = movements.Where(x => x.MovementType == StockMovementType.Adjustment
                    && !x.ReversalOfMovementId.HasValue)
                .Aggregate(ExactRational.Zero, (s, x) => s.Add(BalanceEffect(x)));
            var reversalNet = movements.Where(x => x.ReversalOfMovementId.HasValue)
                .Aggregate(ExactRational.Zero, (s, x) => s.Add(BalanceEffect(x)));
            var nonBalance = movements.Where(x => !AffectsBalance(x))
                .Aggregate(ExactRational.Zero, (s, x) => s.Add(Effect(x)));
            var closing = opening.Add(inQty).Subtract(outQty).Add(adjustmentNet).Add(reversalNet);
            var balance = balances.GetValueOrDefault(identityId);
            var currentKnown = balance is not null && R13HasExact(balance.ExactQuantityNumerator,
                balance.ExactQuantityDenominator, balance.Quantity);
            var current = currentKnown
                ? R13Exact(balance!.ExactQuantityNumerator, balance.ExactQuantityDenominator, balance.Quantity)
                : (ExactRational?)null;
            // Closing of the period only equals the live balance when the
            // period ends today; the unexplained difference is always shown.
            var unexplained = current.HasValue && to >= pharmacyCalendar.GetBusinessDate(clock.UtcNow)
                ? current.Value.Subtract(closing) : (ExactRational?)null;
            var productLevels = levels.GetValueOrDefault(identity.CatalogProductId);
            var referenceLevel = productLevels?.OrderBy(x => x.LevelOrder).FirstOrDefault();
            var referenceQty = referenceLevel is null ? null
                : ConvertApproved(productLevels, identity.UnitDefinitionId, referenceLevel.UnitDefinitionId, closing);
            return new StockMovementIdentitySummaryDto(
                identityId, identity.CatalogProductId, products[identity.CatalogProductId].NameAr,
                identity.StoreLocationId, stores.GetValueOrDefault(identity.StoreLocationId, "مخزن غير معروف"),
                identity.UnitDefinitionId, units.GetValueOrDefault(identity.UnitDefinitionId, "وحدة غير معروفة"),
                identity.ExpiryDate, identity.BatchReference, identity.BatchIdentityStatus.ToString(),
                balance?.Status.ToString() ?? "NotEstablished",
                QtyText(opening), QtyText(inQty), QtyText(outQty), QtyText(adjustmentNet),
                QtyText(reversalNet), QtyText(nonBalance), QtyText(closing),
                current.HasValue ? QtyText(current.Value) : null,
                unexplained.HasValue ? QtyText(unexplained.Value) : null,
                unexplained.HasValue && unexplained.Value.IsZero,
                referenceQty.HasValue && referenceLevel!.UnitDefinitionId != identity.UnitDefinitionId
                    ? QtyText(referenceQty.Value) : null,
                referenceQty.HasValue && referenceLevel!.UnitDefinitionId != identity.UnitDefinitionId
                    ? units.GetValueOrDefault(referenceLevel.UnitDefinitionId) : null,
                referenceQty.HasValue && referenceLevel!.UnitDefinitionId != identity.UnitDefinitionId
                    ? "محسوب بالعبوة المعتمدة للصنف — للمراجعة فقط، والرصيد الرسمي بوحدة الموضع" : null,
                movements.Length);
        }).OrderBy(x => x.ProductNameAr, StringComparer.Ordinal)
          .ThenBy(x => x.ExpiryDate).ThenBy(x => x.StockIdentityId).ToArray();

        return new StockMovementsResponse(from, to, pharmacyCalendar.TimeZoneId,
            pharmacyCalendar.GetBusinessDate(clock.UtcNow),
            R13PageItems(sorted, request.Page, request.PageSize),
            request.Page, request.PageSize, sorted.Count, totals, identitySummaries,
            includeCost, includeEmployee, clock.UtcNow);
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        StockMovementsExportRowsAsync(StockMovementsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;
        var report = await StockMovementsAsync(request with { Page = 1, PageSize = 100 }, permissions, ct);
        if (report.TotalCount > 10_000)
            throw ExportLimit("التقرير أكبر من الحد الآمن للتصدير (10,000 سجل). ضيّق الفترة أو الفلاتر.");
        var rows = new List<StockMovementRowDto>(report.Items);
        for (var page = 2; rows.Count < report.TotalCount; page++)
            rows.AddRange((await StockMovementsAsync(request with { Page = page, PageSize = 100 }, permissions, ct)).Items);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        var headers = new[] { "وقت الحركة", "تاريخ العمل", "الصنف", "كود الصنف", "المخزن", "الوحدة", "الصلاحية", "التشغيلة", "نوع الحركة", "الكمية (بوحدة الموضع)", "الرصيد الجاري", "المصدر", "المستند", "الموظف", "السبب", "قيمة تكلفة معروفة (ج.م)" };
        string[] Cells(StockMovementRowDto row) =>
        [
            row.EffectiveAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), row.BusinessDate,
            row.ProductNameAr, row.ItemCode ?? "غير مسجل", row.StoreNameAr, row.UnitNameAr,
            row.ExpiryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "غير مثبت",
            row.BatchReference ?? "—",
            row.MovementTypeLabelAr + (row.IsReversal ? " (عكس)" : "") + (row.IsCountCorrection ? " (تصحيح جرد)" : ""),
            row.QuantityText, row.RunningBalanceText ?? "غير محسوم",
            row.SourceLabelAr ?? row.SourceModule, row.SourceDocumentId,
            IdentityCell(row.ActorName, report.IncludeEmployee, "غير مسجل"),
            row.Reason ?? "—",
            report.IncludeCost ? row.KnownCostValueText ?? "غير محسومة" : "محجوب بالصلاحية",
        ];
        var totalsRow = new[]
        {
            "الإجمالي (كامل الفلتر)", "", $"{report.Totals.MovementCount} حركة", "", "", "", "", "",
            string.Join(" · ", report.Totals.ByType.Select(x => $"{x.MovementTypeLabelAr}: داخل {x.InQuantityText} / خارج {x.OutQuantityText} {x.UnitNameAr}")),
            string.Join(" · ", report.Totals.NetByUnit.Select(x => $"صافي {x.QuantityText} {x.UnitNameAr}")),
            "", "", "", "", "",
            report.IncludeCost ? report.Totals.KnownCostValueText ?? "غير محسومة" : "محجوب بالصلاحية",
        };
        var filters = FilterSummary(("صنف محدد", request.ProductId), ("مخزن محدد", request.StoreId),
            ("وحدة محددة", request.UnitId), ("نوع الحركة", request.MovementType), ("بحث", request.Search),
            ("الترتيب", $"{request.SortBy ?? "occurred"} {request.SortDirection ?? "desc"}"));
        return (headers, rows.Select(Cells).ToList(), totalsRow,
            $"{report.From:yyyy-MM-dd} إلى {report.To:yyyy-MM-dd} ({report.TimeZoneId})", filters, report.TotalCount);
    }

    public async Task<string> ExportStockMovementsCsvAsync(
        StockMovementsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await StockMovementsExportRowsAsync(request, permissions, ct);
        return R9Csv("كارت حركة الصنف", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportStockMovementsPdfAsync(
        StockMovementsRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) =
            await StockMovementsExportRowsAsync(request, permissions, ct);
        return R9Pdf("كارت حركة الصنف", period, filters, total, headers, rows, totals,
            "أول الفترة + داخل − خارج ± تسوية/عكس = آخر الفترة لكل موضع ووحدة؛ الوحدات المختلفة لا تُجمع");
    }
}
