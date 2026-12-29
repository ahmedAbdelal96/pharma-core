namespace PharmaCore.Api.Modules.SystemSettings.Interfaces;

/// <summary>Creates the pharmacy profile from information explicitly entered during first installation.</summary>
public interface IInitialPharmacyProfileProvisioner
{
    Task EnsurePharmacyProfileAsync(string pharmacyNameAr, string ownerName, Guid ownerUserId, CancellationToken cancellationToken = default);
}
