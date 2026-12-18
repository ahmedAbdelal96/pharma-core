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
    [Fact]
    public async Task Grouped_report_endpoints_run_through_authenticated_http_with_read_only_dev_database()
    {
        var configured = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_HTTP_READONLY_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(configured));
        var connection = new NpgsqlConnectionStringBuilder(configured);
        Assert.Equal("pharmacore_dev", connection.Database);
        Assert.Contains("default_transaction_read_only=on", connection.Options, StringComparison.OrdinalIgnoreCase);

        await using var factory = new ReadOnlyReportsFactory(connection.ConnectionString);
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { HandleCookies = true });
        client.DefaultRequestHeaders.Add("X-Reporting-Test-Role", "owner");
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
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
            for (var index = 0; index < samples.Length; index++)
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                using var response = await client.GetAsync(endpoint);
                timer.Stop();
                Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
                using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                Assert.True(document.RootElement.TryGetProperty("items", out _));
                samples[index] = timer.Elapsed.TotalMilliseconds;
            }
            var ordered = samples.Skip(1).Order().ToArray();
            double Percentile(double p) => ordered[(int)Math.Ceiling(p * ordered.Length) - 1];
            Console.WriteLine($"HTTP_TIMING endpoint={endpoint.Split('?')[0]} samples={samples.Length} coldFirstMs={samples[0]:F1} warmSamples={ordered.Length} warmP50Ms={Percentile(.50):F1} warmP95Ms={Percentile(.95):F1} warmMaxMs={ordered[^1]:F1} environment=read-only-pharmacore_dev-http-testserver");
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
            Assert.Equal(System.Text.Json.JsonValueKind.Null, discount.ValueKind);
        }
        var concurrentTimer = System.Diagnostics.Stopwatch.StartNew();
        var concurrent = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            using var response = await client.GetAsync(endpoints[1]);
            timer.Stop();
            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            return timer.Elapsed.TotalMilliseconds;
        }));
        concurrentTimer.Stop();
        var concurrentSorted = concurrent.Order().ToArray();
        Console.WriteLine($"HTTP_TIMING endpoint=stock-availability-groups concurrency=8 totalMs={concurrentTimer.Elapsed.TotalMilliseconds:F1} perRequestP50Ms={concurrentSorted[3]:F1} perRequestP95Ms={concurrentSorted[^1]:F1} maxMs={concurrentSorted[^1]:F1}");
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
        client.DefaultRequestHeaders.Remove("X-Reporting-Test-Role");
        client.DefaultRequestHeaders.Add("X-Reporting-Test-Role", "restricted");
        var hiddenCustomerGroups = await client.GetAsync("/api/reports/sales-analysis/groups?from=2026-11-18&to=2026-12-17&dimension=Customer&page=1&pageSize=25");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, hiddenCustomerGroups.StatusCode);
        var hiddenCostingSummary = await client.GetAsync("/api/reports/costing-summary?from=2026-11-18&to=2026-12-17");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, hiddenCostingSummary.StatusCode);
        var hiddenProfitability = await client.GetAsync(endpoints[3]);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, hiddenProfitability.StatusCode);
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
        if (role == "owner") permissionCodes = [.. permissionCodes, "reports.migration.view", "customers.view", "employees.list.view", "reports.financial.view", "reports.cost.view", "cash.summary.view"];
        var claims = permissionCodes.Select(code => new Claim("permission", code)).Append(new Claim(ClaimTypes.NameIdentifier, Guid.Empty.ToString("D")));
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
