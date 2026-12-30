using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.Services;

/// <summary>
/// Label reference codes. Item code/ID and supplier code are printed as text
/// for the owner; neither is ever the scannable barcode value (PrintBarcode).
/// </summary>
internal static class ProductLabelCodes
{
    public static async Task<string?> ResolveItemCodeAsync(PharmaCoreDbContext db, CatalogProduct product, CancellationToken ct)
    {
        var identifiers = await db.ProductIdentifiers.AsNoTracking()
            .Where(x => x.CatalogProductId == product.Id
                && (x.Kind == "ProductCode" || x.Kind == "InternalCode")
                && x.ReviewState != "REJECTED" && x.ReviewState != "COLLISION")
            .OrderBy(x => x.Kind == "ProductCode" ? 0 : 1).ThenBy(x => x.RawValue)
            .Select(x => x.RawValue).ToListAsync(ct);
        // Ambiguous duplicate codes stay honest: only a unique value prints.
        var distinct = identifiers.Distinct(StringComparer.Ordinal).ToList();
        if (distinct.Count == 1) return distinct[0];
        if (distinct.Count > 1) return null;
        return string.IsNullOrWhiteSpace(product.LegacySourceId) ? null : product.LegacySourceId.Trim();
    }

    public static async Task<(Guid? SupplierId, string? SupplierCode)> ResolveSupplierAsync(
        PharmaCoreDbContext db, Guid? supplierId, CancellationToken ct)
    {
        if (!supplierId.HasValue) return (null, null);
        var supplier = await db.Suppliers.AsNoTracking()
            .Where(x => x.Id == supplierId.Value)
            .Select(x => new { x.Id, x.Code, x.LegacyOriginalCodeRaw, x.LegacySourceId })
            .SingleOrDefaultAsync(ct);
        if (supplier is null) return (null, null);
        var code = !string.IsNullOrWhiteSpace(supplier.LegacyOriginalCodeRaw)
            ? supplier.LegacyOriginalCodeRaw.Trim()
            : supplier.Code.StartsWith("LEG-", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(supplier.LegacySourceId)
                ? supplier.LegacySourceId.Trim()
                : supplier.Code;
        return (supplier.Id, string.IsNullOrWhiteSpace(code) ? null : code);
    }
}
