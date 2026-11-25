using PharmaCore.Api.Common.Logging;
using PharmaCore.Api.Common.Middleware;
using PharmaCore.Api.Extensions;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Infrastructure.Bootstrap;
using PharmaCore.Api.Modules.Employees;
using PharmaCore.Api.Modules.Identity;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Platform;
using PharmaCore.Api.Modules.SystemSettings;
using PharmaCore.Api.Modules.ProductsCatalog;
using PharmaCore.Api.Modules.Inventory;
using PharmaCore.Api.Modules.SuppliersPurchases;
using PharmaCore.Api.Modules.Customers;
using PharmaCore.Api.Modules.CashFinancial;
using PharmaCore.Api.Modules.Sales;
using PharmaCore.Api.Modules.LegacyImport;

using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

var legacyUploadLimit = builder.Configuration.GetValue<long?>("LegacyImport:MaxUploadBytes");
if (legacyUploadLimit is > 0)
{
    builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = legacyUploadLimit);
    builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = legacyUploadLimit.Value);
}

builder.Logging.AddPharmaCoreLogging();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCommonServices(builder.Configuration, builder.Environment);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPlatformModule();
builder.Services.AddSystemSettingsModule();
builder.Services.AddIdentityModule();
builder.Services.AddEmployeesModule();
builder.Services.AddProductsCatalogModule();
builder.Services.AddInventoryModule();
builder.Services.AddSuppliersPurchasesModule();
builder.Services.AddCustomersModule();
builder.Services.AddCashFinancialModule();
builder.Services.AddSalesModule();
builder.Services.AddLegacyImportModule(builder.Configuration);
builder.Services.AddCors(options =>
{
    var frontendOrigin = builder.Configuration["Frontend:Origin"] ?? "http://localhost:5173";
    options.AddPolicy("Frontend", policy => policy
        .WithOrigins(frontendOrigin)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

var app = builder.Build();

if (BootstrapCommand.IsRequested(args))
{
    await using var bootstrapScope = app.Services.CreateAsyncScope();
    var bootstrap = bootstrapScope.ServiceProvider.GetRequiredService<IBootstrapService>();
    var result = await bootstrap.BootstrapAsync(BootstrapCommand.ReadRequest(args));
    Console.WriteLine($"Bootstrap completed for {result.Username}. The initial credential must be changed at first login.");
    return;
}

app.UseCommonMiddleware();
app.UseRouting();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseMiddleware<DeniedAuditMiddleware>();
app.UseMiddleware<CsrfProtectionMiddleware>();
app.UseMiddleware<PasswordChangeRequiredMiddleware>();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapHealthChecks("/health");
app.MapControllers();

app.Run();

public partial class Program;
