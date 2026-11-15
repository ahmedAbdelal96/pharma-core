using Microsoft.Extensions.DependencyInjection;

namespace PharmaCore.Api.Modules.SystemSettings;

public static class DependencyInjection
{
    public static IServiceCollection AddSystemSettingsModule(this IServiceCollection services)
    {
        // The database foundation has no settings API or application service yet.
        return services;
    }
}
