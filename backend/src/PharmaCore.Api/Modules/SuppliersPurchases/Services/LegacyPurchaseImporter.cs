using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

/// <summary>Persists legacy invoice evidence without creating operational receipts, movements, or financial postings.</summary>
public sealed class LegacyPurchaseImporter(PharmaCoreDbContext db, IClock clock) : ILegacyPurchaseImporter
{
    private static readonly string[] HeaderTables = ["Purchase_header", "Back_purchase_header"];
    private static readonly string[] LineTables = ["Purchase_details", "Back_purchase_details"];

    public async Task<LegacyPurchaseImportResult> ImportAsync(string sourceLineageId, IReadOnlyList<LegacyBusinessObservation> rows, bool apply, CancellationToken cancellationToken = default)
    {
        var headers = rows.Where(x => HeaderTables.Contains(x.SourceTable, StringComparer.Ordinal)).ToList();
        var lines = rows.Where(x => LineTables.Contains(x.SourceTable, StringComparer.Ordinal)).ToList();
        var linesByParent = lines.GroupBy(line =>
        {
            var foreignKey = line.SourceTable == "Purchase_details" ? "purchase_id" : "back_purchase_id";
            return $"{line.SourceTable}:{Read(line.RawDataJson, foreignKey) ?? "<missing>"}";
        }, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var temporaryHeaders = rows.Count(x => x.SourceTable == "Temp_Purchase_header");
        var temporaryLines = rows.Count(x => x.SourceTable == "Temp_Purchase_details");
        var suppliers = await db.Suppliers.AsNoTracking().Where(x => x.LegacySourceSystem == sourceLineageId && x.LegacySourceTable == "Vendor" && x.LegacySourceId != null)
            .ToDictionaryAsync(x => x.LegacySourceId!, x => x.Id, StringComparer.Ordinal, cancellationToken);
        var stores = await db.StoreLocations.AsNoTracking().Where(x => x.LegacySourceSystem == sourceLineageId && x.LegacySourceTable == "Stores" && x.LegacySourceId != null)
            .ToDictionaryAsync(x => x.LegacySourceId!, x => x.Id, StringComparer.Ordinal, cancellationToken);
        var products = await db.LegacyProductMappings.AsNoTracking().Where(x => x.SourceLineageId == sourceLineageId && x.SourceTable == "Products" && x.TargetProductId.HasValue)
            .ToDictionaryAsync(x => x.SourceRecordId, x => x.TargetProductId!.Value, StringComparer.Ordinal, cancellationToken);
        var existing = await db.LegacyPurchaseEvidence.Include(x => x.Lines).Where(x => x.SourceLineageId == sourceLineageId).ToListAsync(cancellationToken);
        var bySource = existing.ToDictionary(x => $"{x.SourceTable}:{x.SourceRecordId}", StringComparer.Ordinal);
        var unmappedSuppliers = 0; var unmappedStores = 0; var unmappedProducts = 0; var unresolvedUnits = 0; var exceptions = 0; var created = 0; var unlinkedLines = 0;
        var exceptionDetails = new List<LegacyPurchaseImportException>();
        var linkedSourceLines = new HashSet<string>(StringComparer.Ordinal);
        var now = clock.UtcNow;

        foreach (var source in headers)
        {
            var raw = source.RawDataJson;
            var idKey = source.SourceTable == "Purchase_header" ? "purchase_id" : "back_purchase_id";
            var sourceId = Read(raw, idKey) ?? source.SourceRecordId;
            var supplierSourceId = Read(raw, "vendor_id");
            var storeSourceId = Read(raw, "store_id");
            var supplierId = supplierSourceId is not null && suppliers.TryGetValue(supplierSourceId, out var sid) ? sid : (Guid?)null;
            var storeId = storeSourceId is not null && stores.TryGetValue(storeSourceId, out var stid) ? stid : (Guid?)null;
            var review = new List<string>();
            if (supplierId is null) { unmappedSuppliers++; exceptions++; review.Add("UnmappedSupplier"); exceptionDetails.Add(new(source.SourceTable, source.SourceRecordId, "UnmappedSupplier")); }
            if (storeId is null) { unmappedStores++; exceptions++; review.Add("UnmappedStore"); exceptionDetails.Add(new(source.SourceTable, source.SourceRecordId, "UnmappedStore")); }
            var key = $"{source.SourceTable}:{source.SourceRecordId}";
            if (!bySource.TryGetValue(key, out var target))
            {
                target = new LegacyPurchaseEvidence { Id = Guid.NewGuid(), SourceLineageId = sourceLineageId, SourceTable = source.SourceTable, SourceRecordId = source.SourceRecordId };
                if (!apply) { bySource[key] = target; created++; }
                else { db.LegacyPurchaseEvidence.Add(target); bySource.Add(key, target); created++; }
            }
            if (apply)
            {
                target.SourceFingerprint = source.RowFingerprint;
                target.DocumentKind = source.SourceTable == "Purchase_header" ? "Purchase" : "PurchaseReturn";
                target.HistoricalStatus = "HistoricalUnposted";
                target.DocumentNumber = Read(raw, source.SourceTable == "Purchase_header" ? "bill_number" : "bill_number");
                target.DocumentDate = ParseDate(Read(raw, source.SourceTable == "Purchase_header" ? "bill_date" : "insert_date"));
                target.SupplierId = supplierId; target.StoreLocationId = storeId;
                target.RawHeaderJson = raw; target.MappingReviewJson = JsonSerializer.Serialize(review); target.UpdatedAtUtc = now;
            }
            var detailTable = source.SourceTable == "Purchase_header" ? "Purchase_details" : "Back_purchase_details";
            if (linesByParent.TryGetValue($"{detailTable}:{sourceId}", out var documentLines)) foreach (var line in documentLines)
            {
                linkedSourceLines.Add($"{line.SourceTable}:{line.SourceRecordId}");
                var productSourceId = Read(line.RawDataJson, "product_id");
                var productId = productSourceId is not null && products.TryGetValue(productSourceId, out var pid) ? pid : (Guid?)null;
                var lineReview = new List<string>();
                if (productId is null) { unmappedProducts++; lineReview.Add("UnmappedProduct"); exceptionDetails.Add(new(line.SourceTable, line.SourceRecordId, "UnmappedProduct")); }
                // The source has no explicit purchase unit and counter_id is opaque.
                unresolvedUnits++; lineReview.Add("PurchaseUnitUnverified");
                exceptionDetails.Add(new(line.SourceTable, line.SourceRecordId, "PurchaseUnitUnverified"));
                if (lineReview.Count != 0) exceptions++;
                var lineTarget = target.Lines.FirstOrDefault(x => x.SourceRecordId == line.SourceRecordId);
                if (lineTarget is null)
                {
                    lineTarget = new LegacyPurchaseLineEvidence { Id = Guid.NewGuid(), DocumentId = target.Id, SourceRecordId = line.SourceRecordId, SourceFingerprint = line.RowFingerprint };
                    if (apply) target.Lines.Add(lineTarget);
                }
                if (apply)
                {
                    lineTarget.SourceFingerprint = line.RowFingerprint; lineTarget.CatalogProductId = productId;
                    lineTarget.UnitStatus = "Unknown"; lineTarget.RawLineJson = line.RawDataJson;
                    lineTarget.MappingReviewJson = JsonSerializer.Serialize(lineReview);
                }
            }
        }
        foreach (var line in lines.Where(x => !linkedSourceLines.Contains($"{x.SourceTable}:{x.SourceRecordId}")))
        {
            unlinkedLines++; exceptions++; exceptionDetails.Add(new(line.SourceTable, line.SourceRecordId, "UnmappedParentDocument"));
            var key = $"{line.SourceTable}:{line.SourceRecordId}";
            if (!bySource.TryGetValue(key, out var orphan))
            {
                orphan = new LegacyPurchaseEvidence { Id = Guid.NewGuid(), SourceLineageId = sourceLineageId, SourceTable = line.SourceTable, SourceRecordId = line.SourceRecordId };
                if (apply) db.LegacyPurchaseEvidence.Add(orphan);
                bySource[key] = orphan; created++;
            }
            var productSourceId = Read(line.RawDataJson, "product_id");
            var productId = productSourceId is not null && products.TryGetValue(productSourceId, out var mappedProductId) ? mappedProductId : (Guid?)null;
            if (productId is null) { unmappedProducts++; exceptions++; exceptionDetails.Add(new(line.SourceTable, line.SourceRecordId, "UnmappedProduct")); }
            unresolvedUnits++; exceptions++; exceptionDetails.Add(new(line.SourceTable, line.SourceRecordId, "PurchaseUnitUnverified"));
            var lineTarget = orphan.Lines.FirstOrDefault(x => x.SourceRecordId == line.SourceRecordId);
            if (lineTarget is null)
            {
                lineTarget = new LegacyPurchaseLineEvidence { Id = Guid.NewGuid(), DocumentId = orphan.Id, SourceRecordId = line.SourceRecordId, SourceFingerprint = line.RowFingerprint };
                if (apply) orphan.Lines.Add(lineTarget);
            }
            if (apply)
            {
                orphan.SourceFingerprint = line.RowFingerprint; orphan.DocumentKind = "UnlinkedLine"; orphan.HistoricalStatus = "ReviewRequired";
                orphan.RawHeaderJson = "{}"; orphan.MappingReviewJson = "[\"UnmappedParentDocument\"]"; orphan.UpdatedAtUtc = now;
                lineTarget.CatalogProductId = productId; lineTarget.UnitStatus = "Unknown"; lineTarget.RawLineJson = line.RawDataJson;
                lineTarget.MappingReviewJson = "[\"UnmappedParentDocument\",\"PurchaseUnitUnverified\"]"; lineTarget.SourceFingerprint = line.RowFingerprint;
            }
        }
        if (apply) await db.SaveChangesAsync(cancellationToken);
        return new(created, headers.Count(x => x.SourceTable == "Purchase_header"), headers.Count(x => x.SourceTable == "Back_purchase_header"), lines.Count, temporaryHeaders, temporaryLines, exceptions, unmappedSuppliers, unmappedStores, unmappedProducts, unresolvedUnits, unlinkedLines, exceptionDetails.Take(100).ToList());
    }

    private static string? Read(string json, string name)
    {
        try { using var doc = JsonDocument.Parse(json); foreach (var p in doc.RootElement.EnumerateObject()) if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value.ValueKind == JsonValueKind.Null ? null : p.Value.GetString(); }
        catch (JsonException) { }
        return null;
    }

    private static DateOnly? ParseDate(string? value)
    {
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto)) return DateOnly.FromDateTime(dto.UtcDateTime);
        if (DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        return null;
    }
}
