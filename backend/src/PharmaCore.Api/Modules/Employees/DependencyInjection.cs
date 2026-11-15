using Microsoft.Extensions.DependencyInjection;

namespace PharmaCore.Api.Modules.Employees;

public static class DependencyInjection
{
    public static IServiceCollection AddEmployeesModule(this IServiceCollection services)
    {
        // Employee application workflows are intentionally outside this database phase.
        return services;
    }
}
