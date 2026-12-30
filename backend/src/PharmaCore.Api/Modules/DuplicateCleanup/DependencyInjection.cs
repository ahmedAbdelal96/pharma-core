using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Modules.DuplicateCleanup.Interfaces;
using PharmaCore.Api.Modules.DuplicateCleanup.Services;

namespace PharmaCore.Api.Modules.DuplicateCleanup;

public static class DependencyInjection
{
    public static IServiceCollection AddDuplicateCleanupModule(this IServiceCollection services)
    {
        services.AddScoped<IDuplicateCleanupService, DuplicateCleanupService>();
        return services;
    }
}
