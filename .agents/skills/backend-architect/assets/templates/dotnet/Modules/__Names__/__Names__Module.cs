using __RootNamespace__.Modules.__Names__.Repositories;
using __RootNamespace__.Modules.__Names__.Services;

namespace __RootNamespace__.Modules.__Names__;

public static class __Names__ModuleExtensions
{
    /// <summary>
    /// Registers this module. Its public API is the service only: other modules inject __Names__Service and never
    /// touch the repository or entity (clean boundaries, and the module can be extracted into its own service later).
    /// </summary>
    public static IServiceCollection Add__Names__Module(this IServiceCollection services)
    {
        // The in-memory store must be a singleton; a real EF Core / Dapper repository is Scoped.
        services.AddSingleton<I__Names__Repository, __Names__Repository>();
        services.AddScoped<__Names__Service>();
        return services;
    }
}
