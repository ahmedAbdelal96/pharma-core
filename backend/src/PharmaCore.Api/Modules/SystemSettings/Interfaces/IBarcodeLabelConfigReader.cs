namespace PharmaCore.Api.Modules.SystemSettings.Interfaces;

public sealed record BarcodeLabelIdentity(string? PharmacyName, string? PharmacyPhone);

public interface IBarcodeLabelConfigReader
{
    Task<BarcodeLabelIdentity> ReadAsync(CancellationToken cancellationToken = default);
}
