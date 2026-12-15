namespace PharmaCore.Api.Modules.SuppliersPurchases.DTOs;

public sealed record LegacyPurchaseImportResult(int DocumentsImported, int PurchaseDocuments, int ReturnDocuments, int LinesImported, int TemporaryHeadersPreserved, int TemporaryLinesPreserved, int Exceptions, int UnmappedSuppliers, int UnmappedStores, int UnmappedProducts, int UnresolvedUnits, int UnlinkedLines, IReadOnlyList<LegacyPurchaseImportException> ExceptionDetails);
public sealed record LegacyPurchaseImportException(string SourceTable, string SourceRecordId, string Reason);
public sealed record LegacyPurchaseEvidenceResponse(Guid Id, string DocumentKind, string SourceTable, string SourceRecordId, string? DocumentNumber, DateOnly? DocumentDate, string HistoricalStatus, Guid? SupplierId, Guid? StoreLocationId, string RawHeaderJson, string MappingReviewJson, IReadOnlyList<LegacyPurchaseLineEvidenceResponse> Lines);
public sealed record LegacyPurchaseLineEvidenceResponse(string SourceRecordId, Guid? CatalogProductId, string UnitStatus, string RawLineJson, string MappingReviewJson);
public sealed class QueryLegacyPurchaseEvidenceRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public Guid? SupplierId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Kind { get; set; }
    public string? Search { get; set; }
    public PharmaCore.Api.Common.Pagination.PageRequest ToPageRequest() => new(Page, PageSize);
}
