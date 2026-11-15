using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using __RootNamespace__.Common.Audit;
using __RootNamespace__.Common.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace __RootNamespace__.Tests.TestSupport;

/// <summary>Collects audit entries in memory so tests can assert on them.</summary>
public sealed class MemoryAuditWriter : IAuditWriter
{
    public ConcurrentQueue<AuditEntry> Entries { get; } = new();

    public Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        Entries.Enqueue(entry);
        return Task.CompletedTask;
    }
}

public sealed class FakeUser(Guid? id = null) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public Guid? Id { get; } = id ?? Guid.NewGuid();
    public string? TenantId => null;
    public IReadOnlyCollection<string> Permissions => [];
    public Guid RequireId() => Id!.Value;
}

/// <summary>
/// Test-only authentication: the caller is described by headers (X-Test-User, X-Test-Permissions), so API tests can
/// exercise every permission combination without issuing real tokens. Never register this outside tests.
/// </summary>
public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Scheme = "Test";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-User", out var user)) return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", user.ToString()) };
        claims.AddRange(Request.Headers["X-Test-Permissions"].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(permission => new Claim("permission", permission)));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme)));
    }
}

/// <summary>Boots the real application (same pipeline as production) with test authentication and an in-memory audit writer.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public MemoryAuditWriter Audit { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Secret", new string('x', 48));
        builder.UseSetting("RateLimit:PermitLimit", "100000");
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = TestAuthHandler.Scheme;
                    options.DefaultAuthenticateScheme = TestAuthHandler.Scheme;
                    options.DefaultChallengeScheme = TestAuthHandler.Scheme;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.Scheme, _ => { });

            services.RemoveAll<IAuditWriter>();
            services.AddSingleton<IAuditWriter>(Audit);
        });
    }

    /// <summary>An HttpClient that calls the API as a user holding exactly these permissions.</summary>
    public HttpClient CreateClientFor(Guid userId, params string[] permissions)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", userId.ToString());
        client.DefaultRequestHeaders.Add("X-Test-Permissions", string.Join(',', permissions));
        return client;
    }
}
