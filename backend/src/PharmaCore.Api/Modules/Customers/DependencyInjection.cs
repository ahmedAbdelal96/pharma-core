using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Modules.Customers.Interfaces;
using PharmaCore.Api.Modules.Customers.Services;

namespace PharmaCore.Api.Modules.Customers;

public static class DependencyInjection
{
    public static IServiceCollection AddCustomersModule(this IServiceCollection services)
    {
        services.AddScoped<ICustomersService, CustomersService>();
        services.AddScoped<ILegacyCustomerImporter, LegacyCustomerImporter>();
        return services;
    }
}
