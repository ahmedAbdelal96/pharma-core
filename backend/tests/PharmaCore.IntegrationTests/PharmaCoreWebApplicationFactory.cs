using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PharmaCore.IntegrationTests;

public sealed class PharmaCoreWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")
            ?? throw new InvalidOperationException("PHARMACORE_TEST_CONNECTION_STRING is required for integration tests.");

        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:PharmaCore", connectionString);
        builder.UseSetting("Frontend:Origin", "http://localhost:5173");
    }
}
