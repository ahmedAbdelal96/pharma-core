using Microsoft.EntityFrameworkCore;

namespace PharmaCore.Api.Infrastructure.Database;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("PharmaCore");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:PharmaCore must be configured.");
        }

        services.AddDbContext<PharmaCoreDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsAssembly(typeof(PharmaCoreDbContext).Assembly.FullName)));

        services.AddHealthChecks().AddDbContextCheck<PharmaCoreDbContext>("postgresql", tags: ["ready"]);
        return services;
    }
}
