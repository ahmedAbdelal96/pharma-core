using PharmaCore.Api.Modules.Platform.Interfaces;
using PharmaCore.Api.Modules.Platform.Services;

namespace PharmaCore.Api.Modules.Platform;

public static class DependencyInjection
{
    public static IServiceCollection AddPlatformModule(this IServiceCollection services)
    {
        services.AddScoped<IPlatformService, PlatformService>();
        return services;
    }
}
