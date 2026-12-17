using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Modules.Sales.Interfaces;
using PharmaCore.Api.Modules.Sales.Services;

namespace PharmaCore.Api.Modules.Sales;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesModule(this IServiceCollection services)
    {
        services.AddScoped<ISalesService, SalesService>();
        services.AddScoped<ILegacySalesArchive, LegacySalesArchive>();
        services.AddScoped<ISalesReportingReader, SalesReportingReader>();
        return services;
    }
}
