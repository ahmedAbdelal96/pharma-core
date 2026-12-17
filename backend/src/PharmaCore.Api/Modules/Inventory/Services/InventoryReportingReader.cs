using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.Inventory.Services;

/// <summary>Read-only, Inventory-owned projections for reporting. Quantities never cross unit boundaries.</summary>
public sealed class InventoryReportingReader(PharmaCoreDbContext db, IPharmacyCalendar calendar, IClock clock) : IInventoryReportingReader
{
    private sealed class GroupAggregate
    {
        public string Key { get; set; } = "";
        public int PositionCount { get; set; }
        public int AvailableCount { get; set; }
        public int SellableCount { get; set; }
        public int ZeroCount { get; set; }
        public int NotEstablishedCount { get; set; }
        public int UnitCount { get; set; }
        public decimal? AvailableQuantity { get; set; }
        public bool AllAvailableQuantitiesKnown { get; set; }
        public decimal? SellableQuantity { get; set; }
        public bool AllSellableQuantitiesKnown { get; set; }
    }

    public Task<InventoryReportingPage> ReadAvailabilityAsync(InventoryReportingQuery request, CancellationToken ct = default)
        => ReadPageAsync(BuildQuery(request), request.Page, request.PageSize, request.SortBy, request.SortDirection, calendar.GetBusinessDate(clock.UtcNow), ct);

    public async Task<InventoryReportingPage> ReadGroupDetailsAsync(InventoryGroupDetailsQuery request, CancellationToken ct = default)
    {
        var query = BuildQuery(request.GroupQuery.Scope);
        switch (request.GroupQuery.Dimension)
        {
            case InventoryReportGroupDimension.Product when Guid.TryParse(request.GroupKey, out var productId): query = query.Where(x => x.Product.Id == productId); break;
            case InventoryReportGroupDimension.Store when Guid.TryParse(request.GroupKey, out var storeId): query = query.Where(x => x.Store.Id == storeId); break;
            case InventoryReportGroupDimension.Unit when Guid.TryParse(request.GroupKey, out var unitId): query = query.Where(x => x.Unit.Id == unitId); break;
            case InventoryReportGroupDimension.ExpiryStatus:
                var today = calendar.GetBusinessDate(clock.UtcNow);
                query = request.GroupKey switch
                {
                    "unknown" => query.Where(x => x.Identity.ExpiryDate == null),
                    "expired" => query.Where(x => x.Identity.ExpiryDate < today),
                    "expiring" => query.Where(x => x.Identity.ExpiryDate >= today && x.Identity.ExpiryDate <= today.AddDays(90)),
                    "valid" => query.Where(x => x.Identity.ExpiryDate > today.AddDays(90)),
                    _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["groupKey"] = ["مفتاح مجموعة الصلاحية غير صالح."] })
                };
                break;
            default: throw new ApplicationValidationException(new Dictionary<string, string[]> { ["groupKey"] = ["مفتاح المجموعة غير صالح."] });
        }
        return await ReadPageAsync(query, request.Page, request.PageSize, null, null, calendar.GetBusinessDate(clock.UtcNow), ct);
    }

    private static async Task<InventoryReportingPage> ReadPageAsync(IQueryable<InventoryRow> query, int pageNumber, int pageSize, string? sortBy, string? sortDirection, DateOnly businessDate, CancellationToken ct)
    {
        var page = new PageRequest(pageNumber, pageSize);
        var count = await query.CountAsync(ct);
        var available = await query.CountAsync(x => x.Balance.Status == InventoryStockStatus.Available, ct);
        var sellable = await query.CountAsync(x => x.Balance.Status == InventoryStockStatus.Available
            && x.Store.Lifecycle == StoreLocationLifecycle.Active
            && x.Identity.Provenance == "MODERN"
            && (x.Identity.ExpiryDate == null || x.Identity.ExpiryDate >= businessDate)
            && (x.Identity.BatchIdentityStatus == BatchIdentityStatus.Verified || x.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent || x.Identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly), ct);
        var zero = await query.CountAsync(x => x.Balance.Status == InventoryStockStatus.EstablishedZero, ct);
        var missing = await query.CountAsync(x => x.Balance.Status == InventoryStockStatus.NotEstablished, ct);
        var descending = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var ordered = sortBy?.Trim().ToLowerInvariant() switch
        {
            "quantity" => descending ? query.OrderByDescending(x => x.Balance.Quantity).ThenBy(x => x.Identity.Id) : query.OrderBy(x => x.Balance.Quantity).ThenBy(x => x.Identity.Id),
            "expiry" => descending ? query.OrderByDescending(x => x.Identity.ExpiryDate).ThenBy(x => x.Identity.Id) : query.OrderBy(x => x.Identity.ExpiryDate).ThenBy(x => x.Identity.Id),
            _ => descending ? query.OrderByDescending(x => x.Product.NameAr).ThenBy(x => x.Identity.Id) : query.OrderBy(x => x.Product.NameAr).ThenBy(x => x.Identity.Id)
        };
        var sourceRows = await ordered.Skip(page.Skip).Take(page.PageSize).Select(x => new
        {
            Position = new InventoryReportingPosition(
            x.Product.Id, x.Product.NameAr, x.Store.Id, x.Store.NameAr, x.Unit.Id, x.Unit.NameAr,
            x.Balance.Quantity == null ? null : x.Balance.Quantity.Value.ToString(),
            x.Balance.ExactQuantityNumerator, x.Balance.ExactQuantityDenominator, x.Identity.ExpiryDate,
            x.Identity.BatchIdentityStatus.ToString(), x.Balance.Status.ToString(), x.Balance.EvidenceSource, false, null),
            x.Balance.Status, x.Store.Lifecycle, x.Identity.ExpiryDate, x.Identity.BatchIdentityStatus, x.Identity.Provenance
        }).ToListAsync(ct);
        var rows = sourceRows.Select(row =>
        {
            var eligibility = GetSellability(row.Status, row.Lifecycle,
                row.ExpiryDate, row.BatchIdentityStatus, row.Provenance, businessDate);
            return row.Position with { Sellable = eligibility.Sellable, NonSellableReason = eligibility.Reason };
        }).ToArray();
        return new(rows, page.Page, page.PageSize, count, available, sellable, zero, missing);
    }

    private static (bool Sellable, string? Reason) GetSellability(InventoryStockStatus status, StoreLocationLifecycle store,
        DateOnly? expiry, BatchIdentityStatus batch, string provenance, DateOnly businessDate)
    {
        if (status != InventoryStockStatus.Available) return (false, status.ToString());
        if (store != StoreLocationLifecycle.Active) return (false, "InactiveStore");
        if (!string.Equals(provenance, "MODERN", StringComparison.Ordinal)) return (false, "LegacyEvidenceOnly");
        if (batch is not (BatchIdentityStatus.Verified or BatchIdentityStatus.Absent or BatchIdentityStatus.ExpiryOnly)) return (false, "BatchIdentityUnverified");
        if (batch is BatchIdentityStatus.Verified or BatchIdentityStatus.ExpiryOnly && !expiry.HasValue) return (false, "ExpiryMissing");
        if (batch == BatchIdentityStatus.Absent && expiry.HasValue) return (false, "BatchExpiryConflict");
        if (expiry.HasValue && expiry.Value < businessDate) return (false, "Expired");
        return (true, null);
    }
    public async Task<InventoryGroupedResult> ReadGroupsAsync(InventoryGroupedQuery request, CancellationToken ct = default)
    {
        var scope = BuildQuery(request.Scope);
        var statusDate = calendar.GetBusinessDate(clock.UtcNow);
        var keyed = request.Dimension switch
        {
            InventoryReportGroupDimension.Product => scope.Select(x => new { Row = x, Key = x.Product.Id.ToString(), Label = x.Product.NameAr }),
            InventoryReportGroupDimension.Store => scope.Select(x => new { Row = x, Key = x.Store.Id.ToString(), Label = x.Store.NameAr }),
            InventoryReportGroupDimension.Unit => scope.Select(x => new { Row = x, Key = x.Unit.Id.ToString(), Label = x.Unit.NameAr }),
            InventoryReportGroupDimension.ExpiryStatus => scope.Select(x => new { Row = x,
                Key = x.Identity.ExpiryDate == null ? "unknown" : x.Identity.ExpiryDate < statusDate ? "expired" : x.Identity.ExpiryDate <= statusDate.AddDays(90) ? "expiring" : "valid",
                Label = x.Identity.ExpiryDate == null ? "بدون تاريخ صلاحية" : x.Identity.ExpiryDate < statusDate ? "منتهي" : x.Identity.ExpiryDate <= statusDate.AddDays(90) ? "قربت صلاحيته" : "ساري" }),
            _ => throw new ApplicationValidationException(new Dictionary<string, string[]> { ["dimension"] = ["نوع تجميع المخزون غير مدعوم."] })
        };
        var grouped = keyed.GroupBy(x => new { x.Key, x.Label }).Select(g => new GroupAggregate
        {
            Key = g.Key.Key,
            PositionCount = g.Count(),
            AvailableCount = g.Count(x => x.Row.Balance.Status == InventoryStockStatus.Available),
            SellableCount = g.Count(x => x.Row.Balance.Status == InventoryStockStatus.Available && x.Row.Store.Lifecycle == StoreLocationLifecycle.Active && x.Row.Identity.Provenance == "MODERN" && (x.Row.Identity.ExpiryDate == null || x.Row.Identity.ExpiryDate >= statusDate) && (x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent && x.Row.Identity.ExpiryDate == null || (x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.Verified || x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly) && x.Row.Identity.ExpiryDate != null)),
            ZeroCount = g.Count(x => x.Row.Balance.Status == InventoryStockStatus.EstablishedZero),
            NotEstablishedCount = g.Count(x => x.Row.Balance.Status != InventoryStockStatus.Available && x.Row.Balance.Status != InventoryStockStatus.EstablishedZero),
            UnitCount = g.Select(x => x.Row.Unit.Id).Distinct().Count(),
            AvailableQuantity = g.Where(x => x.Row.Balance.Status == InventoryStockStatus.Available).Sum(x => (decimal?)x.Row.Balance.Quantity),
            AllAvailableQuantitiesKnown = g.All(x => x.Row.Balance.Status != InventoryStockStatus.Available || x.Row.Balance.Quantity != null),
            SellableQuantity = g.Where(x => x.Row.Balance.Status == InventoryStockStatus.Available && x.Row.Store.Lifecycle == StoreLocationLifecycle.Active && x.Row.Identity.Provenance == "MODERN" && (x.Row.Identity.ExpiryDate == null || x.Row.Identity.ExpiryDate >= statusDate) && (x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent && x.Row.Identity.ExpiryDate == null || (x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.Verified || x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly) && x.Row.Identity.ExpiryDate != null)).Sum(x => (decimal?)x.Row.Balance.Quantity),
            AllSellableQuantitiesKnown = g.All(x => x.Row.Balance.Status != InventoryStockStatus.Available || x.Row.Store.Lifecycle != StoreLocationLifecycle.Active || x.Row.Identity.Provenance != "MODERN" || (x.Row.Identity.ExpiryDate != null && x.Row.Identity.ExpiryDate < statusDate) || (x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent && x.Row.Identity.ExpiryDate != null) || ((x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.Verified || x.Row.Identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly) && x.Row.Identity.ExpiryDate == null) || (x.Row.Identity.BatchIdentityStatus != BatchIdentityStatus.Verified && x.Row.Identity.BatchIdentityStatus != BatchIdentityStatus.Absent && x.Row.Identity.BatchIdentityStatus != BatchIdentityStatus.ExpiryOnly) || x.Row.Balance.Quantity != null)
        });
        var totalGroups = await grouped.CountAsync(ct);
        var page = new PageRequest(request.Page, request.PageSize);
        var rows = await grouped.OrderByDescending(x => x.PositionCount).ThenBy(x => x.Key).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        var pageKeys = rows.Select(row => row.Key).ToArray();
        var labels = await keyed.Where(x => pageKeys.Contains(x.Key)).Select(x => new { x.Key, x.Label }).Distinct().ToListAsync(ct);
        var result = rows.Select(row =>
        {
            var mixedUnits = row.UnitCount > 1;
            var label = labels.FirstOrDefault(x => x.Key == row.Key)?.Label ?? row.Key;
            var compatible = !mixedUnits && row.UnitCount == 1;
            var safeQuantity = compatible && row.AllAvailableQuantitiesKnown ? row.AvailableQuantity?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0" : null;
            var safeSellable = compatible && row.AllSellableQuantitiesKnown ? row.SellableQuantity?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0" : null;
            return new InventoryGroupedRow(row.Key, label, row.PositionCount, row.AvailableCount, row.SellableCount,
                row.ZeroCount, row.NotEstablishedCount, safeQuantity, safeSellable, safeQuantity is not null, safeSellable is not null, mixedUnits);
        }).ToArray();
        var positionTotals = await scope.GroupBy(_ => 1).Select(g => new { Positions = g.Count(), Available = g.Count(x => x.Balance.Status == InventoryStockStatus.Available), Sellable = g.Count(x => x.Balance.Status == InventoryStockStatus.Available && x.Store.Lifecycle == StoreLocationLifecycle.Active && x.Identity.Provenance == "MODERN" && (x.Identity.ExpiryDate == null || x.Identity.ExpiryDate >= statusDate) && (x.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent && x.Identity.ExpiryDate == null || (x.Identity.BatchIdentityStatus == BatchIdentityStatus.Verified || x.Identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly) && x.Identity.ExpiryDate != null)), Zero = g.Count(x => x.Balance.Status == InventoryStockStatus.EstablishedZero), Missing = g.Count(x => x.Balance.Status != InventoryStockStatus.Available && x.Balance.Status != InventoryStockStatus.EstablishedZero) }).SingleOrDefaultAsync(ct);
        return new(request.Dimension, result, page.Page, page.PageSize, totalGroups, positionTotals?.Positions ?? 0,
            positionTotals?.Available ?? 0, positionTotals?.Sellable ?? 0, positionTotals?.Zero ?? 0, positionTotals?.Missing ?? 0);
    }

    private IQueryable<InventoryRow> BuildQuery(InventoryReportingQuery request)
    {
        var query = from balance in db.StockBalances.AsNoTracking()
                    join identity in db.StockIdentities.AsNoTracking() on balance.StockIdentityId equals identity.Id
                    join product in db.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                    join store in db.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                    join unit in db.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                    select new InventoryRow { Balance = balance, Identity = identity, Product = product, Store = store, Unit = unit };
        if (request.StoreId.HasValue) query = query.Where(x => x.Identity.StoreLocationId == request.StoreId.Value);
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<InventoryStockStatus>(request.Status, true, out var status)) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["status"] = ["حالة الرصيد غير معروفة."] });
            query = query.Where(x => x.Balance.Status == status);
        }
        if (request.ExpiringAfter is { } after) query = query.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate >= after);
        if (request.ExpiringBefore is { } before) query = query.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate <= before);
        if (request.ExpiringAfter.HasValue && request.ExpiringBefore.HasValue && request.ExpiringAfter > request.ExpiringBefore) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["expiry"] = ["فترة الصلاحية لازم تكون صحيحة."] });
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{request.Search.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
            query = query.Where(x => EF.Functions.ILike(x.Product.NameAr, pattern, "\\")
                || (x.Product.NameEn != null && EF.Functions.ILike(x.Product.NameEn, pattern, "\\"))
                || db.ProductIdentifiers.Any(identifier => identifier.CatalogProductId == x.Product.Id && EF.Functions.ILike(identifier.NormalizedValue, pattern, "\\")));
        }
        return query;
    }

    private sealed class InventoryRow
    {
        public StockBalance Balance { get; set; } = null!;
        public StockIdentity Identity { get; set; } = null!;
        public CatalogProduct Product { get; set; } = null!;
        public StoreLocation Store { get; set; } = null!;
        public UnitDefinition Unit { get; set; } = null!;
    }
}
