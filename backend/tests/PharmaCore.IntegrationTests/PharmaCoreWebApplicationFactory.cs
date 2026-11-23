using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PharmaCore.IntegrationTests;

public class PharmaCoreWebApplicationFactory(string environment = "Development") : WebApplicationFactory<Program>
{
    public const string TestSigningKey = "integration-test-signing-key-32-characters";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")
            ?? throw new InvalidOperationException("PHARMACORE_TEST_CONNECTION_STRING is required for integration tests.");
        connectionString = connectionString.TrimEnd(';') + ";Application Name=PharmaCoreIntegrationTests";

        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:PharmaCore", connectionString);
        builder.UseSetting("Frontend:Origin", "http://localhost:5173");

        if (!string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase))
        {
            builder.UseSetting("Authentication:Jwt:SigningKey", TestSigningKey);
        }
    }
}
