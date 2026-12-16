using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.CashFinancial.DTOs;

public sealed class QueryLegacyFinancialEvidenceRequest
{
    public string? Search { get; set; }
    public string? SourceTable { get; set; }
    public string? EvidenceKind { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? SupplierId { get; set; }
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed record LegacyFinancialEvidenceResponse(
    Guid Id, string SourceTable, string SourceRecordId, string EvidenceKind,
    string ClassificationStatus, string ReviewStatus, string? SourceDateText,
    string? AmountText, Guid? CustomerId, string? CustomerNameAr,
    Guid? SupplierId, string? SupplierNameAr, string? ActorNameAr,
    int RelationshipCount, string? ReviewNote);

public sealed record LegacyFinancialEvidenceLinkResponse(
    string RelationshipKind, string RelatedSourceTable, string RelatedSourceRecordId,
    Guid? TargetDocumentId, Guid? TargetLineId, string ResolutionStatus, string ReferenceField);

public sealed record LegacyFinancialEvidenceDetailResponse(
    Guid Id, string SourceTable, string SourceRecordId, string EvidenceKind,
    string ClassificationStatus, string ReviewStatus, string? SourceDateText,
    string? AmountText, Guid? CustomerId, string? CustomerNameAr,
    Guid? SupplierId, string? SupplierNameAr, string? ActorNameAr,
    IReadOnlyDictionary<string, string?> SourceFields,
    IReadOnlyList<LegacyFinancialEvidenceLinkResponse> Relationships,
    string? ReviewNote, DateTimeOffset ImportedAtUtc);

public sealed record LegacyFinancialTableCount(string SourceTable, int SourceRows);
public sealed record LegacyFinancialReconciliationResponse(
    Guid RunId, string BackupFileName, string SnapshotFingerprint,
    IReadOnlyList<LegacyFinancialTableCount> SourceTables,
    int ArchivedRows, int FinancialTransactions, int PartyHistoryRows,
    int AccountDefinitions, int CashLocationDefinitions, int BankDefinitions,
    int AdjustmentReasons, int RelationshipOccurrences, int MatchedRelationships,
    int UnmatchedRelationships, int ReusedFinancialIds,
    int OpeningBalancesPosted, int RowsAwaitingReview,
    IReadOnlyDictionary<string, int> AmountComparisonCounts,
    string BalanceStrategy);

public sealed record LegacyFinancialImportResult(
    int ArchivedRows, int CreatedRows, int UnchangedRows, int FinancialTransactions, int PartyHistoryRows,
    int AccountDefinitions, int CashLocationDefinitions, int BankDefinitions,
    int AdjustmentReasons, int RelationshipOccurrences, int MatchedRelationships,
    int UnmatchedRelationships, int ReusedFinancialIds, int RowsAwaitingReview,
    IReadOnlyDictionary<string, int> AmountComparisonCounts,
    IReadOnlyList<string> Exceptions);

public sealed record ReviewLegacyFinancialEvidenceRequest(string ReviewNote);
