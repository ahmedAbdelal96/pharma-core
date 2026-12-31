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
        public string Label { get; set; } = "";
        public string UnitLabel { get; set; } = "";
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

    private sealed class CostValuationAggregate
    {
        public decimal KnownPhysicalValue { get; set; }
        public decimal KnownSellableValue { get; set; }
        public int PositionCount { get; set; }
        public int FullyKnownCostPositions { get; set; }
        public int PartialCostPositions { get; set; }
        public int UnknownCostPositions { get; set; }
    }

    private sealed class CostPeriodAggregate
    {
        public decimal ReleasedCost { get; set; }
        public decimal SalesReturnReversal { get; set; }
        public int UnresolvedCostMovements { get; set; }
    }

    private sealed class LossAggregate
    {
        public int TotalCount { get; set; }
        public decimal KnownValue { get; set; }
        public int KnownCount { get; set; }
        public int UnknownCount { get; set; }
    }

    private sealed class HistoricalCostLayerProjection
    {
        public Guid LayerId { get; set; }
        public Guid ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public Guid StoreId { get; set; }
        public string StoreName { get; set; } = "";
        public Guid UnitId { get; set; }
        public string UnitName { get; set; } = "";
        public string RemainingNumerator { get; set; } = "0";
        public string RemainingDenominator { get; set; } = "1";
        public DateOnly? ExpiryDate { get; set; }
        public string CostStatus { get; set; } = "Unknown";
        public decimal? RemainingValue { get; set; }
        public DateTimeOffset EffectiveAtUtc { get; set; }
        public string SourceDocumentId { get; set; } = "";
        public string? SourceLineId { get; set; }
        public string BalanceStatus { get; set; } = "NotEstablished";
        public string Lifecycle { get; set; } = "Draft";
        public string BatchIdentityStatus { get; set; } = "NotSupplied";
        public string Provenance { get; set; } = "MODERN";
    }

    public Task<InventoryReportingPage> ReadAvailabilityAsync(InventoryReportingQuery request, CancellationToken ct = default)
        => ReadPageAsync(BuildQuery(request), request.Page, request.PageSize, request.SortBy, request.SortDirection, calendar.GetBusinessDate(clock.UtcNow), ct);

    public async Task<InventoryCostValuation> ReadCostValuationAsync(Guid? storeId, CancellationToken ct = default)
    {
        var businessDate = calendar.GetBusinessDate(clock.UtcNow);
        var result = await db.Database.SqlQuery<CostValuationAggregate>($"""
            WITH layer_value AS (
                SELECT stock_identity_id,
                       count(*)::int AS layer_count,
                       count(*) FILTER (WHERE status IN ('Verified', 'VerifiedZero'))::int AS known_layer_count,
                       count(*) FILTER (WHERE status NOT IN ('Verified', 'VerifiedZero'))::int AS unknown_layer_count,
                       coalesce(sum(remaining_value) FILTER (WHERE status IN ('Verified', 'VerifiedZero')), 0)::numeric AS known_value
                FROM inventory_cost_layers
                GROUP BY stock_identity_id
            ), positions AS (
                SELECT i.id AS identity_id, coalesce(l.layer_count, 0) AS layer_count,
                       coalesce(l.known_layer_count, 0) AS known_layer_count,
                       coalesce(l.unknown_layer_count, 0) AS unknown_layer_count,
                       coalesce(l.known_value, 0)::numeric AS known_value,
                       (b.status = 'Available' AND st.lifecycle = 'Active' AND i.provenance = 'MODERN'
                         AND ((i.batch_identity_status = 'Absent' AND i.expiry_date IS NULL)
                           OR (i.batch_identity_status IN ('Verified', 'ExpiryOnly') AND i.expiry_date IS NOT NULL AND i.expiry_date >= {businessDate}))) AS sellable
                FROM stock_balances b
                JOIN stock_identities i ON i.id = b.stock_identity_id
                JOIN store_locations st ON st.id = i.store_location_id
                LEFT JOIN layer_value l ON l.stock_identity_id = i.id
                WHERE ({storeId}::uuid IS NULL OR i.store_location_id = {storeId})
            )
            SELECT count(*)::int AS "PositionCount",
                   coalesce(sum(known_value), 0)::numeric AS "KnownPhysicalValue",
                   coalesce(sum(known_value) FILTER (WHERE sellable), 0)::numeric AS "KnownSellableValue",
                   count(*) FILTER (WHERE layer_count > 0 AND known_layer_count = layer_count)::int AS "FullyKnownCostPositions",
                   count(*) FILTER (WHERE known_layer_count > 0 AND unknown_layer_count > 0)::int AS "PartialCostPositions",
                   count(*) FILTER (WHERE layer_count = 0 OR (unknown_layer_count > 0 AND known_layer_count = 0))::int AS "UnknownCostPositions"
            FROM positions
            """).SingleAsync(ct);
        return new InventoryCostValuation(result.KnownPhysicalValue, result.KnownSellableValue, result.PositionCount,
            result.FullyKnownCostPositions, result.PartialCostPositions, result.UnknownCostPositions);
    }

    public async Task<InventoryCostPeriodActivity> ReadCostPeriodActivityAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, Guid? storeId, CancellationToken ct = default)
    {
        var result = await db.Database.SqlQuery<CostPeriodAggregate>($"""
            WITH events AS (
                SELECT cm.id, cm.kind, cm.amount, cm.status, cm.stock_movement_id,
                       cm.effective_at_utc AS report_at_utc,
                       sm.store_location_id,
                       EXISTS (SELECT 1 FROM inventory_cost_movements correction
                               WHERE correction.kind = 'HistoricalCostCorrection'
                                 AND correction.original_cost_movement_id = cm.id) AS corrected
                FROM inventory_cost_movements cm
                JOIN stock_movements sm ON sm.id = cm.stock_movement_id
                LEFT JOIN inventory_cost_movements original ON original.id = cm.original_cost_movement_id
                WHERE cm.kind IN ('SaleIssue', 'SaleReturnRestore', 'HistoricalCostCorrection')
            )
            SELECT coalesce(sum(-amount) FILTER (WHERE kind = 'SaleIssue' AND amount IS NOT NULL), 0)
                     + coalesce(sum(amount) FILTER (WHERE kind = 'HistoricalCostCorrection' AND amount IS NOT NULL), 0) AS "ReleasedCost",
                   coalesce(sum(amount) FILTER (WHERE kind = 'SaleReturnRestore' AND amount IS NOT NULL), 0) AS "SalesReturnReversal",
                   count(*) FILTER (WHERE (kind = 'SaleIssue' AND amount IS NULL AND NOT corrected)
                                  OR (kind = 'SaleReturnRestore' AND amount IS NULL))::int AS "UnresolvedCostMovements"
            FROM events
            WHERE report_at_utc >= {fromUtc} AND report_at_utc < {untilUtc}
              AND ({storeId}::uuid IS NULL OR store_location_id = {storeId})
            """).SingleAsync(ct);
        return new InventoryCostPeriodActivity(result.ReleasedCost, result.SalesReturnReversal, result.UnresolvedCostMovements);
    }

    public async Task<InventoryCostLayerPage> ReadCostLayersAsync(InventoryCostLayerQuery request, CancellationToken ct = default)
    {
        if (request.AsOfBusinessDate.HasValue)
            return await ReadHistoricalCostLayersAsync(request, ct);
        var query = from layer in db.InventoryCostLayers.AsNoTracking()
                    join identity in db.StockIdentities.AsNoTracking() on layer.StockIdentityId equals identity.Id
                    join product in db.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                    join store in db.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                    join unit in db.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                    join balance in db.StockBalances.AsNoTracking() on identity.Id equals balance.StockIdentityId
                    where layer.RemainingQuantityNumerator != "0"
                    select new { Layer = layer, Identity = identity, Product = product, Store = store, Unit = unit, Balance = balance };
        if (request.StoreId.HasValue) query = query.Where(row => row.Store.Id == request.StoreId.Value);
        if (request.ProductId.HasValue) query = query.Where(row => row.Product.Id == request.ProductId.Value);
        if (request.Status.HasValue) query = query.Where(row => row.Layer.Status == request.Status.Value);
        var search = request.Search?.Trim();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(row => row.Product.NameAr.Contains(search) || row.Layer.SourceDocumentId.Contains(search) || (row.Layer.SourceLineId != null && row.Layer.SourceLineId.Contains(search)));
        var total = await query.CountAsync(ct);
        var knownValue = await query.Where(row => row.Layer.Status == InventoryCostStatus.Verified || row.Layer.Status == InventoryCostStatus.VerifiedZero)
            .SumAsync(row => (decimal?)row.Layer.RemainingValue, ct) ?? 0m;
        var knownCount = await query.CountAsync(row => row.Layer.Status == InventoryCostStatus.Verified || row.Layer.Status == InventoryCostStatus.VerifiedZero, ct);
        var unknownCount = total - knownCount;
        var page = new PageRequest(request.Page, request.PageSize);
        var descending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var orderedLayers = (request.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "value" => descending
                ? query.OrderByDescending(row => row.Layer.RemainingValue).ThenBy(row => row.Layer.Id)
                : query.OrderBy(row => row.Layer.RemainingValue).ThenBy(row => row.Layer.Id),
            "expiry" => descending
                ? query.OrderByDescending(row => row.Identity.ExpiryDate).ThenBy(row => row.Layer.Id)
                : query.OrderBy(row => row.Identity.ExpiryDate == null).ThenBy(row => row.Identity.ExpiryDate).ThenBy(row => row.Layer.Id),
            "product" => descending
                ? query.OrderByDescending(row => row.Product.NameAr).ThenBy(row => row.Layer.Id)
                : query.OrderBy(row => row.Product.NameAr).ThenBy(row => row.Store.NameAr).ThenBy(row => row.Layer.Id),
            // Default newest layer first (owner report rule), stable tie-break.
            _ => descending || request.SortDirection is null
                ? query.OrderByDescending(row => row.Layer.EffectiveAtUtc).ThenByDescending(row => row.Layer.Id)
                : query.OrderBy(row => row.Layer.EffectiveAtUtc).ThenBy(row => row.Layer.Id),
        };
        var rows = await orderedLayers
            .Skip(page.Skip).Take(page.PageSize).Select(row => new
            {
                LayerId = row.Layer.Id, ProductId = row.Product.Id, ProductName = row.Product.NameAr, StoreId = row.Store.Id, StoreName = row.Store.NameAr,
                UnitId = row.Unit.Id, UnitName = row.Unit.NameAr, RemainingNumerator = row.Layer.RemainingQuantityNumerator, RemainingDenominator = row.Layer.RemainingQuantityDenominator,
                ExpiryDate = row.Identity.ExpiryDate, CostStatus = row.Layer.Status, RemainingValue = row.Layer.RemainingValue,
                EffectiveAtUtc = row.Layer.EffectiveAtUtc, SourceDocumentId = row.Layer.SourceDocumentId, SourceLineId = row.Layer.SourceLineId,
                BalanceStatus = row.Balance.Status, Lifecycle = row.Store.Lifecycle, BatchIdentityStatus = row.Identity.BatchIdentityStatus, Provenance = row.Identity.Provenance
            }).ToListAsync(ct);
        var today = calendar.GetBusinessDate(clock.UtcNow);
        var items = rows.Select(row =>
        {
            var sellability = GetSellability(row.BalanceStatus, row.Lifecycle, row.ExpiryDate, row.BatchIdentityStatus, row.Provenance, today);
            return new InventoryCostLayerRow(row.LayerId, row.ProductId, row.ProductName, row.StoreId, row.StoreName, row.UnitId, row.UnitName,
                row.RemainingNumerator, row.RemainingDenominator, row.ExpiryDate, row.CostStatus.ToString(),
                row.RemainingValue, row.EffectiveAtUtc, row.SourceDocumentId, row.SourceLineId, sellability.Sellable, sellability.Reason);
        }).ToArray();
        return new InventoryCostLayerPage(items, page.Page, page.PageSize, total, knownValue, knownCount, unknownCount);
    }

    private async Task<InventoryCostLayerPage> ReadHistoricalCostLayersAsync(InventoryCostLayerQuery request, CancellationToken ct)
    {
        if (request.AsOfBusinessDate == DateOnly.MaxValue)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["asOfBusinessDate"] = ["تاريخ التقييم خارج النطاق المدعوم."] });
        var trackingStarted = await db.Database.SqlQuery<DateTimeOffset>($"SELECT tracking_started_at_utc AS \"Value\" FROM inventory_cost_snapshot_tracking WHERE id = true").SingleAsync(ct);
        var firstFullyTrackedDate = calendar.GetBusinessDate(trackingStarted).AddDays(1);
        var page = new PageRequest(request.Page, request.PageSize);
        if (request.AsOfBusinessDate < firstFullyTrackedDate)
            return new([], page.Page, page.PageSize, 0, 0m, 0, 0, false, trackingStarted);

        var cutoff = calendar.GetStartOfBusinessDateUtc(request.AsOfBusinessDate!.Value.AddDays(1));
        var query = db.Database.SqlQuery<HistoricalCostLayerProjection>($"""
            WITH latest AS (
                SELECT DISTINCT ON (snapshot.cost_layer_id) snapshot.*
                FROM inventory_cost_layer_snapshots snapshot
                WHERE snapshot.captured_at_utc < {cutoff}
                ORDER BY snapshot.cost_layer_id, snapshot.captured_at_utc DESC, snapshot.sequence DESC
            )
            SELECT layer.id AS "LayerId", product.id AS "ProductId", product.name_ar AS "ProductName",
                   store.id AS "StoreId", store.name_ar AS "StoreName", unit.id AS "UnitId", unit.name_ar AS "UnitName",
                   latest.remaining_quantity_numerator AS "RemainingNumerator", latest.remaining_quantity_denominator AS "RemainingDenominator",
                   identity.expiry_date AS "ExpiryDate", latest.status AS "CostStatus", latest.remaining_value AS "RemainingValue",
                   layer.effective_at_utc AS "EffectiveAtUtc", layer.source_document_id AS "SourceDocumentId", layer.source_line_id AS "SourceLineId",
                   balance.status AS "BalanceStatus", store.lifecycle AS "Lifecycle", identity.batch_identity_status AS "BatchIdentityStatus", identity.provenance AS "Provenance"
            FROM latest
            JOIN inventory_cost_layers layer ON layer.id = latest.cost_layer_id
            JOIN stock_identities identity ON identity.id = layer.stock_identity_id
            JOIN catalog_products product ON product.id = identity.catalog_product_id
            JOIN store_locations store ON store.id = identity.store_location_id
            JOIN unit_definitions unit ON unit.id = identity.unit_definition_id
            JOIN stock_balances balance ON balance.stock_identity_id = identity.id
            WHERE latest.remaining_quantity_numerator <> '0'
            """);
        if (request.StoreId.HasValue) query = query.Where(row => row.StoreId == request.StoreId.Value);
        if (request.ProductId.HasValue) query = query.Where(row => row.ProductId == request.ProductId.Value);
        if (request.Status.HasValue) query = query.Where(row => row.CostStatus == request.Status.Value.ToString());
        var search = request.Search?.Trim();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(row => row.ProductName.Contains(search) || row.SourceDocumentId.Contains(search) || (row.SourceLineId != null && row.SourceLineId.Contains(search)));
        var total = await query.CountAsync(ct);
        var knownValue = await query.Where(row => row.CostStatus == "Verified" || row.CostStatus == "VerifiedZero").SumAsync(row => (decimal?)row.RemainingValue, ct) ?? 0m;
        var knownCount = await query.CountAsync(row => row.CostStatus == "Verified" || row.CostStatus == "VerifiedZero", ct);
        var historicalDescending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var orderedHistorical = (request.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "value" => historicalDescending
                ? query.OrderByDescending(row => row.RemainingValue).ThenBy(row => row.LayerId)
                : query.OrderBy(row => row.RemainingValue).ThenBy(row => row.LayerId),
            "expiry" => historicalDescending
                ? query.OrderByDescending(row => row.ExpiryDate).ThenBy(row => row.LayerId)
                : query.OrderBy(row => row.ExpiryDate == null).ThenBy(row => row.ExpiryDate).ThenBy(row => row.LayerId),
            "product" => historicalDescending
                ? query.OrderByDescending(row => row.ProductName).ThenBy(row => row.LayerId)
                : query.OrderBy(row => row.ProductName).ThenBy(row => row.StoreName).ThenBy(row => row.LayerId),
            _ => historicalDescending || request.SortDirection is null
                ? query.OrderByDescending(row => row.EffectiveAtUtc).ThenByDescending(row => row.LayerId)
                : query.OrderBy(row => row.EffectiveAtUtc).ThenBy(row => row.LayerId),
        };
        var rows = await orderedHistorical
            .Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        var items = rows.Select(row =>
        {
            return new InventoryCostLayerRow(row.LayerId, row.ProductId, row.ProductName, row.StoreId, row.StoreName, row.UnitId, row.UnitName,
                row.RemainingNumerator, row.RemainingDenominator, row.ExpiryDate, row.CostStatus, row.RemainingValue, row.EffectiveAtUtc,
                row.SourceDocumentId, row.SourceLineId, null, "HistoricalEligibilityNotTracked");
        }).ToArray();
        var knownLayerCount = knownCount;
        return new InventoryCostLayerPage(items, page.Page, page.PageSize, total, knownValue, knownLayerCount, total - knownLayerCount, true, trackingStarted);
    }

    public async Task<InventoryLossReport> ReadLossesAsync(InventoryLossQuery request, CancellationToken ct = default)
    {
        var baseQuery = from movement in db.StockMovements.AsNoTracking()
                        join identity in db.StockIdentities.AsNoTracking() on movement.StockIdentityId equals identity.Id
                        join product in db.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                        join store in db.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                        join unit in db.UnitDefinitions.AsNoTracking() on movement.UnitDefinitionId equals unit.Id
                        where movement.State == StockMovementState.Posted
                           && movement.MovementType == StockMovementType.Adjustment
                           && movement.LossReason != null && movement.LossReason != InventoryLossReason.CountCorrection
                           && movement.Quantity != null && movement.Quantity < 0
                           && movement.EffectiveAtUtc >= request.FromUtc && movement.EffectiveAtUtc < request.UntilUtc
                           && (!request.StoreId.HasValue || movement.StoreLocationId == request.StoreId.Value)
                           && (!request.Reason.HasValue || movement.LossReason == request.Reason.Value)
                           && (!request.ProductId.HasValue || movement.CatalogProductId == request.ProductId.Value)
                        select new { movement, identity, product, store, unit };
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var lossPattern = $"%{request.Search.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
            baseQuery = baseQuery.Where(row => EF.Functions.ILike(row.product.NameAr, lossPattern, "\\")
                || (row.product.NameEn != null && EF.Functions.ILike(row.product.NameEn, lossPattern, "\\"))
                || EF.Functions.ILike(row.movement.SourceDocumentId, lossPattern, "\\")
                || db.ProductIdentifiers.Any(identifier => identifier.CatalogProductId == row.product.Id
                    && EF.Functions.ILike(identifier.NormalizedValue, lossPattern, "\\")));
        }

        var reasonCode = request.Reason?.ToString();
        var searchPattern = string.IsNullOrWhiteSpace(request.Search) ? null : $"%{request.Search.Trim()}%";
        var aggregate = await db.Database.SqlQuery<LossAggregate>($"""
            WITH losses AS (
                SELECT movement.id, movement.cost_status
                FROM stock_movements movement
                JOIN catalog_products product ON product.id = movement.catalog_product_id
                WHERE movement.state = 'Posted' AND movement.movement_type = 'Adjustment'
                  AND movement.loss_reason IS NOT NULL AND movement.loss_reason <> 'CountCorrection'
                  AND movement.quantity < 0 AND movement.effective_at_utc >= {request.FromUtc} AND movement.effective_at_utc < {request.UntilUtc}
                  AND ({request.StoreId}::uuid IS NULL OR movement.store_location_id = {request.StoreId})
                  AND ({reasonCode}::text IS NULL OR movement.loss_reason = {reasonCode})
                  AND ({request.ProductId}::uuid IS NULL OR movement.catalog_product_id = {request.ProductId})
                  AND ({searchPattern}::text IS NULL OR product.name_ar ILIKE {searchPattern}
                       OR product.name_en ILIKE {searchPattern}
                       OR movement.source_document_id ILIKE {searchPattern}
                       OR EXISTS (SELECT 1 FROM product_identifiers identifier
                                  WHERE identifier.catalog_product_id = product.id
                                    AND identifier.normalized_value ILIKE {searchPattern}))
            ), cost_by_movement AS (
                SELECT cost.stock_movement_id,
                       coalesce(sum(-cost.amount) FILTER (WHERE cost.status IN ('Verified', 'VerifiedZero')), 0)::numeric AS known_value,
                       count(*) FILTER (WHERE cost.status NOT IN ('Verified', 'VerifiedZero'))::int AS unknown_count,
                       count(*)::int AS event_count
                FROM inventory_cost_movements cost
                JOIN losses loss ON loss.id = cost.stock_movement_id
                WHERE cost.kind = 'Adjustment'
                GROUP BY cost.stock_movement_id
            ), enriched AS (
                SELECT loss.cost_status, coalesce(cost.known_value, 0)::numeric AS known_value,
                       coalesce(cost.unknown_count, 0)::int AS unknown_count, coalesce(cost.event_count, 0)::int AS event_count
                FROM losses loss LEFT JOIN cost_by_movement cost ON cost.stock_movement_id = loss.id
            )
            SELECT count(*)::int AS "TotalCount",
                   coalesce(sum(known_value) FILTER (WHERE cost_status IN ('Verified', 'VerifiedZero', 'Partial')), 0)::numeric AS "KnownValue",
                   count(*) FILTER (WHERE cost_status IN ('Verified', 'VerifiedZero') AND unknown_count = 0 AND event_count > 0)::int AS "KnownCount",
                   count(*) FILTER (WHERE cost_status NOT IN ('Verified', 'VerifiedZero') OR unknown_count > 0 OR event_count = 0)::int AS "UnknownCount"
            FROM enriched
            """).SingleAsync(ct);

        var costByMovement = db.InventoryCostMovements.AsNoTracking()
            .Where(cost => cost.Kind == InventoryCostMovementKind.Adjustment)
            .GroupBy(cost => cost.StockMovementId)
            .Select(group => new
            {
                MovementId = group.Key,
                KnownValue = group.Where(cost => cost.Status == InventoryCostStatus.Verified || cost.Status == InventoryCostStatus.VerifiedZero)
                    .Sum(cost => (decimal?)(cost.Amount.HasValue ? -cost.Amount.Value : 0m)),
                HasUnknown = group.Any(cost => cost.Status != InventoryCostStatus.Verified && cost.Status != InventoryCostStatus.VerifiedZero)
            });

        var page = new PageRequest(request.Page, request.PageSize);
        var lossDescending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var joinedLosses = from row in baseQuery
                           join cost in costByMovement on row.movement.Id equals cost.MovementId into costs
                           from cost in costs.DefaultIfEmpty()
                           select new { row, cost };
        var orderedLosses = (request.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "product" => lossDescending
                ? joinedLosses.OrderByDescending(x => x.row.product.NameAr).ThenByDescending(x => x.row.movement.Id)
                : joinedLosses.OrderBy(x => x.row.product.NameAr).ThenBy(x => x.row.movement.Id),
            "value" => lossDescending
                ? joinedLosses.OrderByDescending(x => x.cost == null ? (decimal?)null : x.cost.KnownValue).ThenByDescending(x => x.row.movement.Id)
                : joinedLosses.OrderBy(x => x.cost == null ? (decimal?)null : x.cost.KnownValue).ThenBy(x => x.row.movement.Id),
            _ => lossDescending
                ? joinedLosses.OrderByDescending(x => x.row.movement.EffectiveAtUtc).ThenByDescending(x => x.row.movement.Id)
                : joinedLosses.OrderBy(x => x.row.movement.EffectiveAtUtc).ThenBy(x => x.row.movement.Id),
        };
        var items = await orderedLosses.Select(x => new InventoryLossRow(x.row.movement.Id, x.row.movement.EffectiveAtUtc, x.row.product.Id, x.row.product.NameAr,
                               x.row.store.Id, x.row.store.NameAr, x.row.unit.Id, x.row.unit.NameAr,
                               x.row.movement.ExactQuantityNumerator ?? x.row.movement.Quantity!.Value.ToString(),
                               x.row.movement.ExactQuantityDenominator ?? "1", x.row.movement.LossReason!.Value,
                               x.row.movement.SourceModule, x.row.movement.SourceDocumentId, x.row.movement.SourceLineId,
                               x.cost == null && (x.row.movement.CostStatus == InventoryCostStatus.Verified || x.row.movement.CostStatus == InventoryCostStatus.VerifiedZero)
                                   ? InventoryCostStatus.Unavailable.ToString() : x.row.movement.CostStatus.ToString(),
                               x.cost == null ? null : x.cost.KnownValue,
                               x.row.movement.ActorUserId, x.row.identity.ExpiryDate, x.row.identity.BatchReference))
            .Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        return new InventoryLossReport(items, page.Page, page.PageSize, aggregate.TotalCount, aggregate.KnownValue,
            aggregate.KnownCount, aggregate.UnknownCount);
    }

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
            && ((x.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent && x.Identity.ExpiryDate == null)
                || ((x.Identity.BatchIdentityStatus == BatchIdentityStatus.Verified || x.Identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly)
                    && x.Identity.ExpiryDate != null && x.Identity.ExpiryDate >= businessDate)), ct);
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
            Label = g.Key.Label ?? g.Key.Key,
            UnitLabel = g.Max(x => x.Row.Unit.NameAr) ?? "",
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
        var result = rows.Select(row =>
        {
            var mixedUnits = row.UnitCount > 1;
            var label = row.Label;
            var unitName = mixedUnits ? null : row.UnitLabel;
            var compatible = !mixedUnits && row.UnitCount == 1;
            var safeQuantity = compatible && row.AllAvailableQuantitiesKnown ? row.AvailableQuantity?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0" : null;
            var safeSellable = compatible && row.AllSellableQuantitiesKnown ? row.SellableQuantity?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0" : null;
            return new InventoryGroupedRow(row.Key, label, row.PositionCount, row.AvailableCount, row.SellableCount,
                row.ZeroCount, row.NotEstablishedCount, safeQuantity, safeSellable, safeQuantity is not null, safeSellable is not null, mixedUnits, unitName);
        }).ToArray();
        var positionTotals = await scope.GroupBy(_ => 1).Select(g => new { Positions = g.Count(), Available = g.Count(x => x.Balance.Status == InventoryStockStatus.Available), Sellable = g.Count(x => x.Balance.Status == InventoryStockStatus.Available && x.Store.Lifecycle == StoreLocationLifecycle.Active && x.Identity.Provenance == "MODERN" && (x.Identity.ExpiryDate == null || x.Identity.ExpiryDate >= statusDate) && (x.Identity.BatchIdentityStatus == BatchIdentityStatus.Absent && x.Identity.ExpiryDate == null || (x.Identity.BatchIdentityStatus == BatchIdentityStatus.Verified || x.Identity.BatchIdentityStatus == BatchIdentityStatus.ExpiryOnly) && x.Identity.ExpiryDate != null)), Zero = g.Count(x => x.Balance.Status == InventoryStockStatus.EstablishedZero), Missing = g.Count(x => x.Balance.Status != InventoryStockStatus.Available && x.Balance.Status != InventoryStockStatus.EstablishedZero) }).SingleOrDefaultAsync(ct);
        return new(request.Dimension, result, page.Page, page.PageSize, totalGroups, positionTotals?.Positions ?? 0,
            positionTotals?.Available ?? 0, positionTotals?.Sellable ?? 0, positionTotals?.Zero ?? 0, positionTotals?.Missing ?? 0);
    }

    public async Task<InventoryExpiryPage> ReadExpiryAsync(InventoryExpiryQuery request, CancellationToken ct = default)
    {
        var businessDate = calendar.GetBusinessDate(clock.UtcNow);
        if (request.HorizonDays is < 0 or > 3650)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["horizonDays"] = ["فترة قرب الانتهاء لازم تكون من صفر إلى 3650 يوم."] });
        if (request.ExpiryFrom.HasValue && request.ExpiryTo.HasValue && request.ExpiryFrom > request.ExpiryTo)
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["expiry"] = ["فترة الصلاحية لازم تكون صحيحة: من قبل إلى."] });
        if (request.Bucket == InventoryExpiryBucket.UnknownExpiry && (request.ExpiryFrom.HasValue || request.ExpiryTo.HasValue))
            throw new ApplicationValidationException(new Dictionary<string, string[]> { ["expiry"] = ["الأصناف بدون تاريخ صلاحية مثبت لا تُفلتر بفترة تاريخ؛ امسح الفترة أو غيّر الحالة."] });
        var horizonEnd = request.ExpiryTo ?? businessDate.AddDays(request.HorizonDays ?? 180);

        // Scope: expiry-tracked products, plus any position that carries a recorded expiry date.
        // Non-tracked stock without a date is not an expiry risk and never appears as "unknown".
        var scope = from balance in db.StockBalances.AsNoTracking()
                    join identity in db.StockIdentities.AsNoTracking() on balance.StockIdentityId equals identity.Id
                    join product in db.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                    join store in db.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                    join unit in db.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                    where balance.Status == InventoryStockStatus.Available
                       || (request.IncludeZero && balance.Status == InventoryStockStatus.EstablishedZero)
                    where product.IsExpiryTracked || identity.ExpiryDate != null
                    select new InventoryRow { Balance = balance, Identity = identity, Product = product, Store = store, Unit = unit };
        if (request.StoreId.HasValue) scope = scope.Where(x => x.Identity.StoreLocationId == request.StoreId.Value);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{request.Search.Trim().Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal)}%";
            scope = scope.Where(x => EF.Functions.ILike(x.Product.NameAr, pattern, "\\")
                || (x.Product.NameEn != null && EF.Functions.ILike(x.Product.NameEn, pattern, "\\"))
                || (x.Identity.BatchReference != null && EF.Functions.ILike(x.Identity.BatchReference, pattern, "\\"))
                || db.ProductIdentifiers.Any(identifier => identifier.CatalogProductId == x.Product.Id && EF.Functions.ILike(identifier.NormalizedValue, pattern, "\\")));
        }
        // Explicit owner period (from/to) bounds dated positions; unknown-expiry rows stay visible
        // in the All bucket so a missing date is never silently dropped by a date filter.
        if (request.ExpiryFrom is { } from)
            scope = scope.Where(x => x.Identity.ExpiryDate == null || x.Identity.ExpiryDate >= from);
        if (request.ExpiryTo is { } to)
            scope = scope.Where(x => x.Identity.ExpiryDate == null || x.Identity.ExpiryDate <= to);

        var expiredCount = await scope.CountAsync(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate < businessDate, ct);
        var nearCount = await scope.CountAsync(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate >= businessDate && x.Identity.ExpiryDate <= horizonEnd, ct);
        var unknownCount = await scope.CountAsync(x => x.Identity.ExpiryDate == null, ct);
        var validCount = await scope.CountAsync(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate > horizonEnd, ct);

        var filtered = request.Bucket switch
        {
            InventoryExpiryBucket.Expired => scope.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate < businessDate),
            InventoryExpiryBucket.NearExpiry => scope.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate >= businessDate && x.Identity.ExpiryDate <= horizonEnd),
            InventoryExpiryBucket.UnknownExpiry => scope.Where(x => x.Identity.ExpiryDate == null),
            InventoryExpiryBucket.Valid => scope.Where(x => x.Identity.ExpiryDate != null && x.Identity.ExpiryDate > horizonEnd),
            _ => scope
        };
        var total = await filtered.CountAsync(ct);

        var costByIdentity = db.InventoryCostLayers.AsNoTracking()
            .Where(layer => layer.RemainingQuantityNumerator != "0")
            .GroupBy(layer => layer.StockIdentityId)
            .Select(group => new
            {
                StockIdentityId = group.Key,
                KnownValue = group.Where(layer => layer.Status == InventoryCostStatus.Verified || layer.Status == InventoryCostStatus.VerifiedZero)
                    .Sum(layer => (decimal?)layer.RemainingValue),
                KnownCount = group.Count(layer => layer.Status == InventoryCostStatus.Verified || layer.Status == InventoryCostStatus.VerifiedZero),
                UnknownCount = group.Count(layer => layer.Status != InventoryCostStatus.Verified && layer.Status != InventoryCostStatus.VerifiedZero)
            });

        string? knownCostText = null;
        var knownCostCount = 0; var partialCostCount = 0; var unknownCostCount = 0;
        if (request.IncludeCost)
        {
            // Aggregate only identities that actually have cost layers; the rest are unknown-cost.
            var filteredIds = filtered.Select(row => row.Identity.Id);
            var costRows = await costByIdentity.Where(cost => filteredIds.Contains(cost.StockIdentityId)).ToListAsync(ct);
            knownCostCount = costRows.Count(row => row.KnownCount > 0 && row.UnknownCount == 0);
            partialCostCount = costRows.Count(row => row.KnownCount > 0 && row.UnknownCount > 0);
            unknownCostCount = total - knownCostCount - partialCostCount;
            // Known subtotal only; unknown cost is never folded in as zero. Null when nothing is known.
            knownCostText = knownCostCount + partialCostCount == 0
                ? null
                : costRows.Sum(row => row.KnownValue ?? 0m).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
        }

        var descending = string.Equals(request.SortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var ordered = request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "product" => descending
                ? filtered.OrderByDescending(x => x.Product.NameAr).ThenBy(x => x.Identity.Id)
                : filtered.OrderBy(x => x.Product.NameAr).ThenBy(x => x.Identity.Id),
            "quantity" => descending
                ? filtered.OrderByDescending(x => x.Balance.Quantity).ThenBy(x => x.Identity.Id)
                : filtered.OrderBy(x => x.Balance.Quantity).ThenBy(x => x.Identity.Id),
            // Default and explicit expiry sort: soonest first, unknown dates always last.
            _ => descending
                ? filtered.OrderBy(x => x.Identity.ExpiryDate == null).ThenByDescending(x => x.Identity.ExpiryDate).ThenBy(x => x.Product.NameAr).ThenBy(x => x.Identity.Id)
                : filtered.OrderBy(x => x.Identity.ExpiryDate == null).ThenBy(x => x.Identity.ExpiryDate).ThenBy(x => x.Product.NameAr).ThenBy(x => x.Identity.Id)
        };
        var page = new PageRequest(request.Page, request.PageSize);
        var sourceRows = await ordered.Skip(page.Skip).Take(page.PageSize).Select(row => new
        {
            IdentityId = row.Identity.Id, ProductId = row.Product.Id, row.Product.NameAr, row.Product.NameEn,
            StoreId = row.Store.Id, StoreNameAr = row.Store.NameAr, row.Store.Lifecycle,
            UnitId = row.Unit.Id, UnitNameAr = row.Unit.NameAr,
            row.Balance.Quantity, row.Balance.ExactQuantityNumerator, row.Balance.ExactQuantityDenominator,
            BalanceStatus = row.Balance.Status, row.Identity.ExpiryDate, row.Identity.BatchReference,
            row.Identity.BatchIdentityStatus, row.Identity.Provenance
        }).ToListAsync(ct);
        var pageCost = request.IncludeCost
            ? (await costByIdentity.Where(cost => sourceRows.Select(row => row.IdentityId).Contains(cost.StockIdentityId)).ToListAsync(ct))
                .ToDictionary(cost => cost.StockIdentityId)
            : null;
        var items = sourceRows.Select(row =>
        {
            var eligibility = GetSellability(row.BalanceStatus, row.Lifecycle, row.ExpiryDate,
                row.BatchIdentityStatus, row.Provenance, businessDate);
            var bucket = row.ExpiryDate is null ? "UnknownExpiry"
                : row.ExpiryDate < businessDate ? "Expired"
                : row.ExpiryDate <= horizonEnd ? "NearExpiry" : "Valid";
            var cost = pageCost is not null && pageCost.TryGetValue(row.IdentityId, out var found) ? found : null;
            var costStatus = !request.IncludeCost ? null
                : cost is { KnownCount: > 0, UnknownCount: 0 } ? "Known"
                : cost is { KnownCount: > 0 } ? "Partial" : "Unknown";
            return new InventoryExpiryPosition(
                row.IdentityId, row.ProductId, row.NameAr, row.NameEn,
                row.StoreId, row.StoreNameAr, row.UnitId, row.UnitNameAr,
                row.Quantity is { } quantity ? NormalizeDecimalText(quantity) : null,
                row.ExactQuantityNumerator, row.ExactQuantityDenominator,
                row.ExpiryDate,
                row.ExpiryDate is { } expiry ? expiry.DayNumber - businessDate.DayNumber : null,
                bucket, row.BatchReference, row.BatchIdentityStatus.ToString(),
                row.BalanceStatus.ToString(), eligibility.Sellable, eligibility.Reason,
                costStatus,
                request.IncludeCost && cost is { KnownCount: > 0 }
                    ? (cost.KnownValue ?? 0m).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
                    : null);
        }).ToArray();
        return new InventoryExpiryPage(items, page.Page, page.PageSize, businessDate, horizonEnd,
            new InventoryExpirySummary(total, expiredCount, nearCount, unknownCount, validCount,
                knownCostText, knownCostCount, partialCostCount, unknownCostCount));
    }

    private static string NormalizeDecimalText(decimal value)
    {
        var text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return text.Contains('.') ? text.TrimEnd('0').TrimEnd('.') : text;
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
