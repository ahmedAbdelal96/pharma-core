namespace PharmaCore.Api.Modules.LegacyImport.Interfaces;

/// <summary>Read-only LegacyImport-owned source evidence and refresh coverage.</summary>
public sealed record LegacyImportReportingSnapshot(int FinancialEvidenceCount, int FinancialItemsNeedingReview, DateTimeOffset? LastSuccessfulRefreshUtc);

public interface ILegacyImportReportingReader
{
    Task<LegacyImportReportingSnapshot> ReadReportingSnapshotAsync(CancellationToken cancellationToken = default);
}
