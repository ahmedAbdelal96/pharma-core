namespace PharmaCore.Api.Modules.SystemSettings.Interfaces;

public interface IPharmacyIdentityReader
{
    Task<PharmacyIdentitySnapshot?> ReadAsync(CancellationToken cancellationToken = default);
}

public sealed record PharmacyIdentitySnapshot(string NameAr, string? NameEn, string? Phone);
