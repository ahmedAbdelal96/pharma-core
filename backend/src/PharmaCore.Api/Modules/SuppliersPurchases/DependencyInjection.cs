using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;
using PharmaCore.Api.Modules.SuppliersPurchases.Services;

namespace PharmaCore.Api.Modules.SuppliersPurchases;

public static class DependencyInjection
{
    public static IServiceCollection AddSuppliersPurchasesModule(this IServiceCollection services)
    {
        services.AddScoped<ISuppliersPurchasesService, SuppliersPurchasesService>();
        services.AddScoped<ILegacySupplierImporter, LegacySupplierImporter>();
        services.AddScoped<ILegacyPurchaseImporter, LegacyPurchaseImporter>();
        services.AddScoped<IPurchasesReportingReader, PurchasesReportingReader>();
        services.AddScoped<ISupplierPurchasesReportingReader, PurchasesReportingReader>();
        services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
        return services;
    }
}
