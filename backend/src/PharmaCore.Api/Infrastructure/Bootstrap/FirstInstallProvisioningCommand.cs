using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.SystemSettings.Interfaces;

namespace PharmaCore.Api.Infrastructure.Bootstrap;

public static class FirstInstallProvisioningCommand
{
    public static async Task ExecuteAsync(IServiceProvider services, Guid ownerUserId, string ownerName, string pharmacyNameAr, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var storeId = await scope.ServiceProvider.GetRequiredService<IInitialStoreProvisioner>()
            .EnsurePrimaryPharmacyStoreAsync(ownerUserId, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IInitialCashDrawerProvisioner>()
            .EnsurePrimaryCashDrawerAsync(storeId, ownerUserId, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IInitialPharmacyProfileProvisioner>()
            .EnsurePharmacyProfileAsync(pharmacyNameAr, ownerName, ownerUserId, cancellationToken);
        Console.WriteLine("First-install pharmacy data provisioned: primary store, empty default cash drawer and pharmacy profile.");
    }
}
