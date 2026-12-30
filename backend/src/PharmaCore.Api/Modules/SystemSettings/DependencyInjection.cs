using Microsoft.Extensions.DependencyInjection;

namespace PharmaCore.Api.Modules.SystemSettings;

public static class DependencyInjection
{
    public static IServiceCollection AddSystemSettingsModule(this IServiceCollection services)
    {
        services.AddScoped<Services.SystemSettingsService>();
        services.AddScoped<Interfaces.ISystemSettingsService>(provider => provider.GetRequiredService<Services.SystemSettingsService>());
        services.AddScoped<Interfaces.IPharmacyIdentityReader>(provider => provider.GetRequiredService<Services.SystemSettingsService>());
        services.AddScoped<Interfaces.IInitialPharmacyProfileProvisioner>(provider => provider.GetRequiredService<Services.SystemSettingsService>());
        services.AddScoped<Interfaces.IReceiptTemplateReader>(provider => provider.GetRequiredService<Services.SystemSettingsService>());
        services.AddScoped<Interfaces.IBarcodeLabelConfigReader, Services.BarcodeLabelConfigReader>();
        return services;
    }
}
