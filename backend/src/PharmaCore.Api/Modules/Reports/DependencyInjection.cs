using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Modules.Reports.Interfaces;
using PharmaCore.Api.Modules.Reports.Services;

namespace PharmaCore.Api.Modules.Reports;

public static class DependencyInjection
{
    public static IServiceCollection AddReportsModule(this IServiceCollection services)
    {
        services.AddScoped<IReportsService, ReportsService>();
        services.AddScoped<IOwnerAlertsService, OwnerAlertsService>();
        return services;
    }
}
