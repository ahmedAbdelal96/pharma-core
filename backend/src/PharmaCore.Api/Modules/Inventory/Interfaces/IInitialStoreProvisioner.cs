namespace PharmaCore.Api.Modules.Inventory.Interfaces;

/// <summary>Creates the native pharmacy-wide store during an explicitly requested first installation.</summary>
public interface IInitialStoreProvisioner
{
    Task<Guid> EnsurePrimaryPharmacyStoreAsync(Guid ownerUserId, CancellationToken cancellationToken = default);
}
