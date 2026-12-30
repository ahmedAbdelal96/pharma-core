using PharmaCore.Api.Modules.SystemSettings.DTOs;

namespace PharmaCore.Api.Modules.SystemSettings.Interfaces;

public sealed record BarcodeLabelIdentity(string? PharmacyName, string? PharmacyPhone, BarcodeLabelLayout? Layout = null);

public interface IBarcodeLabelConfigReader
{
    Task<BarcodeLabelIdentity> ReadAsync(CancellationToken cancellationToken = default);
}
