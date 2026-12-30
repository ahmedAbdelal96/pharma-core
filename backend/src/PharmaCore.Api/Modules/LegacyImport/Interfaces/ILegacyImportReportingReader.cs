namespace PharmaCore.Api.Modules.LegacyImport.Interfaces;

/// <summary>Read-only LegacyImport-owned source evidence and refresh coverage.</summary>
public sealed record LegacyImportReportingSnapshot(
    int FinancialEvidenceCount,
    int FinancialItemsNeedingReview,
    DateTimeOffset? LastSuccessfulRefreshUtc,
    string Mode = "PostCutover",
    string? LatestRefreshStatus = null,
    string? LatestRefreshFailureCode = null,
    DateTimeOffset? LatestRefreshStartedAtUtc = null,
    bool HasCurrentBaseline = false,
    bool CurrentBaselineReadOnlyVerified = false,
    DateTimeOffset? CurrentBaselineCapturedAtUtc = null);

public interface ILegacyImportReportingReader
{
    Task<LegacyImportReportingSnapshot> ReadReportingSnapshotAsync(CancellationToken cancellationToken = default);
}
