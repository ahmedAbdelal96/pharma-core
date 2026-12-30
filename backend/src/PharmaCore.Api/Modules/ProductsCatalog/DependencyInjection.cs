using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.Services;

namespace PharmaCore.Api.Modules.ProductsCatalog;

public static class DependencyInjection
{
    public static IServiceCollection AddProductsCatalogModule(this IServiceCollection services)
    {
        services.AddScoped<ProductsCatalogService>();
        services.AddScoped<IProductsCatalogService>(sp => sp.GetRequiredService<ProductsCatalogService>());
        services.AddScoped<IProductsCatalogReader>(sp => sp.GetRequiredService<ProductsCatalogService>());
        services.AddScoped<ProductPackagingService>();
        services.AddScoped<IProductPackagingService>(sp => sp.GetRequiredService<ProductPackagingService>());
        services.AddScoped<IProductPackagingReader>(sp => sp.GetRequiredService<ProductPackagingService>());
        services.AddScoped<IProductOperationsService, ProductOperationsService>();
        return services;
    }
}
