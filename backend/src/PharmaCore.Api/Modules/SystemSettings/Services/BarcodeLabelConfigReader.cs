using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.SystemSettings.Interfaces;

namespace PharmaCore.Api.Modules.SystemSettings.Services;

public sealed class BarcodeLabelConfigReader(PharmaCoreDbContext db) : IBarcodeLabelConfigReader
{
    public async Task<BarcodeLabelIdentity> ReadAsync(CancellationToken cancellationToken = default)
    {
        var config = await db.BarcodeLabelConfigs.AsNoTracking().OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
        var layout = BarcodeLabelLayoutDefaults.FromEntity(config);
        if (!string.IsNullOrWhiteSpace(config?.LabelPharmacyName) || !string.IsNullOrWhiteSpace(config?.LabelPharmacyPhone))
            return new(config!.LabelPharmacyName, config.LabelPharmacyPhone, layout);
        var profile = await db.PharmacyProfiles.AsNoTracking().OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
        return new(profile?.NameAr, profile?.Phone, layout);
    }
}
