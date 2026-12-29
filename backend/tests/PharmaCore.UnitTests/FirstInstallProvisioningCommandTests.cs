using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.SystemSettings.Interfaces;

namespace PharmaCore.UnitTests;

public sealed class FirstInstallProvisioningCommandTests
{
    [Fact]
    public async Task First_install_provisions_store_drawer_and_profile_through_their_module_contracts()
    {
        var ownerId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var calls = new List<string>();
        var services = new ServiceCollection();
        services.AddSingleton<IInitialStoreProvisioner>(new StoreProvisioner(storeId, calls));
        services.AddSingleton<IInitialCashDrawerProvisioner>(new CashDrawerProvisioner(calls));
        services.AddSingleton<IInitialPharmacyProfileProvisioner>(new PharmacyProfileProvisioner(calls));
        using var provider = services.BuildServiceProvider();

        await FirstInstallProvisioningCommand.ExecuteAsync(provider, ownerId, "أحمد محمد", "صيدلية النور");

        Assert.Equal(["store", "drawer", "profile"], calls);
    }

    [Fact]
    public void Pharmacy_name_is_trimmed_from_the_bootstrap_argument()
    {
        var name = BootstrapCommand.ReadPharmacyName(["--pharmacy-name", "  صيدلية النور  "]);

        Assert.Equal("صيدلية النور", name);
    }

    private sealed class StoreProvisioner(Guid storeId, List<string> calls) : IInitialStoreProvisioner
    {
        public Task<Guid> EnsurePrimaryPharmacyStoreAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            calls.Add("store");
            return Task.FromResult(storeId);
        }
    }

    private sealed class CashDrawerProvisioner(List<string> calls) : IInitialCashDrawerProvisioner
    {
        public Task EnsurePrimaryCashDrawerAsync(Guid storeLocationId, Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            calls.Add("drawer");
            return Task.CompletedTask;
        }
    }

    private sealed class PharmacyProfileProvisioner(List<string> calls) : IInitialPharmacyProfileProvisioner
    {
        public Task EnsurePharmacyProfileAsync(string pharmacyNameAr, string ownerName, Guid ownerUserId, CancellationToken cancellationToken = default)
        {
            calls.Add("profile");
            return Task.CompletedTask;
        }
    }
}
