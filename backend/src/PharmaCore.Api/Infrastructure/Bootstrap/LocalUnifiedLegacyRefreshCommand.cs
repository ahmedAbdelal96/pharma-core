using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Npgsql;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.LegacyImport.DTOs;
using PharmaCore.Api.Modules.LegacyImport.Interfaces;

namespace PharmaCore.Api.Infrastructure.Bootstrap;

public sealed record LocalUnifiedRefreshCommandResult(string Status, string CurrentStage, string? FailureCode,
    int Attempts, DateTimeOffset? SourceBackupStartedAtUtc, int ProductRows, int InventoryRows, int CustomerRows,
    int SupplierRows, int ProductSupplierRows, int FinancialEvidenceRows, long ElapsedMilliseconds);

/// <summary>Executes the same durable unified workflow as the owner screen using the verified local OWNER identity.</summary>
public static class LocalUnifiedLegacyRefreshCommand
{
    public static bool IsRequested(string[] args) => args.Any(value => string.Equals(value, "--run-local-unified-legacy-refresh", StringComparison.OrdinalIgnoreCase));

    public static async Task<LocalUnifiedRefreshCommandResult> ExecuteAsync(IServiceProvider services, IConfiguration configuration,
        IHostEnvironment environment, string[] args, CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment()) throw new InvalidOperationException("The unified local refresh command is available only in Development.");
        var raw = configuration.GetConnectionString("PharmaCore") ?? configuration["ConnectionStrings:PharmaCore"];
        if (string.IsNullOrWhiteSpace(raw)) throw new InvalidOperationException("PharmaCore PostgreSQL connection is not configured.");
        var connection = new NpgsqlConnectionStringBuilder(raw);
        if (!string.Equals(connection.Database, "pharmacore_dev", StringComparison.Ordinal)
            || connection.Host is not ("localhost" or "127.0.0.1" or "::1"))
            throw new InvalidOperationException("Refusing refresh: the configured target is not local pharmacore_dev.");
        if (!string.Equals(configuration["LegacyImport:Mode"], "PreCutover", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Refusing refresh: LegacyImport:Mode must explicitly be PreCutover for this local run.");

        var backupFileName = ReadArgument(args, "--backup-file");
        if (string.IsNullOrWhiteSpace(backupFileName) || !string.Equals(Path.GetFileName(backupFileName), backupFileName, StringComparison.Ordinal)
            || !backupFileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Pass --backup-file with a configured backup filename; filesystem paths are not accepted.");
        var mappingVersion = ReadArgument(args, "--mapping-version");
        var stopwatch = Stopwatch.StartNew();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        var owner = await db.UserAccounts.AsNoTracking().Where(user => user.NormalizedUsername == "OWNER" && user.Status == AccountStatus.Active)
            .Select(user => new { user.Id, user.Username, user.DisplayName }).SingleAsync(cancellationToken);
        var ownsRole = await (from assignment in db.UserRoles.AsNoTracking()
            join role in db.Roles.AsNoTracking() on assignment.RoleId equals role.Id
            where assignment.UserAccountId == owner.Id && role.Code == "OWNER" && role.IsActive
            select role.Id).AnyAsync(cancellationToken);
        if (!ownsRole) throw new InvalidOperationException("The existing owner account has no active OWNER role; refusing refresh.");
        var permissions = await scope.ServiceProvider.GetRequiredService<IPermissionService>()
            .ResolveEffectivePermissionsAsync(owner.Id, cancellationToken: cancellationToken);
        if (!permissions.Contains("legacy.import.initiate") || !permissions.Contains("legacy.staging.view"))
            throw new InvalidOperationException("The existing owner lacks required LegacyImport permissions; refusing refresh.");
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, owner.Id.ToString()), new(ClaimTypes.Name, owner.Username), new("display_name", owner.DisplayName)
        };
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "LocalOwnerMaintenance"))
        };
        var result = await scope.ServiceProvider.GetRequiredService<IUnifiedLegacyRefreshService>()
            .StartAsync(new StartUnifiedLegacyRefreshRequest(backupFileName, mappingVersion), cancellationToken);
        stopwatch.Stop();
        return new(result.Status, result.CurrentStage, result.FailureCode, result.AttemptCount, result.SourceBackupStartedAtUtc,
            result.ProductRows, result.InventoryRows, result.CustomerRows, result.SupplierRows, result.ProductSupplierRows,
            result.FinancialEvidenceRows, stopwatch.ElapsedMilliseconds);
    }

    private static string? ReadArgument(string[] args, string name)
    {
        var index = Array.FindIndex(args, value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
