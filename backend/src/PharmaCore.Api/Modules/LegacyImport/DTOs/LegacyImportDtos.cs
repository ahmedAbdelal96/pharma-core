using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.LegacyImport.DTOs;

public sealed record LegacyBackupResponse(string FileName, long SizeBytes, DateTimeOffset LastWriteTimeUtc, string? OriginalFileName = null);

public sealed record RefreshLegacyBackupRequest(
    [param: Required] string BackupFileName,
    string? MappingVersion = null,
    string? ExpectedSourceLineageId = null);

public sealed record LegacyImportRunResponse(
    Guid Id,
    string Status,
    string BackupFileName,
    string SourceDatabaseName,
    string SnapshotFingerprint,
    int BackupSetPosition,
    DateTimeOffset? SourceBackupStartedAtUtc,
    DateTimeOffset CapturedAtUtc,
    bool IsCurrentBaseline,
    string MappingVersion,
    int ProductRowCount,
    int InventoryRowCount,
    int CustomerRowCount,
    int SupplierRowCount,
    int CompanyRowCount,
    int ProductSupplierRowCount,
    int FinancialEvidenceRowCount,
    int ArchivedTableCount,
    long ArchivedRowCount,
    int ExcludedSensitiveColumnCount,
    int NewCount,
    int ChangedCount,
    int UnchangedCount,
    int ReviewCount,
    int MissingCount,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? FailureReason,
    bool AlreadyProcessed);

public sealed record QueryLegacyImportChangesRequest(int Page = 1, int PageSize = 25, string? Domain = null, string? ChangeKind = null);

public sealed record LegacyImportChangeResponse(
    Guid Id,
    string Domain,
    string SourceTable,
    string SourceRecordId,
    string? DisplayName,
    string ChangeKind,
    string? PreviousFingerprint,
    string? CurrentFingerprint,
    string ReviewReason,
    DateTimeOffset CreatedAtUtc);

public sealed record LegacyProductReadinessResponse(
    Guid ProductId,
    string SourceProductId,
    string? ProductCode,
    string NameAr,
    string? NameEn,
    string Lifecycle,
    string OperationalStatus,
    string? ReviewReason,
    string? Unit1SourceId,
    string? Factor2Raw,
    string? Factor3Raw,
    string? Price1Raw,
    string? Price2Raw,
    string? Price3Raw);

public sealed record LegacyProductArchiveRowResponse(
    string SourceTable,
    long RowOrdinal,
    IReadOnlyDictionary<string, string?> SourceKey,
    IReadOnlyDictionary<string, string?> Fields);

public sealed record LegacyProductArchiveHistoryResponse(
    Guid ProductId,
    string LegacyProductId,
    IReadOnlyList<LegacyProductArchiveRowResponse> Items,
    int Page,
    int PageSize,
    long TotalCount);

public sealed record LegacyProductPromotionResponse(
    Guid RunId,
    bool AlreadyProcessed,
    int SourceProductCount,
    int ImportedCount,
    int UpdatedCount,
    int UnchangedCount,
    int ReviewCount,
    int MissingNameCount,
    int ManualCorrectionConflicts,
    int IdentifierCount,
    int IdentifierCollisionCount,
    int ManufacturerCandidateCount,
    int ClassificationCandidateCount,
    int UnitCandidateCount,
    int ReferenceConflictCount,
    int PackagingDefinitionCount,
    int ActivePriceCount,
    long ElapsedMilliseconds,
    int OperationalReadyCount,
    int UnresolvedProductCount,
    int UnitDictionaryCount,
    int SecondaryLevelReviewCount,
    int EnglishNameFallbackCount,
    int BarcodeConflictCount,
    int MappedReferenceCount,
    int OperationalChangeCount);
