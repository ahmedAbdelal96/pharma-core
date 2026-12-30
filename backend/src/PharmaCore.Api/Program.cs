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
using PharmaCore.Api.Modules.Reports;
using PharmaCore.Api.Modules.DuplicateCleanup;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddReportsModule();
builder.Services.AddDuplicateCleanupModule();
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

if (DatabaseMigrationCommand.IsRequested(args))
{
    await DatabaseMigrationCommand.ExecuteAsync(app.Services);
    return;
}

if (DisposableTestProvisioningCommand.IsMigrationRequested(args))
{
    await DisposableTestProvisioningCommand.MigrateAsync(app.Services);
    return;
}

if (DisposableTestProvisioningCommand.IsRequested(args))
{
    await DisposableTestProvisioningCommand.ExecuteAsync(app.Services);
    return;
}

if (BootstrapCommand.IsRequested(args))
{
    var request = BootstrapCommand.ReadRequest(args);
    var pharmacyName = BootstrapCommand.ReadPharmacyName(args);
    await using var bootstrapScope = app.Services.CreateAsyncScope();
    var bootstrap = bootstrapScope.ServiceProvider.GetRequiredService<IBootstrapService>();
    var result = await bootstrap.BootstrapAsync(request);
    await FirstInstallProvisioningCommand.ExecuteAsync(app.Services, result.UserId, request.DisplayName, pharmacyName);
    Console.WriteLine($"Bootstrap completed for {result.Username}. The initial credential must be changed at first login.");
    return;
}

if (LocalLegacyBusinessImportCommand.IsRequested(args))
{
    var result = await LocalLegacyBusinessImportCommand.ExecuteAsync(app.Services, app.Configuration, app.Environment, args);
    Console.WriteLine($"Legacy refresh/import completed: run={result.RunId}; sourceRows={result.SourceRows}; financialRows={result.FinancialRows}; importedFinancialVersions={result.FinancialVersions}; unchangedFinancialRows={result.UnchangedFinancialRows}; relationships={result.Relationships}; matched={result.MatchedRelationships}; unmatched={result.UnmatchedRelationships}; reusedFinancialIds={result.ReusedFinancialIds}; amountComparisons={System.Text.Json.JsonSerializer.Serialize(result.AmountComparisons)}; pendingReview={result.PendingReview}; customersActivatedFromRegisteredSales={result.CustomersActivatedFromSalesEvidence}; activeLegacyCustomers={result.ActiveLegacyCustomers}; activeLegacySuppliers={result.ActiveLegacySuppliers}; activeProductSupplierLinks={result.ActiveProductSupplierLinks}; financialAccounts={result.FinancialAccounts}; primaryCashDrawer={result.PrimaryCashDrawerId}; primaryCashDrawerCreated={result.PrimaryCashDrawerCreated}; drawerMovementBalance={result.PrimaryDrawerMovementBalance}; accountMovements={result.AccountMovements}; receivables={result.CustomerReceivables}; openingStockMovements={result.OpeningStockMovementRows}; stockIdentities={result.StockIdentities}; stockBalances={result.StockBalances}; openingBaselines={result.OpeningStockBaselines}; elapsedMs={result.ElapsedMilliseconds}");
    return;
}

if (LocalUnifiedLegacyRefreshCommand.IsRequested(args))
{
    var result = await LocalUnifiedLegacyRefreshCommand.ExecuteAsync(app.Services, app.Configuration, app.Environment, args);
    Console.WriteLine($"Unified local legacy refresh: status={result.Status}; stage={result.CurrentStage}; failure={result.FailureCode ?? "none"}; attempts={result.Attempts}; sourceBackupAt={result.SourceBackupStartedAtUtc:O}; products={result.ProductRows}; inventory={result.InventoryRows}; customers={result.CustomerRows}; suppliers={result.SupplierRows}; productSuppliers={result.ProductSupplierRows}; financialEvidence={result.FinancialEvidenceRows}; elapsedMs={result.ElapsedMilliseconds}");
    return;
}

// Development databases are upgraded automatically so a plain `dotnet run`
// can serve the current API model after pulling schema changes. Production
// keeps the explicit installer/update migration path.
if (app.Environment.IsDevelopment())
{
    await DatabaseMigrationCommand.ExecuteAsync(app.Services);
}

app.UseCommonMiddleware();
// Release packages place the Vite production build under wwwroot so the UI and API
// share one loopback origin. Development uses Vite on its own origin and has no wwwroot.
if (!app.Environment.IsDevelopment())
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}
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
app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.Equals("/health", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    var indexPath = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html");
    if (!File.Exists(indexPath))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.SendFileAsync(indexPath);
});

app.Run();

public partial class Program;
