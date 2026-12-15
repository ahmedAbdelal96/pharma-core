using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.Inventory.Services;

public sealed class LegacyOpeningStockImportService(PharmaCoreDbContext db, ICurrentUserContext user, IAuditService audit, IClock clock) : ILegacyOpeningStockImportService
{
    public Task<LegacyOpeningStockImportResult> PreviewAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        Require("legacy.staging.view");
        return BuildAsync(runId, false, cancellationToken);
    }

    public Task<LegacyOpeningStockImportResult> ImportAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        Require("legacy.import.initiate");
        return BuildAsync(runId, true, cancellationToken);
    }

    private async Task<LegacyOpeningStockImportResult> BuildAsync(Guid runId, bool apply, CancellationToken ct)
    {
        var snapshot = await db.LegacyImportSourceSnapshots.AsNoTracking().Include(s => s.Run).SingleOrDefaultAsync(s => s.RunId == runId, ct)
            ?? throw new ApplicationNotFoundException("Legacy snapshot not found.");
        if (snapshot.Run.Status != LegacyImportRunStatus.Completed || !snapshot.IsReadOnlyVerified) throw new ApplicationConflictException("Only a completed, read-only verified source snapshot can be imported.");
        await using var tx = apply ? await db.Database.BeginTransactionAsync(ct) : null;
        if (apply)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({snapshot.SourceLineageId}, 0));", ct);
            snapshot = await db.LegacyImportSourceSnapshots.Include(s => s.Run).SingleAsync(s => s.RunId == runId, ct);
            if (!snapshot.IsCurrentBaseline) throw new ApplicationConflictException("An older legacy snapshot cannot replace the current imported stock baseline.");
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM stock_identities WHERE provenance = 'MODERN' AND legacy_source_system = {snapshot.SourceLineageId} AND legacy_source_table = 'Product_Amount' AND stock_identity_key LIKE 'LEGACY:%' ORDER BY id FOR UPDATE", ct);
        }
        if (apply && !snapshot.Run.CreatedByUserId.HasValue && user.UserId.HasValue) snapshot.Run.CreatedByUserId = user.UserId;
        var rows = await db.LegacyInventoryObservations.AsNoTracking().Where(r => r.SourceSnapshotId == snapshot.Id).ToListAsync(ct);
        var products = await db.LegacyProductObservations.AsNoTracking().Where(p => p.SourceSnapshotId == snapshot.Id).ToDictionaryAsync(p => p.SourceRecordId, ct);
        var mappings = await db.LegacyProductMappings.AsNoTracking().Where(m => m.SourceLineageId == snapshot.SourceLineageId && m.SourceTable == "Products" && m.TargetProductId != null).ToDictionaryAsync(m => m.SourceRecordId, ct);
        var targetProducts = await db.CatalogProducts.Where(p => mappings.Values.Select(m => m.TargetProductId!.Value).Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var units = await db.UnitDefinitions.Where(u => u.LegacySourceSystem == snapshot.SourceLineageId && u.LegacySourceTable == "Product_units" && u.LegacySourceId != null).ToDictionaryAsync(u => u.LegacySourceId!, ct);
        var packageLevels = await db.ProductPackagingDefinitions.Where(d => d.Status == PackagingDefinitionStatus.Approved)
            .SelectMany(d => d.Levels.Where(l => l.LevelOrder == 1).Select(l => new { d.CatalogProductId, l.UnitDefinitionId, d.Id, d.VersionNumber }))
            .ToDictionaryAsync(x => x.CatalogProductId, ct);
        var storeRows = await db.LegacyStoreObservations.AsNoTracking().Where(s => s.SourceSnapshotId == snapshot.Id).ToListAsync(ct);
        if (storeRows.Count == 0) throw new ApplicationConflictException("Source store evidence is missing; refresh this backup before stock import.");
        var existingStores = await db.StoreLocations.Where(s => s.LegacySourceSystem == snapshot.SourceLineageId && s.LegacySourceTable == "Stores").ToListAsync(ct);
        var stores = new Dictionary<string, StoreLocation>(StringComparer.Ordinal);
        foreach (var source in storeRows)
        {
            var primary = source.SourceRecordId == "1" && (source.InventoryRowCount > 0 || source.SalesHeaderCount > 0 || source.PurchaseHeaderCount > 0);
            var store = existingStores.SingleOrDefault(s => s.LegacySourceId == source.SourceRecordId);
            if (store is null && apply)
            {
                store = new StoreLocation { Id = Guid.NewGuid(), Code = source.Code, NameAr = string.IsNullOrWhiteSpace(source.NameAr) ? source.NameEn ?? $"Legacy store {source.SourceRecordId}" : source.NameAr, NameEn = source.NameEn, LegacySourceSystem = snapshot.SourceLineageId, LegacySourceTable = "Stores", LegacySourceId = source.SourceRecordId, LegacyActiveRaw = source.ActiveRaw, Lifecycle = primary ? StoreLocationLifecycle.Active : StoreLocationLifecycle.Inactive, IsPrimary = false, CreatedByUserId = user.UserId, UpdatedByUserId = user.UserId, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow };
                db.StoreLocations.Add(store); existingStores.Add(store);
            }
            if (store is null && !apply) store = new StoreLocation { Id = Guid.NewGuid(), Code = source.Code, NameAr = source.NameAr ?? source.NameEn ?? source.SourceRecordId, NameEn = source.NameEn, Lifecycle = primary ? StoreLocationLifecycle.Active : StoreLocationLifecycle.Inactive, IsPrimary = primary };
            if (store is not null) { stores[source.SourceRecordId] = store; if (apply) { store.Lifecycle = primary ? StoreLocationLifecycle.Active : StoreLocationLifecycle.Inactive; store.LegacyActiveRaw = source.ActiveRaw; store.CreatedByUserId ??= user.UserId; store.UpdatedByUserId = user.UserId; store.UpdatedAtUtc = clock.UtcNow; } }
        }
        var primaryStore = stores.GetValueOrDefault("1");
        if (apply && primaryStore is not null) { var other = await db.StoreLocations.Where(s => s.IsPrimary && s.Id != primaryStore.Id).ToListAsync(ct); foreach (var s in other) s.IsPrimary = false; await db.SaveChangesAsync(ct); primaryStore.IsPrimary = true; }

        var prepared = new List<(LegacyInventoryObservation Row, Guid ProductId, Guid StoreId, Guid UnitId, DateOnly? Expiry, decimal Quantity, string GroupKey)>();
        var reasons = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var key = row.SourceRecordId;
            if (row.LegacyProductId is null || !products.TryGetValue(row.LegacyProductId.Value.ToString(CultureInfo.InvariantCulture), out var sourceProduct) || !mappings.TryGetValue(sourceProduct.SourceRecordId, out var mapping) || !targetProducts.TryGetValue(mapping.TargetProductId!.Value, out var product)) { reasons[key] = "UnmappedProduct"; continue; }
            if (product.Lifecycle != ProductLifecycle.Active || sourceProduct.ActiveRaw != "1" || sourceProduct.DeletedRaw != "1") { reasons[key] = "InactiveProduct"; continue; }
            if (row.LegacyStoreId is null || !stores.TryGetValue(row.LegacyStoreId.Value.ToString(CultureInfo.InvariantCulture), out var store) || store.Lifecycle != StoreLocationLifecycle.Active) { reasons[key] = "UnresolvedOrInactiveStore"; continue; }
            if (!units.TryGetValue(sourceProduct.Unit1Raw ?? "", out var unit) || unit.Lifecycle != UnitDefinitionLifecycle.Active || !packageLevels.TryGetValue(product.Id, out var level) || level.UnitDefinitionId != unit.Id) { reasons[key] = "UnresolvedStorageUnitOrPackaging"; continue; }
            if (!decimal.TryParse(row.RawQuantityText, NumberStyles.Float, CultureInfo.InvariantCulture, out var quantity) || quantity < 0) { reasons[key] = "InvalidOrNegativeQuantity"; continue; }
            DateOnly? expiry = null;
            if (!string.IsNullOrWhiteSpace(row.RawExpiryText))
            {
                if (DateTime.TryParse(row.RawExpiryText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var expiryTime)) expiry = DateOnly.FromDateTime(expiryTime);
                else if (DateOnly.TryParse(row.RawExpiryText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiryDate)) expiry = expiryDate;
                else { reasons[key] = "InvalidExpiry"; continue; }
            }
            else if (sourceProduct.HasExpiryRaw == "1") { reasons[key] = "MissingRequiredExpiry"; continue; }
            var groupKey = $"{product.Id:N}|{store.Id:N}|{unit.Id:N}|{expiry?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "NO-EXPIRY"}";
            prepared.Add((row, product.Id, store.Id, unit.Id, expiry, quantity, groupKey));
        }
        var importedQty = prepared.Sum(p => p.Quantity);
        var protectedPositions = 0; var refreshed = 0;
        var protectedGroupKeys = new HashSet<string>(StringComparer.Ordinal);
        var staleExceptions = new List<LegacyOpeningStockException>();
        if (apply)
        {
            var mappingVersion = "legacy-stock-v1";
            var identityByKey = await db.StockIdentities.Include(i => i.Balance).Where(i => i.Provenance == "MODERN" && i.LegacySourceSystem == snapshot.SourceLineageId && i.StockIdentityKey.StartsWith("LEGACY:"))
                .ToDictionaryAsync(i => i.StockIdentityKey, StringComparer.Ordinal, ct);
            var baselineBySource = await db.OpeningStockBaselines.Where(b => b.SourceSystem == snapshot.SourceLineageId && b.SourceTable == "Product_Amount" && b.MappingVersion == mappingVersion)
                .ToDictionaryAsync(b => b.SourceRecordId!, StringComparer.Ordinal, ct);
            var stockSnapshots = await db.LegacyStockSnapshots.Where(s => s.SourceSystem == snapshot.SourceLineageId && s.SourceTable == "Product_Amount" && s.MappingVersion == mappingVersion)
                .ToDictionaryAsync(s => s.SourceRecordId, StringComparer.Ordinal, ct);
            var existingIdentityIds = identityByKey.Values.Select(i => i.Id).ToArray();
            var movedIdentityIds = existingIdentityIds.Length == 0 ? new HashSet<Guid>() : await db.StockMovements.Where(m => existingIdentityIds.Contains(m.StockIdentityId) && m.State == StockMovementState.Posted)
                .Select(m => m.StockIdentityId).Distinct().ToHashSetAsync(ct);
            foreach (var group in prepared.GroupBy(p => p.GroupKey, StringComparer.Ordinal))
            {
                var first = group.First();
                var identityKey = "LEGACY:" + group.Key;
                var previouslyMovedIdentities = group.Select(item => stockSnapshots.GetValueOrDefault(item.Row.SourceRecordId)?.TargetStockIdentityId)
                    .Where(id => id.HasValue && movedIdentityIds.Contains(id.Value)).Select(id => id!.Value).Distinct().ToArray();
                if (previouslyMovedIdentities.Length > 0 && previouslyMovedIdentities.Any(id => id != identityByKey.GetValueOrDefault(identityKey)?.Id))
                {
                    protectedPositions += previouslyMovedIdentities.Length;
                    protectedGroupKeys.Add(group.Key);
                    foreach (var item in group) reasons[item.Row.SourceRecordId] = "ModernMovementsExist; changed stock identity requires reconciliation.";
                    foreach (var priorBaseline in baselineBySource.Values.Where(item => previouslyMovedIdentities.Contains(item.StockIdentityId))) priorBaseline.ReconciliationStatus = ReconciliationStatus.Discrepant;
                    continue;
                }
                if (!identityByKey.TryGetValue(identityKey, out var identity))
                {
                    identity = new StockIdentity { Id = Guid.NewGuid(), CatalogProductId = first.ProductId, StoreLocationId = first.StoreId, UnitDefinitionId = first.UnitId, ExpiryDate = first.Expiry, BatchIdentityStatus = first.Expiry.HasValue ? BatchIdentityStatus.ExpiryOnly : BatchIdentityStatus.Absent, StockIdentityKey = identityKey, Provenance = "MODERN", LegacySourceSystem = snapshot.SourceLineageId, LegacySourceTable = "Product_Amount", LegacySourceId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(group.Key))).ToLowerInvariant(), CreatedByUserId = user.UserId, UpdatedByUserId = user.UserId, CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow };
                    db.StockIdentities.Add(identity);
                    identityByKey.Add(identityKey, identity);
                }
                identity.BatchIdentityStatus = first.Expiry.HasValue ? BatchIdentityStatus.ExpiryOnly : BatchIdentityStatus.Absent;
                identity.CreatedByUserId ??= user.UserId;
                identity.UpdatedByUserId = user.UserId; identity.UpdatedAtUtc = clock.UtcNow;
                var stableGroupRef = group.Key;
                baselineBySource.TryGetValue(stableGroupRef, out var baseline);
                var hasMovements = movedIdentityIds.Contains(identity.Id);
                if (hasMovements)
                {
                    protectedPositions++; protectedGroupKeys.Add(group.Key);
                    if (baseline is not null) baseline.ReconciliationStatus = ReconciliationStatus.Discrepant;
                    foreach (var item in group) reasons[item.Row.SourceRecordId] = "ModernMovementsExist; explicit reconciliation required.";
                    continue;
                }
                var sum = group.Sum(x => x.Quantity); var rational = Exact(sum);
                if (baseline is null) baseline = new OpeningStockBaseline { Id = Guid.NewGuid(), StockIdentityId = identity.Id, UnitDefinitionId = first.UnitId, SourceType = OpeningSourceType.LegacySnapshot, MappingVersion = mappingVersion, IdempotencyKey = "legacy-open:" + stableGroupRef, SourceSystem = snapshot.SourceLineageId, SourceTable = "Product_Amount", SourceRecordId = stableGroupRef, CreatedByUserId = user.UserId, CreatedAtUtc = clock.UtcNow };
                else refreshed++;
                baseline.Status = OpeningBaselineStatus.Activated; baseline.ReconciliationStatus = ReconciliationStatus.Matched; baseline.RawQuantityText = sum.ToString(CultureInfo.InvariantCulture); baseline.NormalizedQuantity = sum; baseline.ExactQuantityNumerator = rational.Numerator; baseline.ExactQuantityDenominator = rational.Denominator; baseline.SourceSnapshotReference = snapshot.BackupFingerprint; baseline.SourceSnapshotAtUtc = snapshot.CapturedAtUtc; baseline.UpdatedAtUtc = clock.UtcNow; baseline.ApprovedByUserId = user.UserId; baseline.ApprovedAtUtc ??= clock.UtcNow; baseline.Reason = "Verified Product_Amount opening snapshot; quantity retained in source unit1; no counter-as-batch inference.";
                baseline.CreatedByUserId ??= user.UserId;
                if (!baselineBySource.ContainsKey(stableGroupRef)) { db.OpeningStockBaselines.Add(baseline); baselineBySource[stableGroupRef] = baseline; }
                var balance = identity.Balance ?? new StockBalance { Id = Guid.NewGuid(), StockIdentityId = identity.Id };
                balance.Quantity = sum; balance.ExactQuantityNumerator = rational.Numerator; balance.ExactQuantityDenominator = rational.Denominator; balance.Status = sum == 0 ? InventoryStockStatus.EstablishedZero : InventoryStockStatus.Available; balance.EvidenceSource = "LEGACY_OPENING_SNAPSHOT"; balance.AsOfUtc = snapshot.CapturedAtUtc; balance.UpdatedAtUtc = clock.UtcNow;
                if (identity.Balance is null) db.StockBalances.Add(balance);
            }
            await db.SaveChangesAsync(ct);
            foreach (var item in prepared)
            {
                var key = item.Row.SourceRecordId;
                if (!stockSnapshots.TryGetValue(key, out var existing)) { existing = new LegacyStockSnapshot { Id = Guid.NewGuid(), SourceSystem = snapshot.SourceLineageId, SourceTable = "Product_Amount", SourceRecordId = key, MappingVersion = mappingVersion, CreatedAtUtc = clock.UtcNow }; db.LegacyStockSnapshots.Add(existing); stockSnapshots[key] = existing; }
                if (protectedGroupKeys.Contains(item.GroupKey))
                {
                    existing.LegacyStoreId = item.Row.LegacyStoreId; existing.LegacyProductId = item.Row.LegacyProductId; existing.LegacyCounterId = item.Row.LegacyCounterId; existing.LegacyVendorId = item.Row.LegacyVendorId; existing.RawQuantityText = item.Row.RawQuantityText; existing.ParsedQuantity = item.Quantity; existing.RawExpiryText = item.Row.RawExpiryText; existing.RawBuyPriceText = item.Row.RawBuyPriceText; existing.RawSellPriceText = item.Row.RawSellPriceText; existing.RawTaxPriceText = item.Row.RawTaxPriceText; existing.ParsedExpiryDate = item.Expiry; existing.ReconciliationStatus = ReconciliationStatus.Discrepant; existing.RejectReason = reasons[key]; existing.SourceObservedAtUtc = snapshot.CapturedAtUtc;
                    continue;
                }
                existing.LegacyStoreId = item.Row.LegacyStoreId; existing.LegacyProductId = item.Row.LegacyProductId; existing.LegacyCounterId = item.Row.LegacyCounterId; existing.LegacyVendorId = item.Row.LegacyVendorId; existing.RawQuantityText = item.Row.RawQuantityText; existing.ParsedQuantity = item.Quantity; existing.RawExpiryText = item.Row.RawExpiryText; existing.RawBuyPriceText = item.Row.RawBuyPriceText; existing.RawSellPriceText = item.Row.RawSellPriceText; existing.RawTaxPriceText = item.Row.RawTaxPriceText; existing.ParsedExpiryDate = item.Expiry; existing.TargetStoreLocationId = item.StoreId; existing.TargetStockIdentityId = identityByKey["LEGACY:" + item.GroupKey].Id; existing.ReconciliationStatus = ReconciliationStatus.Matched; existing.RejectReason = null; existing.SourceObservedAtUtc = snapshot.CapturedAtUtc;
                if (protectedGroupKeys.Contains(item.GroupKey)) reasons[key] = "ModernMovementsExist; explicit reconciliation required.";
            }
            foreach (var (row, reason) in reasons)
            {
                var src = rows.Single(r => r.SourceRecordId == row);
                if (!stockSnapshots.TryGetValue(row, out var existing)) { existing = new LegacyStockSnapshot { Id = Guid.NewGuid(), SourceSystem = snapshot.SourceLineageId, SourceTable = "Product_Amount", SourceRecordId = row, MappingVersion = mappingVersion, CreatedAtUtc = clock.UtcNow }; db.LegacyStockSnapshots.Add(existing); stockSnapshots[row] = existing; }
                existing.LegacyStoreId = src.LegacyStoreId; existing.LegacyProductId = src.LegacyProductId; existing.LegacyCounterId = src.LegacyCounterId; existing.LegacyVendorId = src.LegacyVendorId; existing.RawQuantityText = src.RawQuantityText; existing.RawExpiryText = src.RawExpiryText; existing.RawBuyPriceText = src.RawBuyPriceText; existing.RawSellPriceText = src.RawSellPriceText; existing.RawTaxPriceText = src.RawTaxPriceText; existing.ReconciliationStatus = ReconciliationStatus.Discrepant; existing.RejectReason = reason;
            }
            var currentGroupKeys = prepared.Select(p => p.GroupKey).ToHashSet(StringComparer.Ordinal);
            var currentSourceIds = rows.Select(r => r.SourceRecordId).ToHashSet(StringComparer.Ordinal);
            var identitiesById = identityByKey.Values.ToDictionary(i => i.Id);
            foreach (var baseline in baselineBySource.Where(pair => !currentGroupKeys.Contains(pair.Key)).Select(pair => pair.Value))
            {
                if (!identitiesById.TryGetValue(baseline.StockIdentityId, out var staleIdentity)) continue;
                baseline.ReconciliationStatus = ReconciliationStatus.Discrepant;
                var hasModernMovements = movedIdentityIds.Contains(staleIdentity.Id);
                if (hasModernMovements) protectedPositions++;
                if (!hasModernMovements && staleIdentity.Balance is not null)
                {
                    staleIdentity.Balance.Status = InventoryStockStatus.BlockedPendingApproval;
                    staleIdentity.Balance.UpdatedAtUtc = clock.UtcNow;
                }
                var priorRows = stockSnapshots.Values.Where(s => s.TargetStockIdentityId == staleIdentity.Id && !currentSourceIds.Contains(s.SourceRecordId)).ToList();
                foreach (var prior in priorRows)
                {
                    prior.ReconciliationStatus = ReconciliationStatus.Discrepant;
                    prior.RejectReason = hasModernMovements ? "MissingFromLatestSnapshot; modern movements preserved for reconciliation." : "MissingFromLatestSnapshot; prior balance blocked pending reconciliation.";
                    staleExceptions.Add(new LegacyOpeningStockException(prior.SourceRecordId, prior.RejectReason));
                }
                if (priorRows.Count == 0) staleExceptions.Add(new LegacyOpeningStockException(baseline.SourceRecordId ?? baseline.StockIdentityId.ToString("N"), hasModernMovements ? "Position missing from latest snapshot; modern movements preserved." : "Position missing from latest snapshot; prior balance blocked pending reconciliation."));
            }
            audit.Record(new AuditEventData("LEGACY_OPENING_STOCK_IMPORTED", "inventory", "legacy_opening_stock_import", "SUCCESS", ResourceType: "legacy_import_run", ResourceId: runId.ToString(), Reason: "Approved local opening snapshot import", After: new Dictionary<string, object?> { ["sourceRows"] = rows.Count, ["importedRows"] = prepared.Count - prepared.Count(p => protectedGroupKeys.Contains(p.GroupKey)), ["exceptionRows"] = reasons.Count + staleExceptions.Count, ["positions"] = prepared.Select(p => p.GroupKey).Distinct().Count(), ["quantity"] = prepared.Where(p => !protectedGroupKeys.Contains(p.GroupKey)).Sum(p => p.Quantity) }));
            await db.SaveChangesAsync(ct); await tx!.CommitAsync(ct);
        }
        var importedRows = apply ? prepared.Count(p => !protectedGroupKeys.Contains(p.GroupKey)) : prepared.Count;
        var finalQuantity = apply ? prepared.Where(p => !protectedGroupKeys.Contains(p.GroupKey)).Sum(p => p.Quantity) : importedQty;
        var exceptions = reasons.OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => new LegacyOpeningStockException(r.Key, r.Value)).Concat(staleExceptions).ToList();
        return new(runId, rows.Count, importedRows, exceptions.Count, prepared.Select(p => p.GroupKey).Distinct().Count(), storeRows.Count, stores.Values.Count(s => s.IsPrimary), finalQuantity, refreshed, protectedPositions, exceptions);
    }

    private static (string Numerator, string Denominator) Exact(decimal value)
    {
        var bits = decimal.GetBits(value); var scale = (bits[3] >> 16) & 0x7f;
        var den = BigInteger.Pow(10, scale); var num = new BigInteger(value * (decimal)den);
        var gcd = BigInteger.GreatestCommonDivisor(BigInteger.Abs(num), den); return ((num / gcd).ToString(CultureInfo.InvariantCulture), (den / gcd).ToString(CultureInfo.InvariantCulture));
    }

    private void Require(string permission) { if (!user.HasPermission(permission)) throw new ApplicationBlockedException("Permission denied.", [permission]); }
}
