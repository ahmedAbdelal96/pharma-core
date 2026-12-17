using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;

namespace PharmaCore.Api.Modules.LegacyImport.Services;

public sealed class LegacyImportReportingReader(PharmaCoreDbContext db) : ILegacyImportReportingReader
{
    public async Task<LegacyImportReportingSnapshot> ReadReportingSnapshotAsync(CancellationToken ct = default)
    {
        var evidence = db.LegacyFinancialEvidence.AsNoTracking();
        var count = await evidence.CountAsync(ct);
        var review = await evidence.CountAsync(item => item.ReviewStatus == "NeedsReview" && item.IsCurrentSnapshot, ct);
        var latest = await db.UnifiedLegacyRefreshExecutions.AsNoTracking()
            .Where(execution => execution.Status == UnifiedLegacyRefreshStatus.Completed)
            .MaxAsync(execution => (DateTimeOffset?)execution.CompletedAtUtc, ct);
        return new(count, review, latest);
    }
}
