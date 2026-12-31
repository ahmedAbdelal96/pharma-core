using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.CashFinancial.Services;

namespace PharmaCore.Api.Modules.CashFinancial;

public static class DependencyInjection
{
    public static IServiceCollection AddCashFinancialModule(this IServiceCollection services)
    {
        services.AddScoped<ICashFinancialService, CashFinancialService>();
        services.AddScoped<IFinancialDocumentsService, FinancialDocumentsService>();
        services.AddScoped<ICashierShiftService, CashierShiftService>();
        services.AddScoped<ICashFinancialReportingReader, CashFinancialReportingReader>();
        services.AddScoped<ICustomerReportingReader, CashFinancialReportingReader>();
        services.AddScoped<ILegacyFinancialArchive, LegacyFinancialArchive>();
        services.AddScoped<IInitialCashDrawerProvisioner, InitialCashDrawerProvisioner>();
        return services;
    }
}
