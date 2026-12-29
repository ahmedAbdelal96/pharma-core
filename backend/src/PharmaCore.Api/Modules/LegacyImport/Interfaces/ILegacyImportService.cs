using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.LegacyImport.DTOs;

namespace PharmaCore.Api.Modules.LegacyImport.Interfaces;

public interface ILegacyImportService
{
    Task<IReadOnlyList<LegacyBackupResponse>> GetBackupsAsync(CancellationToken cancellationToken = default);
    Task<LegacyBackupResponse> UploadBackupAsync(IFormFile file, CancellationToken cancellationToken = default);
    Task<LegacyImportRunResponse> RefreshAsync(RefreshLegacyBackupRequest request, CancellationToken cancellationToken = default);
    Task<LegacyImportRunResponse?> GetLatestRunAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<LegacyImportChangeResponse>> GetChangesAsync(Guid runId, QueryLegacyImportChangesRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<LegacyProductReadinessResponse>> GetProductReadinessAsync(Guid runId, int page, int pageSize, string? status, CancellationToken cancellationToken = default);
    Task<LegacyProductArchiveHistoryResponse> GetProductArchiveHistoryAsync(Guid productId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<LegacyProductPromotionResponse> PromoteProductsAsync(Guid runId, CancellationToken cancellationToken = default);
}

public interface ILegacySourceReader
{
    Task<LegacySourceSnapshotData> ReadBackupAsync(string backupFilePath, CancellationToken cancellationToken = default);
}

public sealed record LegacySourceSnapshotData(
    string SourceLineageId,
    string SourceDatabaseName,
    string BackupFileName,
    string BackupFingerprint,
    string AnalysisDatabaseName,
    string SchemaFingerprint,
    bool IsReadOnlyVerified,
    int BackupSetPosition,
    DateTimeOffset? BackupStartedAtUtc,
    IReadOnlyList<LegacyProductSourceRow> Products,
    IReadOnlyList<LegacyInventorySourceRow> Inventory,
    IReadOnlyList<LegacyUnitSourceRow> Units,
    IReadOnlyList<LegacyStoreSourceRow> Stores,
    IReadOnlyList<LegacyBusinessSourceRow> BusinessRows,
    IReadOnlyList<LegacyArchiveTableSource> ArchiveTables,
    IReadOnlyList<LegacyArchiveRowSource> ArchiveRows)
{
    public Func<CancellationToken, IAsyncEnumerable<LegacyArchiveRowSource>>? ArchiveStreamFactory { get; init; }
    public Func<CancellationToken, IAsyncEnumerable<LegacyBusinessSourceRow>>? BusinessStreamFactory { get; init; }
}

public sealed record LegacyArchiveTableSource(string TableName, string SchemaJson, long RowCount, IReadOnlyList<string> ExcludedSensitiveColumns);

public sealed record LegacyArchiveRowSource(string TableName, long RowOrdinal, string? SourceKeyJson, string RowFingerprint, string DataJson);

public sealed record LegacyBusinessSourceRow(string SourceTable, string SourceRecordId, string CanonicalSourceKeyJson, string RowFingerprint, string? DisplayName, string RawDataJson);

public sealed record LegacyUnitSourceRow(string SourceRecordId, string? NameAr, string? NameEn, string? DeletedRaw);

public sealed record LegacyStoreSourceRow(string SourceRecordId, string? Code, string? NameAr, string? NameEn, string? ActiveRaw,
    int InventoryRowCount, int SalesHeaderCount, int PurchaseHeaderCount);

public sealed record LegacyProductSourceRow(
    string SourceRecordId,
    string CanonicalSourceKeyJson,
    string RowFingerprint,
    string? NameAr,
    string? NameEn,
    string? ScientificName,
    string? ProductCode,
    string? FastCode,
    string? InternalCode,
    string? PrintBarcodeFlagRaw,
    long? CompanyId,
    long? GroupId,
    long? DescriptionId,
    long? SiteId,
    string? Unit1Raw,
    string? Unit2Raw,
    string? Unit3Raw,
    string? Unit1Part2Raw,
    string? Unit1Part3Raw,
    string? SaleUnitRaw,
    string? SellPriceText,
    string? BuyPriceText,
    string? TaxPriceText,
    string? ActiveRaw,
    string? DeletedRaw,
    string? HasExpiryRaw)
{
    public IReadOnlyList<LegacyIdentifierSourceValue> IdentifierCandidates { get; init; } = [];
    public string? Unit2SellPriceText { get; init; }
    public string? Unit3SellPriceText { get; init; }
    public string? CompanyNameAr { get; init; }
    public string? CompanyNameEn { get; init; }
    public string? GroupNameAr { get; init; }
    public string? GroupNameEn { get; init; }
    public string? DescriptionNameAr { get; init; }
    public string? DescriptionNameEn { get; init; }
    public string? Unit1Name { get; init; }
    public string? Unit2Name { get; init; }
    public string? Unit3Name { get; init; }
    public string? Unit1SaleRaw { get; init; }
    public string? DrugRaw { get; init; }
    public string? AmountZeroRaw { get; init; }
    public string? MinusRaw { get; init; }
    public string? MadeRaw { get; init; }
}

public sealed record LegacyIdentifierSourceValue(string Kind, string SourceField, string RawValue);

public sealed record LegacyInventorySourceRow(
    string SourceRecordId,
    string CanonicalSourceKeyJson,
    string RowFingerprint,
    long? LegacyStoreId,
    long? LegacyProductId,
    long? LegacyCounterId,
    long? LegacyVendorId,
    string RawQuantityText,
    string? RawBuyPriceText,
    string? RawSellPriceText,
    string? RawTaxPriceText,
    string? RawExpiryText,
    string? RawInsertDateText,
    string? RawUpdateDateText);
