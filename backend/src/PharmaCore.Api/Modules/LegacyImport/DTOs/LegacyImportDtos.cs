using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Modules.LegacyImport.DTOs;

public sealed record LegacyBackupResponse(string FileName, long SizeBytes, DateTimeOffset LastWriteTimeUtc, string? OriginalFileName = null);

public sealed record RefreshLegacyBackupRequest(
    [param: Required] string BackupFileName,
    string? MappingVersion = null);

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
