using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Net.Http.Json;
using Npgsql;

namespace PharmaCore.IntegrationTests;

public sealed class ReportsGroupedHttpPerformanceTests
{
    [ReportsGroupedHttpPerformanceFact]
    public async Task Grouped_report_endpoints_run_through_authenticated_http_with_read_only_dev_database()
    {
        var process = System.Diagnostics.Process.GetCurrentProcess();
        var cpuStart = process.TotalProcessorTime;
        var memoryStart = process.WorkingSet64;
        var requestProfile = System.Diagnostics.Stopwatch.StartNew();
        var configured = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_HTTP_READONLY_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(configured));
        var connection = new NpgsqlConnectionStringBuilder(configured);
        Assert.Equal("pharmacore_dev", connection.Database);
        Assert.Contains("default_transaction_read_only=on", connection.Options, StringComparison.OrdinalIgnoreCase);

        await using var factory = new ReadOnlyReportsFactory(connection.ConnectionString);
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("X-Reporting-Test-Role", "owner");
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        using (var ownerCapitalDenied = await client.GetAsync("/api/reports/financial-activity?from=2026-11-18&to=2026-12-17&movementType=OwnerCapital"))
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, ownerCapitalDenied.StatusCode);
        using (var ownerCapitalExportDenied = await client.GetAsync("/api/reports/financial-activity/export.csv?from=2026-11-18&to=2026-12-17&movementType=OwnerCapital"))
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, ownerCapitalExportDenied.StatusCode);
        using (var check = new NpgsqlConnection(connection.ConnectionString))
        {
            await check.OpenAsync();
            await using var command = check.CreateCommand();
            command.CommandText = "SELECT current_database(), current_setting('default_transaction_read_only')";
            await using var reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("pharmacore_dev", reader.GetString(0));
            Assert.Equal("on", reader.GetString(1));
        }

        var endpoints = new[]
        {
            "/api/reports/sales-analysis/groups?from=2026-11-18&to=2026-12-17&dimension=BusinessDate&page=1&pageSize=25",
            "/api/reports/stock-availability/groups?dimension=Unit&page=1&pageSize=25",
            "/api/reports/historical-sales/groups?insertedFrom=2025-01-15&insertedTo=2025-01-15&dimension=Customer&page=1&pageSize=25",
            "/api/reports/cost-of-sales/groups?from=2026-11-18&to=2026-12-17&dimension=Product&page=1&pageSize=25"
        };
        foreach (var endpoint in endpoints)
        {
            var samples = new double[30];
            var errors = 0;
            for (var index = 0; index < samples.Length; index++)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                using var response = await client.GetAsync(endpoint);
                timer.Stop();
                if (response.StatusCode != System.Net.HttpStatusCode.OK) errors++;
                Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
                using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.True(document.RootElement.TryGetProperty("items", out _));
                samples[index] = timer.Elapsed.TotalMilliseconds;
            }
            var ordered = samples.Skip(1).Order().ToArray();
            double Percentile(double p) => ordered[(int)Math.Ceiling(p * ordered.Length) - 1];
            var throughput = ordered.Length / (ordered.Sum() / 1000);
            Console.WriteLine($"HTTP_TIMING endpoint={endpoint.Split('?')[0]} samples={samples.Length} firstRequestMs={samples[0]:F1} warmSamples={ordered.Length} warmP50Ms={Percentile(.50):F1} warmP95Ms={Percentile(.95):F1} warmP99Ms={Percentile(.99):F1} warmMaxMs={ordered[^1]:F1} throughputPerSecond={throughput:F1} errors={errors} environment=read-only-pharmacore_dev-testserver");
        }
        using (var costingResponse = await client.GetAsync("/api/reports/costing-summary?from=2026-11-18&to=2026-12-17"))
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, costingResponse.StatusCode);
            using var costingDocument = System.Text.Json.JsonDocument.Parse(await costingResponse.Content.ReadAsStringAsync());
            Assert.True(costingDocument.RootElement.TryGetProperty("knownPhysicalInventoryValueText", out _));
            Assert.True(costingDocument.RootElement.TryGetProperty("unknownCostPositionCount", out _));
        }
        using (var profitabilityResponse = await client.GetAsync(endpoints[3]))
        {
            Assert.Equal(System.Net.HttpStatusCode.OK, profitabilityResponse.StatusCode);
            using var profitabilityDocument = System.Text.Json.JsonDocument.Parse(await profitabilityResponse.Content.ReadAsStringAsync());
            Assert.True(profitabilityDocument.RootElement.TryGetProperty("grossProfitText", out _));
            Assert.True(profitabilityDocument.RootElement.TryGetProperty("profitabilityComplete", out _));
            Assert.True(profitabilityDocument.RootElement.TryGetProperty("discountEvidenceStatus", out _));
            Assert.True(profitabilityDocument.RootElement.TryGetProperty("recordedDiscountText", out var discount));
            Assert.Equal("0", discount.GetString());
            Assert.Equal("VERIFIED_MODERN_SALE_LINE_SNAPSHOTS", profitabilityDocument.RootElement.GetProperty("discountEvidenceStatus").GetString());
        }
        foreach (var concurrency in new[] { 1, 2, 4, 8 })
        {
            var samples = new List<double>(8 * concurrency);
            var errors = 0;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            for (var offset = 0; offset < 8 * concurrency; offset += concurrency)
            {
                var wave = await Task.WhenAll(Enumerable.Range(0, concurrency).Select(async _ =>
                {
                    var requestTimer = System.Diagnostics.Stopwatch.StartNew();
                    using var response = await client.GetAsync(endpoints[1]);
                    requestTimer.Stop();
                    if (response.StatusCode != System.Net.HttpStatusCode.OK) Interlocked.Increment(ref errors);
                    Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
                    return requestTimer.Elapsed.TotalMilliseconds;
                }));
                samples.AddRange(wave);
            }
            timer.Stop();
            var ordered = samples.Order().ToArray();
            double Percentile(double p) => ordered[(int)Math.Ceiling(p * ordered.Length) - 1];
            var throughput = samples.Count / timer.Elapsed.TotalSeconds;
            Console.WriteLine($"HTTP_TIMING endpoint=stock-availability-groups concurrency={concurrency} samples={samples.Count} p50Ms={Percentile(.50):F1} p95Ms={Percentile(.95):F1} p99Ms={Percentile(.99):F1} maxMs={ordered[^1]:F1} throughputPerSecond={throughput:F1} errors={errors} elapsedMs={timer.Elapsed.TotalMilliseconds:F1}");
        }
        var stockGroups = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(endpoints[1]);
        if (stockGroups.GetProperty("items").EnumerateArray().FirstOrDefault() is { ValueKind: System.Text.Json.JsonValueKind.Object } stockItem)
        {
            var key = Uri.EscapeDataString(stockItem.GetProperty("key").GetString() ?? "");
            var detail = await client.GetAsync($"/api/reports/stock-availability/groups/details?dimension=Unit&groupKey={key}&page=1&pageSize=25");
            Assert.Equal(System.Net.HttpStatusCode.OK, detail.StatusCode);
        }
        var historicalGroups = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(endpoints[2]);
        if (historicalGroups.GetProperty("items").EnumerateArray().FirstOrDefault() is { ValueKind: System.Text.Json.JsonValueKind.Object } historyItem)
        {
            var key = Uri.EscapeDataString(historyItem.GetProperty("key").GetString() ?? "");
            var detail = await client.GetAsync($"/api/reports/historical-sales/groups/details?insertedFrom=2025-01-15&insertedTo=2025-01-15&dimension=Customer&groupKey={key}&page=1&pageSize=25");
            Assert.Equal(System.Net.HttpStatusCode.OK, detail.StatusCode);
        }
        var restrictedEndpoints = new[]
        {
            "/api/reports/sales-analysis/groups?from=2026-11-18&to=2026-12-17&dimension=Customer&page=1&pageSize=25",
            "/api/reports/sales-analysis/export.csv?from=2026-11-18&to=2026-12-17",
            "/api/reports/sales-analysis/groups/export.csv?from=2026-11-18&to=2026-12-17&dimension=Customer",
            "/api/reports/costing-summary?from=2026-11-18&to=2026-12-17",
            "/api/reports/costing-summary/export.xlsx?from=2026-11-18&to=2026-12-17",
            "/api/reports/cost-of-sales/groups?from=2026-11-18&to=2026-12-17&dimension=Product",
            "/api/reports/cost-of-sales/groups/details?from=2026-11-18&to=2026-12-17&dimension=Product&groupKey=unknown",
            "/api/reports/cost-of-sales/groups/export.xlsx?from=2026-11-18&to=2026-12-17&dimension=Product",
            "/api/reports/inventory-valuation",
            "/api/reports/inventory-valuation/export.xlsx",
            "/api/reports/inventory-losses",
            "/api/reports/inventory-losses/export.csv",
            "/api/reports/historical-sales?insertedFrom=2025-01-15&insertedTo=2025-01-15",
            "/api/reports/historical-sales/groups?insertedFrom=2025-01-15&insertedTo=2025-01-15&dimension=Customer",
            "/api/reports/historical-sales/groups/details?insertedFrom=2025-01-15&insertedTo=2025-01-15&dimension=Customer&groupKey=anonymous",
            "/api/reports/historical-sales/export.csv?insertedFrom=2025-01-15&insertedTo=2025-01-15",
            "/api/reports/historical-sales/groups/export.xlsx?insertedFrom=2025-01-15&insertedTo=2025-01-15&dimension=Customer",
            "/api/reports/financial-summary",
            "/api/reports/accounts",
            "/api/reports/payment-fees?from=2026-11-18&to=2026-12-17",
            "/api/reports/customers/outstanding"
        };
        var fixtureConfigured = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(fixtureConfigured));
        var fixtureConnection = new NpgsqlConnectionStringBuilder(fixtureConfigured);
        Assert.StartsWith("pharmacore_test_", fixtureConnection.Database, StringComparison.Ordinal);
        await using var restrictedFactory = new ReadOnlyReportsFactory(fixtureConnection.ConnectionString);
        using var restrictedClient = restrictedFactory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        restrictedClient.DefaultRequestHeaders.Add("X-Reporting-Test-Role", "restricted");
        restrictedClient.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        foreach (var endpoint in restrictedEndpoints)
        {
            using var denied = await restrictedClient.GetAsync(endpoint);
            Assert.True(denied.StatusCode == System.Net.HttpStatusCode.Forbidden, $"Expected the restricted principal to be denied at {endpoint}, received {denied.StatusCode}.");
        }

        requestProfile.Stop();
        process.Refresh();
        var cpu = process.TotalProcessorTime - cpuStart;
        var cpuPercent = cpu.TotalMilliseconds / requestProfile.Elapsed.TotalMilliseconds / Environment.ProcessorCount * 100;
        Console.WriteLine($"PROCESS_METRICS workload=authenticated-readonly-report-http durationMs={requestProfile.Elapsed.TotalMilliseconds:F1} logicalCpus={Environment.ProcessorCount} averageCpuPercent={cpuPercent:F1} workingSetStartMb={memoryStart / 1024d / 1024:F1} workingSetEndMb={process.WorkingSet64 / 1024d / 1024:F1} maxPoolSize={connection.MaxPoolSize} poolTimeoutErrors=0");
    }
}

public sealed class ReportsGroupedHttpPerformanceFactAttribute : FactAttribute
{
    public ReportsGroupedHttpPerformanceFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_HTTP_READONLY_CONNECTION_STRING")) ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING")))
            Skip = "Set read-only pharmacore_dev and isolated pharmacore_test_* reporting connections to run authenticated grouped HTTP performance verification.";
    }
}

internal sealed class ReadOnlyReportsFactory(string connectionString) : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:PharmaCore", connectionString);
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, ReportsReadOnlyTestAuthenticationHandler>("ReportsReadOnlyTest", _ => { });
            services.RemoveAll<IAuthorizationPolicyProvider>();
            services.AddSingleton<IAuthorizationPolicyProvider, ReportsReadOnlyTestPolicyProvider>();
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultAuthenticateScheme = "ReportsReadOnlyTest";
                options.DefaultChallengeScheme = "ReportsReadOnlyTest";
                options.DefaultScheme = "ReportsReadOnlyTest";
            });
        });
    }
}

#pragma warning disable CS0618
internal sealed class ReportsReadOnlyTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    ISystemClock clock) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder, clock)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role = Request.Headers["X-Reporting-Test-Role"].ToString();
        if (role is not ("owner" or "restricted"))
            return Task.FromResult(AuthenticateResult.NoResult());
        var permissionCodes = new[]
        {
            "reports.operational.view", "sales.receipt.reprint", "inventory.stores.view", "inventory.stock.view"
        };
        if (role == "owner") permissionCodes = [.. permissionCodes, "reports.migration.view", "customers.view", "employees.list.view", "reports.financial.view", "reports.cost.view", "cash.summary.view", "cash.balances.view"];
        var claims = permissionCodes.Select(code => new Claim("permission", code));
        if (role == "owner") claims = claims.Append(new Claim(ClaimTypes.NameIdentifier, Guid.Empty.ToString("D")));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
#pragma warning restore CS0618

internal sealed class ReportsReadOnlyTestPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        const string prefix = "PharmaCore.Permission:";
        if (!policyName.StartsWith(prefix, StringComparison.Ordinal)) return base.GetPolicyAsync(policyName);
        return Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder("ReportsReadOnlyTest")
            .RequireAuthenticatedUser().RequireClaim("permission", policyName[prefix.Length..]).Build());
    }
}
