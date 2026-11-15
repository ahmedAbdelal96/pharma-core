using Microsoft.Extensions.DependencyInjection;

namespace PharmaCore.Api.Modules.Identity;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        // Authentication and authorization workflows require a separate approved contract.
        return services;
    }
}
