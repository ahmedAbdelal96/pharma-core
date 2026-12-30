using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.LegacyImport.Entities;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;

namespace PharmaCore.Api.Modules.LegacyImport.Services;

public sealed class LegacyImportReportingReader(PharmaCoreDbContext db, IOptions<LegacyImportOptions> options) : ILegacyImportReportingReader
{
    public async Task<LegacyImportReportingSnapshot> ReadReportingSnapshotAsync(CancellationToken ct = default)
    {
        var evidence = db.LegacyFinancialEvidence.AsNoTracking();
        var count = await evidence.CountAsync(ct);
        var review = await evidence.CountAsync(item => item.ReviewStatus == "NeedsReview" && item.IsCurrentSnapshot, ct);
        var latestSuccessful = await db.UnifiedLegacyRefreshExecutions.AsNoTracking()
            .Where(execution => execution.Status == UnifiedLegacyRefreshStatus.Completed)
            .MaxAsync(execution => (DateTimeOffset?)execution.CompletedAtUtc, ct);
        var latest = await db.UnifiedLegacyRefreshExecutions.AsNoTracking()
            .OrderByDescending(execution => execution.StartedAtUtc)
            .Select(execution => new { execution.Status, execution.FailureCode, execution.StartedAtUtc })
            .FirstOrDefaultAsync(ct);
        var baseline = await db.LegacyImportSourceSnapshots.AsNoTracking()
            .Where(snapshot => snapshot.IsCurrentBaseline)
            .OrderByDescending(snapshot => snapshot.CapturedAtUtc)
            .Select(snapshot => new { snapshot.IsReadOnlyVerified, snapshot.CapturedAtUtc })
            .FirstOrDefaultAsync(ct);
        return new(count, review, latestSuccessful, options.Value.Mode, latest?.Status.ToString(), latest?.FailureCode,
            latest?.StartedAtUtc, baseline is not null, baseline?.IsReadOnlyVerified ?? false, baseline?.CapturedAtUtc);
    }
}
