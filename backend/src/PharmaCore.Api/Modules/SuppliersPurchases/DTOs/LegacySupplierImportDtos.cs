namespace PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

public sealed record LegacySupplierImportRow(
    string SourceLineageId, string SourceRecordId, string RowFingerprint, string? Code, string? NameAr, string? NameEn,
    string? Mobile, string? Telephone, string? Address, string? CompanyCode, string? ActiveRaw, string? DeletedRaw, int LegacyPurchaseHeaderCount = 0);

public sealed record LegacySupplierProductImportRow(
    string SourceLineageId, string SourceRecordId, string RowFingerprint, string SupplierSourceId,
    Guid? CatalogProductId, string? SupplierProductCode, string? BuyPriceRaw, string? TaxPriceRaw,
    string? SellPriceRaw, string? Discount1Raw, string? Discount2Raw, string? Discount3Raw);

public sealed record LegacySupplierImportException(string SourceTable, string SourceRecordId, string Reason);

public sealed record LegacySupplierImportResult(
    int SupplierSourceRows, int SupplierReadyRows, int SuppliersImported, int SuppliersUpdated, int SuppliersUnchanged,
    int ProductSupplierSourceRows, int ProductSupplierReadyRows, int ProductSuppliersImported, int ProductSuppliersUpdated,
    int ProductSuppliersUnchanged, int ReviewRows, IReadOnlyList<LegacySupplierImportException> Exceptions);
