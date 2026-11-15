using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Platform.DTOs;
using PharmaCore.Api.Modules.Platform.Entities;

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
        Assert.Equal("Development", payload.Environment);
    }

    [Fact]
    public async Task Platform_status_rejects_anonymous_access_outside_development()
    {
        await using var factory = new PharmaCoreWebApplicationFactory("Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/platform/status");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Platform_status_reports_host_environment_not_persisted_environment()
    {
        await using var factory = new PharmaCoreWebApplicationFactory();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await dbContext.Database.MigrateAsync();
            var installation = await dbContext.PlatformInstallations.SingleAsync();
            installation.EnvironmentName = "PersistedEnvironmentValue";
            await dbContext.SaveChangesAsync();
        }

        try
        {
            using var client = factory.CreateClient();
            var response = await client.GetAsync("/api/platform/status");
            var payload = await response.Content.ReadFromJsonAsync<PlatformStatusResponse>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotNull(payload);
            Assert.Equal("Development", payload.Environment);
        }
        finally
        {
            await RestoreInstallationMetadataAsync(factory);
        }
    }

    [Fact]
    public async Task Platform_status_returns_safe_problem_details_when_metadata_is_missing()
    {
        await using var factory = new PharmaCoreWebApplicationFactory();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
            await dbContext.Database.MigrateAsync();
            await dbContext.PlatformInstallations.ExecuteDeleteAsync();
        }

        try
        {
            using var client = factory.CreateClient();
            using var response = await client.GetAsync("/api/platform/status");
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains("traceId", body, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("temporarily unavailable", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("platform_installations", body, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await RestoreInstallationMetadataAsync(factory);
        }
    }

    private static async Task RestoreInstallationMetadataAsync(PharmaCoreWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PharmaCoreDbContext>();
        await dbContext.PlatformInstallations.ExecuteDeleteAsync();
        dbContext.PlatformInstallations.Add(new PlatformInstallation
        {
            Id = Guid.Parse("7bc503d5-85c7-4f3f-b7a4-2d8159b37e4d"),
            ProductName = "PharmaCore",
            EnvironmentName = "Development",
            CreatedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        });
        await dbContext.SaveChangesAsync();
    }
}
