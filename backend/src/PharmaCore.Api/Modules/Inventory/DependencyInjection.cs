using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Inventory.Services;

namespace PharmaCore.Api.Modules.Inventory;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryModule(this IServiceCollection services)
    {
        services.AddScoped<IInventoryReadService, InventoryReadService>();
        services.AddScoped<IInventoryReportingReader, InventoryReportingReader>();
        services.AddScoped<IInventoryCoreService, InventoryCoreService>();
        services.AddScoped<IInventoryShortageService, InventoryShortageService>();
        services.AddScoped<ILegacyOpeningStockImportService, LegacyOpeningStockImportService>();
        services.AddScoped<IInitialStoreProvisioner, InitialStoreProvisioner>();
        return services;
    }
}
