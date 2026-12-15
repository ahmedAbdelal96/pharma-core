using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.SuppliersPurchases.Services;

public sealed class LegacySupplierImporter(PharmaCoreDbContext db, ICurrentUserContext user, IClock clock) : ILegacySupplierImporter
{
    private const string ReviewText = "Legacy active/deleted flags are retained for review; this supplier is blocked until its status is approved.";

    public async Task<LegacySupplierImportResult> ImportAsync(IReadOnlyList<LegacySupplierImportRow> suppliers, IReadOnlyList<LegacySupplierProductImportRow> associations, bool apply, CancellationToken cancellationToken = default)
    {
        var lineage = suppliers.Select(row => row.SourceLineageId).Concat(associations.Select(row => row.SourceLineageId)).Distinct(StringComparer.Ordinal).SingleOrDefault();
        var existingSuppliers = lineage is null ? [] : await db.Suppliers.Where(supplier => supplier.LegacySourceSystem == lineage && supplier.LegacySourceTable == "Vendor").ToListAsync(cancellationToken);
        var supplierBySource = existingSuppliers.ToDictionary(supplier => supplier.LegacySourceId!, StringComparer.Ordinal);
        var allCodes = await db.Suppliers.Select(supplier => new { supplier.Id, supplier.Code }).ToListAsync(cancellationToken);
        var duplicateCodes = suppliers.Where(row => !string.IsNullOrWhiteSpace(row.Code)).GroupBy(row => row.Code!.Trim(), StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var exceptions = new List<LegacySupplierImportException>();
        var supplierReady = 0; var supplierAdded = 0; var supplierUpdated = 0; var supplierUnchanged = 0;
        var now = clock.UtcNow;

        foreach (var row in suppliers.OrderBy(row => row.SourceRecordId, StringComparer.Ordinal))
        {
            var invalidField = TooLong((nameof(row.SourceRecordId), row.SourceRecordId, 240), (nameof(row.Code), row.Code, 50), (nameof(row.NameAr), row.NameAr, 200), (nameof(row.NameEn), row.NameEn, 200), (nameof(row.Mobile), row.Mobile, 80), (nameof(row.Telephone), row.Telephone, 80), (nameof(row.Address), row.Address, 500), (nameof(row.CompanyCode), row.CompanyCode, 80), (nameof(row.ActiveRaw), row.ActiveRaw, 50), (nameof(row.DeletedRaw), row.DeletedRaw, 50));
            if (invalidField is not null) { exceptions.Add(new("Vendor", row.SourceRecordId, $"FieldTooLong:{invalidField}")); continue; }
            var originalCode = Clean(row.Code);
            var code = IsUsableCode(originalCode) ? originalCode! : $"LEG-{row.SourceRecordId}";
            var sourceName = Clean(row.NameAr) ?? Clean(row.NameEn);
            var nameAr = sourceName ?? $"اسم غير متوفر (Vendor ID {row.SourceRecordId})";
            if (code.Length > 50) { exceptions.Add(new("Vendor", row.SourceRecordId, "GeneratedSupplierCodeTooLong")); continue; }
            if (sourceName is null) exceptions.Add(new("Vendor", row.SourceRecordId, "MissingSupplierNamePreservedBySourceId"));
            if (duplicateCodes.Contains(code)) { exceptions.Add(new("Vendor", row.SourceRecordId, "DuplicateSourceSupplierCode")); continue; }
            supplierBySource.TryGetValue(row.SourceRecordId, out var supplier);
            if (supplier is null && allCodes.Any(item => item.Code == code)) { exceptions.Add(new("Vendor", row.SourceRecordId, "TargetSupplierCodeCollision")); continue; }
            if (supplier is not null && allCodes.Any(item => item.Id != supplier.Id && item.Code == code)) { exceptions.Add(new("Vendor", row.SourceRecordId, "TargetSupplierCodeCollision")); continue; }
            supplierReady++;
            if (supplier is null)
            {
                if (!apply)
                {
                    supplierBySource[row.SourceRecordId] = new Supplier { Id = Guid.NewGuid(), Code = code, NameAr = nameAr, Lifecycle = SupplierLifecycle.Blocked, LegacySourceSystem = row.SourceLineageId, LegacySourceTable = "Vendor", LegacySourceId = row.SourceRecordId };
                    continue;
                }
                supplier = new Supplier
                {
                    Id = Guid.NewGuid(), Code = code, NameAr = nameAr, NameEn = Clean(row.NameEn), Mobile = Clean(row.Mobile),
                    Telephone = Clean(row.Telephone), Phone = Clean(row.Mobile) ?? Clean(row.Telephone), Address = Clean(row.Address), CompanyCode = Clean(row.CompanyCode),
                    Lifecycle = IsSourceEligible(row) ? SupplierLifecycle.Active : SupplierLifecycle.Blocked, Provenance = "LEGACY_EVIDENCE", LegacySourceSystem = row.SourceLineageId,
                    LegacySourceTable = "Vendor", LegacySourceId = row.SourceRecordId, LegacyReviewReason = IsSourceEligible(row) ? null : ReviewText,
                    LegacyOriginalCodeRaw = row.Code,
                    CreatedByUserId = user.UserId, UpdatedByUserId = user.UserId, CreatedAtUtc = now, UpdatedAtUtc = now
                };
                ApplyEvidence(supplier, row);
                if (IsSourceEligible(row)) supplier.LegacyReviewReason = null;
                else if (sourceName is null) supplier.LegacyReviewReason = "Legacy supplier source ID is preserved; a verified name is missing and this supplier remains blocked.";
                db.Suppliers.Add(supplier); supplierBySource.Add(row.SourceRecordId, supplier); allCodes.Add(new { supplier.Id, supplier.Code }); supplierAdded++;
                continue;
            }
            if (string.Equals(supplier.LegacySourceFingerprint, row.RowFingerprint, StringComparison.Ordinal))
            {
                if (apply) supplier.LegacyImportedProfileJson = BackfillImportedValues(supplier.LegacyImportedProfileJson, new Dictionary<string, string?> { [nameof(supplier.Phone)] = Clean(row.Mobile) ?? Clean(row.Telephone) });
                if (apply && supplier.Lifecycle == SupplierLifecycle.Blocked && string.Equals(supplier.LegacyReviewReason, ReviewText, StringComparison.Ordinal) && IsSourceEligible(row))
                {
                    supplier.Lifecycle = SupplierLifecycle.Active; supplier.LegacyReviewReason = null; supplier.UpdatedAtUtc = now; supplier.UpdatedByUserId = user.UserId;
                }
                supplierUnchanged++; continue;
            }
            if (!apply) { supplierUpdated++; continue; }
            var old = ReadImportedValues(supplier.LegacyImportedProfileJson);
            var manualConflict = false;
            _ = TryApply(nameof(supplier.Code), supplier.Code, code, old, value => supplier.Code = value ?? supplier.Code, out var conflict); manualConflict |= conflict;
            _ = TryApply(nameof(supplier.NameAr), supplier.NameAr, nameAr, old, value => supplier.NameAr = value ?? supplier.NameAr, out conflict); manualConflict |= conflict;
            _ = TryApply(nameof(supplier.NameEn), supplier.NameEn, Clean(row.NameEn), old, value => supplier.NameEn = value, out conflict); manualConflict |= conflict;
            _ = TryApply(nameof(supplier.Mobile), supplier.Mobile, Clean(row.Mobile), old, value => supplier.Mobile = value, out conflict); manualConflict |= conflict;
            _ = TryApply(nameof(supplier.Telephone), supplier.Telephone, Clean(row.Telephone), old, value => supplier.Telephone = value, out conflict); manualConflict |= conflict;
            _ = TryApply(nameof(supplier.Address), supplier.Address, Clean(row.Address), old, value => supplier.Address = value, out conflict); manualConflict |= conflict;
            _ = TryApply(nameof(supplier.CompanyCode), supplier.CompanyCode, Clean(row.CompanyCode), old, value => supplier.CompanyCode = value, out conflict); manualConflict |= conflict;
            _ = TryApply(nameof(supplier.Phone), supplier.Phone, Clean(row.Mobile) ?? Clean(row.Telephone), old, value => supplier.Phone = value, out conflict); manualConflict |= conflict;
            ApplyEvidence(supplier, row); supplier.LegacyOriginalCodeRaw ??= row.Code;
            // Lifecycle changes are applied only while still at the importer-owned initial state.
            if (supplier.Lifecycle == SupplierLifecycle.Blocked && string.Equals(supplier.LegacyReviewReason, ReviewText, StringComparison.Ordinal) && IsSourceEligible(row)) { supplier.Lifecycle = SupplierLifecycle.Active; supplier.LegacyReviewReason = null; }
            supplier.UpdatedByUserId = user.UserId; supplier.UpdatedAtUtc = now;
            if (manualConflict) { supplier.LegacyReviewReason = ReviewText + " Manual corrections were preserved."; exceptions.Add(new("Vendor", row.SourceRecordId, "ManualSupplierCorrectionPreserved")); }
            supplierUpdated++;
        }

        var validSourceSupplierIds = supplierBySource.Keys.ToHashSet(StringComparer.Ordinal);
        var candidateAssociations = new List<(LegacySupplierProductImportRow Row, Supplier Supplier)>();
        foreach (var row in associations.OrderBy(row => row.SourceRecordId, StringComparer.Ordinal))
        {
            var invalidField = TooLong((nameof(row.SourceRecordId), row.SourceRecordId, 240), (nameof(row.SupplierProductCode), row.SupplierProductCode, 120), (nameof(row.BuyPriceRaw), row.BuyPriceRaw, 120), (nameof(row.TaxPriceRaw), row.TaxPriceRaw, 120), (nameof(row.SellPriceRaw), row.SellPriceRaw, 120), (nameof(row.Discount1Raw), row.Discount1Raw, 120), (nameof(row.Discount2Raw), row.Discount2Raw, 120), (nameof(row.Discount3Raw), row.Discount3Raw, 120));
            if (invalidField is not null) { exceptions.Add(new("Product_Vendor", row.SourceRecordId, $"FieldTooLong:{invalidField}")); continue; }
            if (!validSourceSupplierIds.Contains(row.SupplierSourceId) || !supplierBySource.TryGetValue(row.SupplierSourceId, out var supplier)) { exceptions.Add(new("Product_Vendor", row.SourceRecordId, "UnmappedSupplier")); continue; }
            if (!row.CatalogProductId.HasValue) { exceptions.Add(new("Product_Vendor", row.SourceRecordId, "UnmappedProduct")); continue; }
            candidateAssociations.Add((row, supplier));
        }
        var repeatedPairs = candidateAssociations.GroupBy(item => $"{item.Supplier.Id:N}:{item.Row.CatalogProductId:N}", StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.Ordinal);
        var existingAssociations = lineage is null ? [] : await db.SupplierProductAssociations.Where(item => item.LegacySourceSystem == lineage && item.LegacySourceTable == "Product_Vendor").ToListAsync(cancellationToken);
        var associationBySource = existingAssociations.ToDictionary(item => item.LegacySourceId!, StringComparer.Ordinal);
        var operationalProductIds = await db.CatalogProducts.AsNoTracking().Where(item => item.Lifecycle == PharmaCore.Api.Modules.ProductsCatalog.Entities.ProductLifecycle.Active && item.LegacyOperationalStatus == "READY").Select(item => item.Id).ToHashSetAsync(cancellationToken);
        var pairIds = await db.SupplierProductAssociations.Select(item => new { item.Id, item.SupplierId, item.CatalogProductId }).ToListAsync(cancellationToken);
        var associationReady = 0; var associationAdded = 0; var associationUpdated = 0; var associationUnchanged = 0;
        foreach (var (row, supplier) in candidateAssociations)
        {
            var pairKey = $"{supplier.Id:N}:{row.CatalogProductId!.Value:N}";
            if (repeatedPairs.Contains(pairKey)) { exceptions.Add(new("Product_Vendor", row.SourceRecordId, "DuplicateLegacySupplierProductPair")); continue; }
            associationBySource.TryGetValue(row.SourceRecordId, out var association);
            if (association is null && pairIds.Any(item => item.SupplierId == supplier.Id && item.CatalogProductId == row.CatalogProductId.Value)) { exceptions.Add(new("Product_Vendor", row.SourceRecordId, "ExistingSupplierProductPairCollision")); continue; }
            if (association is not null && pairIds.Any(item => item.Id != association.Id && item.SupplierId == supplier.Id && item.CatalogProductId == row.CatalogProductId.Value)) { exceptions.Add(new("Product_Vendor", row.SourceRecordId, "ExistingSupplierProductPairCollision")); continue; }
            associationReady++;
            if (association is null)
            {
                if (!apply) continue;
                association = new SupplierProductAssociation
                {
                    Id = Guid.NewGuid(), SupplierId = supplier.Id, CatalogProductId = row.CatalogProductId.Value,
                    SupplierProductCode = Clean(row.SupplierProductCode), LastBuyPrice = null, IsActive = operationalProductIds.Contains(row.CatalogProductId.Value), Provenance = "LEGACY_EVIDENCE",
                    LegacySourceSystem = row.SourceLineageId, LegacySourceTable = "Product_Vendor", LegacySourceId = row.SourceRecordId,
                    LegacyReviewReason = "The source-ID product link is verified; legacy commercial values remain unapproved.", CreatedAtUtc = now, UpdatedAtUtc = now
                };
                db.SupplierProductAssociations.Add(association); associationBySource.Add(row.SourceRecordId, association); pairIds.Add(new { association.Id, association.SupplierId, association.CatalogProductId });
                ApplyCommercialEvidence(association, row); associationAdded++;
                continue;
            }
            if (string.Equals(association.LegacySourceFingerprint, row.RowFingerprint, StringComparison.Ordinal))
            {
                if (apply) association.LegacyImportedProfileJson = BackfillImportedValues(association.LegacyImportedProfileJson, new Dictionary<string, string?> { [nameof(association.SupplierProductCode)] = Clean(row.SupplierProductCode) });
                if (apply && !association.IsActive && operationalProductIds.Contains(row.CatalogProductId.Value)
                    && association.UpdatedAtUtc == association.CreatedAtUtc && association.LegacyReviewReason == "Legacy price and discount values are preserved as evidence; current applicability is unverified.") { association.IsActive = true; association.LegacyReviewReason = "The source-ID product link is verified; legacy commercial values remain unapproved."; }
                associationUnchanged++; continue;
            }
            if (!apply) { associationUpdated++; continue; }
            association.SupplierId = supplier.Id; association.CatalogProductId = row.CatalogProductId.Value;
            var previousAssociation = ReadImportedValues(association.LegacyImportedProfileJson);
            var sourceProductCode = Clean(row.SupplierProductCode);
            if (previousAssociation.TryGetValue(nameof(association.SupplierProductCode), out var previousProductCode)
                && string.Equals(association.SupplierProductCode, previousProductCode, StringComparison.Ordinal)) association.SupplierProductCode = sourceProductCode;
            else if (!string.Equals(association.SupplierProductCode, sourceProductCode, StringComparison.Ordinal)) exceptions.Add(new("Product_Vendor", row.SourceRecordId, "ManualSupplierProductCodeCorrectionPreserved"));
            ApplyCommercialEvidence(association, row); association.UpdatedAtUtc = now; associationUpdated++;
        }
        if (apply) await db.SaveChangesAsync(cancellationToken);
        return new(suppliers.Count, supplierReady, supplierAdded, supplierUpdated, supplierUnchanged, associations.Count, associationReady, associationAdded, associationUpdated, associationUnchanged, exceptions.Count, exceptions);
    }

    private static void ApplyEvidence(Supplier target, LegacySupplierImportRow row)
    {
        target.LegacySourceFingerprint = row.RowFingerprint; target.LegacyActiveRaw = row.ActiveRaw; target.LegacyDeletedRaw = row.DeletedRaw;
        target.LegacyReviewReason ??= ReviewText;
        target.LegacyImportedProfileJson = JsonSerializer.Serialize(new Dictionary<string, string?>
        {
            [nameof(target.Code)] = IsUsableCode(Clean(row.Code)) ? Clean(row.Code) : $"LEG-{row.SourceRecordId}", [nameof(target.NameAr)] = Clean(row.NameAr) ?? Clean(row.NameEn), [nameof(target.NameEn)] = Clean(row.NameEn),
            [nameof(target.Mobile)] = Clean(row.Mobile), [nameof(target.Telephone)] = Clean(row.Telephone), [nameof(target.Address)] = Clean(row.Address), [nameof(target.CompanyCode)] = Clean(row.CompanyCode),
            [nameof(target.Phone)] = Clean(row.Mobile) ?? Clean(row.Telephone)
        });
    }

    private static void ApplyCommercialEvidence(SupplierProductAssociation target, LegacySupplierProductImportRow row)
    {
        target.LegacySourceFingerprint = row.RowFingerprint; target.LegacyBuyPriceRaw = row.BuyPriceRaw; target.LegacyTaxPriceRaw = row.TaxPriceRaw;
        target.LegacySellPriceRaw = row.SellPriceRaw; target.LegacyDiscount1Raw = row.Discount1Raw; target.LegacyDiscount2Raw = row.Discount2Raw;
        target.LegacyDiscount3Raw = row.Discount3Raw; target.LegacyReviewReason = "The source-ID product link is verified; legacy commercial values remain unapproved.";
        target.LegacyImportedProfileJson = JsonSerializer.Serialize(new Dictionary<string, string?> { [nameof(target.SupplierProductCode)] = Clean(row.SupplierProductCode) });
    }

    private static Dictionary<string, string?> ReadImportedValues(string? json)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string?>>(json ?? "{}") ?? []; }
        catch (JsonException) { return []; }
    }

    private static string BackfillImportedValues(string? json, IReadOnlyDictionary<string, string?> sourceValues)
    {
        var current = ReadImportedValues(json);
        foreach (var (field, value) in sourceValues) current.TryAdd(field, value);
        return JsonSerializer.Serialize(current);
    }

    private static bool TryApply(string field, string? current, string? next, IReadOnlyDictionary<string, string?> previous, Action<string?> set, out bool conflict)
    {
        conflict = false;
        if (!previous.TryGetValue(field, out var old)) return false;
        if (!string.Equals(current, old, StringComparison.Ordinal)) { conflict = !string.Equals(current, next, StringComparison.Ordinal); return false; }
        if (string.Equals(current, next, StringComparison.Ordinal)) return false;
        set(next); return true;
    }

    private static string? TooLong(params (string Name, string? Value, int Limit)[] fields) => fields.FirstOrDefault(field => field.Value?.Length > field.Limit).Name is { Length: > 0 } name ? name : null;

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool IsUsableCode(string? code) => !string.IsNullOrWhiteSpace(code) && code.Trim() is not ("-" or "0" or "N/A" or "NA");
    private static bool IsSourceEligible(LegacySupplierImportRow row) =>
        string.Equals(Clean(row.ActiveRaw), "1", StringComparison.OrdinalIgnoreCase)
        && string.Equals(Clean(row.DeletedRaw), "0", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(Clean(row.NameAr) ?? Clean(row.NameEn));
}
