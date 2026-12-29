namespace PharmaCore.Api.Modules.CashFinancial.Interfaces;

/// <summary>Creates the empty default cash drawer for the first-install primary store.</summary>
public interface IInitialCashDrawerProvisioner
{
    Task EnsurePrimaryCashDrawerAsync(Guid storeLocationId, Guid ownerUserId, CancellationToken cancellationToken = default);
}
