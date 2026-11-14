using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Platform.DTOs;

namespace PharmaCore.IntegrationTests;

public sealed class PlatformStatusTests
{
    [Fact]
    public async Task Platform_status_reports_the_real_postgresql_connection()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")))
        {
            throw Xunit.Sdk.SkipException.ForSkip("Set PHARMACORE_TEST_CONNECTION_STRING to run the PostgreSQL integration test.");
        }

        await using var factory = new PharmaCoreWebApplicationFactory();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await dbContext.Database.MigrateAsync();
        }

        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/platform/status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PlatformStatusResponse>();
        Assert.NotNull(payload);
        Assert.Equal("PharmaCore", payload.ProductName);
        Assert.Equal("PostgreSQL", payload.DatabaseProvider);
        Assert.True(payload.DatabaseConnected);
    }
}
