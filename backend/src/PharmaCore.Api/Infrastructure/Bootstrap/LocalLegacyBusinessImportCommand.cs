using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Npgsql;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.CashFinancial.Interfaces;
using PharmaCore.Api.Modules.Customers.DTOs;
using PharmaCore.Api.Modules.Customers.Interfaces;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;

namespace PharmaCore.Api.Infrastructure.Bootstrap;

public sealed record LocalLegacyBusinessImportResult(Guid RunId, int SourceRows, int FinancialRows, int FinancialVersions,
    int UnchangedFinancialRows, int Relationships, int MatchedRelationships, int UnmatchedRelationships, int PendingReview,
    int CustomersActivatedFromSalesEvidence, int ActiveLegacyCustomers, int ActiveLegacySuppliers, int ActiveProductSupplierLinks,
    int FinancialAccounts, decimal PrimaryDrawerMovementBalance, int AccountMovements, int CustomerReceivables,
    int OpeningStockMovementRows, int StockIdentities, int StockBalances, int OpeningStockBaselines,
    int ReusedFinancialIds, IReadOnlyDictionary<string, int> AmountComparisons,
    Guid? PrimaryCashDrawerId, bool PrimaryCashDrawerCreated, long ElapsedMilliseconds);

/// <summary>Refreshes and imports staged local legacy business evidence with the effective permissions of the existing OWNER.</summary>
public static class LocalLegacyBusinessImportCommand
{
    public static bool IsRequested(string[] args) => args.Any(value => string.Equals(value, "--run-local-legacy-business-import", StringComparison.OrdinalIgnoreCase));

    public static async Task<LocalLegacyBusinessImportResult> ExecuteAsync(IServiceProvider services, IConfiguration configuration,
        IHostEnvironment environment, string[] args, CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment()) throw new InvalidOperationException("The local legacy import command is available only in Development.");
        var raw = configuration.GetConnectionString("PharmaCore") ?? configuration["ConnectionStrings:PharmaCore"];
        if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("PharmaCore PostgreSQL connection is not configured.");
        var connection = new NpgsqlConnectionStringBuilder(raw);
        if (!string.Equals(connection.Database, "pharmacore_dev", StringComparison.Ordinal)
            || connection.Host is not ("localhost" or "127.0.0.1" or "::1"))
            throw new InvalidOperationException("Refusing import: the configured target is not local pharmacore_dev.");

        var backupFileName = ReadArgument(args, "--backup-file") ?? throw new InvalidOperationException("Pass --backup-file with a configured backup filename.");
        if (!string.Equals(Path.GetFileName(backupFileName), backupFileName, StringComparison.Ordinal) || !backupFileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only a .bak filename from the configured LegacyImport folder is accepted; paths are not allowed.");
        var mappingVersion = ReadArgument(args, "--mapping-version") ?? "legacy-financial-v1";
        var stopwatch = Stopwatch.StartNew();

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var owner = await db.UserAccounts.AsNoTracking().Where(user => user.NormalizedUsername == "OWNER" && user.Status == Modules.Identity.Entities.AccountStatus.Active)
            .Select(user => new { user.Id, user.Username, user.DisplayName }).SingleAsync(cancellationToken);
        var ownsRole = await (from assignment in db.UserRoles.AsNoTracking()
            join role in db.Roles.AsNoTracking() on assignment.RoleId equals role.Id
            where assignment.UserAccountId == owner.Id && role.Code == "OWNER" && role.IsActive
            select role.Id).AnyAsync(cancellationToken);
        if (!ownsRole) throw new InvalidOperationException("The existing owner account has no active OWNER role; refusing import.");

        var permissionService = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var permissions = await permissionService.ResolveEffectivePermissionsAsync(owner.Id, cancellationToken: cancellationToken);
        if (!permissions.Contains("legacy.import.initiate") || !permissions.Contains("legacy.staging.view"))
            throw new InvalidOperationException("The owner lacks the required LegacyImport permissions; refusing import.");
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, owner.Id.ToString()), new(ClaimTypes.Name, owner.Username), new("display_name", owner.DisplayName)
        };
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "LocalOwnerMaintenance")) };

        var importer = scope.ServiceProvider.GetRequiredService<ILegacyImportService>();
        var run = await importer.RefreshAsync(new RefreshLegacyBackupRequest(backupFileName, mappingVersion), cancellationToken);
        if (!run.IsCurrentBaseline) throw new InvalidOperationException("The refreshed backup is not the current source baseline; business import was not applied.");
        var business = await scope.ServiceProvider.GetRequiredService<ILegacyBusinessImportService>().ImportAsync(run.Id, cancellationToken);
        var financial = business.Financial;
        var evidencedCustomerIds = await db.LegacySalesEvidence.AsNoTracking()
            .Where(document => document.SourceLineageId == "legacy-pharmacy-sqlserver" && document.CustomerAttribution == "RegisteredCustomer" && document.CustomerId.HasValue)
            .Select(document => document.CustomerId!.Value).Distinct().ToListAsync(cancellationToken);
        var customersToActivate = await db.Customers.Where(customer => evidencedCustomerIds.Contains(customer.Id)
                && customer.LegacySourceSystem == "legacy-pharmacy-sqlserver" && customer.LegacySourceTable == "Customer"
                && customer.LegacyDeletedRaw == "0" && !customer.IsActive && customer.LegacyLifecycleReviewRequired)
            .ToListAsync(cancellationToken);
        var customerService = scope.ServiceProvider.GetRequiredService<ICustomersService>();
        var activatedCustomerCount = 0;
        foreach (var customer in customersToActivate.OrderBy(customer => customer.LegacySourceId, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(customer.NameAr)) continue;
            var token = db.Entry(customer).Property<uint>("xmin").CurrentValue;
            await customerService.UpdateAsync(customer.Id, new UpdateCustomerRequest
            {
                NameAr = customer.NameAr, Phone = customer.Phone, IsActive = true, CreditEligible = false,
                CreditLimitText = null, ConcurrencyToken = token
            }, cancellationToken);
            activatedCustomerCount++;
        }
        var primaryStoreId = await db.StoreLocations.AsNoTracking().Where(store => store.LegacySourceSystem == "legacy-pharmacy-sqlserver"
                && store.LegacySourceTable == "Stores" && store.LegacySourceId == "1" && store.IsPrimary && store.Lifecycle == StoreLocationLifecycle.Active)
            .Select(store => (Guid?)store.Id).SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Verified primary legacy store ID 1 is not mapped to an active primary PharmaCore store.");
        var drawer = await db.FinancialAccounts.AsNoTracking().Where(account => account.StoreLocationId == primaryStoreId && account.Type == FinancialAccountType.CashDrawer)
            .OrderByDescending(account => account.IsDefault).ThenBy(account => account.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);
        var drawerCreated = false;
        if (drawer is null)
        {
            await scope.ServiceProvider.GetRequiredService<ICashFinancialService>().CreateAccountAsync(new CreateFinancialAccountRequest
            {
                StoreLocationId = primaryStoreId, Type = FinancialAccountType.CashDrawer, Name = "درج نقطة البيع الرئيسي", IsDefault = true
            }, cancellationToken);
            drawer = await db.FinancialAccounts.SingleAsync(account => account.StoreLocationId == primaryStoreId && account.Type == FinancialAccountType.CashDrawer && account.IsDefault, cancellationToken);
            drawerCreated = true;
        }
        var activeLegacyCustomers = await db.Customers.CountAsync(customer => customer.LegacySourceSystem == "legacy-pharmacy-sqlserver" && customer.IsActive, cancellationToken);
        var activeLegacySuppliers = await db.Suppliers.CountAsync(supplier => supplier.LegacySourceSystem == "legacy-pharmacy-sqlserver" && supplier.Lifecycle == Modules.SuppliersPurchases.Entities.SupplierLifecycle.Active, cancellationToken);
        var activeProductSupplierLinks = await db.SupplierProductAssociations.CountAsync(association => association.Supplier.LegacySourceSystem == "legacy-pharmacy-sqlserver" && association.IsActive, cancellationToken);
        var accountMovementCount = await db.AccountMovements.CountAsync(cancellationToken);
        var receivableCount = await db.CustomerReceivables.CountAsync(cancellationToken);
        var openingStockMovementRows = await db.StockMovements.CountAsync(movement => movement.MovementType == StockMovementType.Opening, cancellationToken);
        var stockIdentities = await db.StockIdentities.CountAsync(cancellationToken);
        var stockBalances = await db.StockBalances.CountAsync(cancellationToken);
        var openingStockBaselines = await db.OpeningStockBaselines.CountAsync(cancellationToken);
        var drawerMovementBalance = await db.AccountMovements.Where(movement => movement.AccountId == drawer.Id)
            .SumAsync(movement => movement.Amount, cancellationToken);
        var reusedFinancialIds = await db.LegacyFinancialEvidenceLinks.AsNoTracking()
            .Where(link => link.RelationshipKind == "DocumentReference" || link.RelationshipKind == "PartyHistoryReference" || link.RelationshipKind == "SalesLineReference")
            .GroupBy(link => link.FinancialEvidenceId)
            .CountAsync(group => group.Select(link => link.RelationshipKind + ":" + link.RelatedSourceTable).Distinct().Count() > 1, cancellationToken);
        stopwatch.Stop();
        return new(run.Id, run.ProductRowCount + run.InventoryRowCount + run.CustomerRowCount + run.SupplierRowCount + run.CompanyRowCount
                + run.ProductSupplierRowCount + run.FinancialEvidenceRowCount,
            financial.FinancialTransactions + financial.PartyHistoryRows + financial.AccountDefinitions + financial.CashLocationDefinitions + financial.BankDefinitions + financial.AdjustmentReasons,
            financial.CreatedRows, financial.UnchangedRows, financial.RelationshipOccurrences, financial.MatchedRelationships,
            financial.UnmatchedRelationships, financial.RowsAwaitingReview, activatedCustomerCount, activeLegacyCustomers, activeLegacySuppliers,
            activeProductSupplierLinks, await db.FinancialAccounts.CountAsync(cancellationToken), drawerMovementBalance, accountMovementCount,
            receivableCount, openingStockMovementRows, stockIdentities, stockBalances, openingStockBaselines, reusedFinancialIds,
            financial.AmountComparisonCounts, drawer.Id, drawerCreated, stopwatch.ElapsedMilliseconds);
    }

    private static string? ReadArgument(string[] args, string name)
    {
        var index = Array.FindIndex(args, value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
