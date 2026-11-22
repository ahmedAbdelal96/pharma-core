using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Modules.ProductsCatalog.Interfaces;
using PharmaCore.Api.Modules.ProductsCatalog.Services;

namespace PharmaCore.Api.Modules.ProductsCatalog;

public static class DependencyInjection
{
    public static IServiceCollection AddProductsCatalogModule(this IServiceCollection services)
    {
        services.AddScoped<IProductsCatalogService, ProductsCatalogService>();
        return services;
    }
}
