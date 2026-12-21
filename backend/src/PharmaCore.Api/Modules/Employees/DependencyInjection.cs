using Microsoft.Extensions.DependencyInjection;

namespace PharmaCore.Api.Modules.Employees;

public static class DependencyInjection
{
    public static IServiceCollection AddEmployeesModule(this IServiceCollection services)
    {
        services.AddScoped<Interfaces.IEmployeeIdentityLinkService, Services.EmployeeIdentityLinkService>();
        services.AddScoped<Interfaces.IEmployeeService, Services.EmployeeService>();
        services.AddScoped<Interfaces.IMonthlySalaryService, Services.MonthlySalaryService>();
        services.AddScoped<Interfaces.IEmployeeReportingReader, Services.EmployeeReportingReader>();
        return services;
    }
}
