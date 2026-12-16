using System.Text.Json;
using System.ComponentModel.DataAnnotations;

namespace PharmaCore.Api.Modules.LegacyImport.DTOs;

public sealed record StartUnifiedLegacyRefreshRequest([param: Required] string BackupFileName, string? MappingVersion = null);

public sealed record UnifiedLegacyRefreshResponse(
    Guid Id, Guid? LegacyImportRunId, string BackupFileName, string MappingVersion,
    string Status, string CurrentStage, string SourceStageStatus, string ProductsStageStatus,
    string InventoryStageStatus, string BusinessStageStatus, string? FailureCode,
    string? SourceLineageId, string? SourceDatabaseName, string? SnapshotFingerprint,
    DateTimeOffset? SourceBackupStartedAtUtc, DateTimeOffset? SourceCapturedAtUtc,
    bool IsCurrentBaseline, int ProductRows, int InventoryRows, int CustomerRows,
    int SupplierRows, int ProductSupplierRows, int FinancialEvidenceRows,
    JsonElement? ProductsResult, JsonElement? InventoryResult, JsonElement? BusinessResult,
    int AttemptCount, DateTimeOffset StartedAtUtc, DateTimeOffset UpdatedAtUtc, DateTimeOffset? CompletedAtUtc,
    DateTimeOffset? LastSuccessfulUpdateAtUtc);

public sealed record LegacyRefreshModeResponse(string Mode, bool CanUpdateAll, string MessageAr);
