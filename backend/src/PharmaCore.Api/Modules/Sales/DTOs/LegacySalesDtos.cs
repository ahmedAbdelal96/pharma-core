using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.Sales.DTOs;

public sealed class QueryLegacySalesRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }
    public string? Kind { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }
    public Guid? CustomerId { get; set; }
    public string? CustomerSearch { get; set; }
    public PageRequest ToPageRequest() => new(Page, Math.Clamp(PageSize, 1, 100));
}

public sealed record LegacySalesImportResult(
    int DocumentsImported, int SaleDocuments, int ReturnDocuments, int LinesImported,
    int MappedCustomers, int AnonymousWalkInSales, int UnmappedCustomers,
    int MappedStores, int UnmappedStores, int MappedProducts, int UnmappedProducts,
    int MappedCashiers, int UnmappedCashiers, int MappedInsertActors, int UnmappedInsertActors,
    int LinkedReturnLines, int UnlinkedReturnLines, int DuplicateOriginalLineReferences,
    int Exceptions, int RepeatedRowsUpdated, int FinancialEvidenceRowsPreserved,
    int ClassificationsPreserved, int HistoricalEmployeeRecordsPreserved,
    IReadOnlyList<LegacySalesImportException> ExceptionDetails);
public sealed record LegacySalesImportException(string SourceTable, string SourceRecordId, string Reason);

public sealed record LegacySalesSummaryResponse(
    Guid Id, string DocumentKind, string SourceTable, string SourceRecordId,
    string? SourceDocumentNumber, DateTimeOffset? DisplayDate, string DateBasis,
    string CustomerAttribution, string? CustomerNameAr, string? StoreNameAr, string? CashierNameAr,
    string HistoricalStatus, string DisplayTotal, int LineCount, int ExceptionCount,
    Guid? OriginalSaleDocumentId, string SourceReference);

public sealed record LegacySalesLineResponse(
    string SourceRecordId, string? ProductNameAr, string? ProductCode,
    string? Quantity, string? Unit, string? UnitConversion,
    string? UnitPrice, string? LineTotal, string? Discount,
    string? Expiry, Guid? OriginalSaleDocumentId, string? OriginalSaleSourceId,
    IReadOnlyDictionary<string, string?> Evidence, IReadOnlyList<string> ReviewReasons);

public sealed record LegacySalesDetailResponse(
    Guid Id, string DocumentKind, string SourceTable, string SourceRecordId,
    string? SourceDocumentNumber, DateTimeOffset? DisplayDate, DateTimeOffset? SourceInsertedAt,
    string DateBasis, string CustomerAttribution, string? CustomerNameAr,
    string? StoreNameAr, string? CashierNameAr, string? InsertActorNameAr,
    string HistoricalStatus, string DisplayTotal, IReadOnlyDictionary<string, string?> Evidence,
    IReadOnlyList<string> ReviewReasons, Guid? OriginalSaleDocumentId,
    IReadOnlyList<LegacySalesLineResponse> Lines);

public sealed record LegacySalesArchiveCounts(int SalesHeaders, int SalesLines, int ReturnHeaders, int ReturnLines, int Exceptions);
