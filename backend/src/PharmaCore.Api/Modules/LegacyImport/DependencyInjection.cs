using Microsoft.Extensions.Options;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.Services;

namespace PharmaCore.Api.Modules.LegacyImport;

public static class DependencyInjection
{
    public static IServiceCollection AddLegacyImportModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LegacyImportOptions>(configuration.GetSection("LegacyImport"));
        services.AddScoped<ILegacyImportService, LegacyImportService>();
        services.AddScoped<ILegacySourceReader, SqlServerLegacySourceReader>();
        services.AddScoped<ILegacyBusinessImportService, LegacyBusinessImportService>();
        services.AddScoped<IUnifiedLegacyRefreshService, UnifiedLegacyRefreshService>();
        services.AddScoped<ILegacyImportReportingReader, LegacyImportReportingReader>();
        return services;
    }
}
