using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using __RootNamespace__.Common.Audit;
using __RootNamespace__.Common.Errors;
using __RootNamespace__.Common.Http;
using __RootNamespace__.Common.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace __RootNamespace__.Common.Extensions;

/// <summary>
/// Composition of the shared kernel. Program.cs calls these two methods (plus each module's AddXModule);
/// everything cross-cutting is configured here, in one place, identically for production and tests.
/// </summary>
public static class KernelExtensions
{
    public static IServiceCollection AddCommonKernel(this IServiceCollection services, IConfiguration config)
    {
        // ---- MVC: unified envelope, audit, strict JSON, one validation error shape ----
        services.AddControllers(options =>
            {
                options.Filters.Add<ResponseEnvelopeFilter>();
                options.Filters.Add<AuditActionFilter>();
            })
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow; // blocks mass assignment
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context => new ProblemJsonResult(
                    ProblemFactory.Create(
                        context.HttpContext, 400, ErrorCodes.ValidationFailed, "Request validation failed",
                        ProblemFactory.FromModelState(context.ModelState)));
            });

        // ---- Errors: every failure path ends in the same problem+json ----
        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context =>
            {
                // Framework-generated problems (404 routing, 405, ...) get the same shape as ours.
                var problem = context.ProblemDetails;
                problem.Type = "about:blank";
                problem.Instance ??= context.HttpContext.Request.Path;
                problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
                problem.Extensions.TryAdd("timestamp", DateTimeOffset.UtcNow);
                if (!problem.Extensions.ContainsKey("code"))
                    problem.Extensions["code"] = ErrorCodes.ForStatus(problem.Status ?? 500);
            });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // ---- Security: authenticated by default, permission policies, problem bodies for 401/403 ----
        services.AddApiAuthentication();
        services.AddAuthorization(options =>
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemAuthorizationResultHandler>();

        // ---- Request context, audit ----
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<AuditActionFilter>();
        services.AddScoped<AuditService>();
        services.AddSingleton<IAuditWriter, LoggerAuditWriter>(); // replace with a database writer before production

        // ---- Edge protection: rate limit, CORS, forwarded headers ----
        var permitLimit = config.GetValue("RateLimit:PermitLimit", 100);
        var windowSeconds = config.GetValue("RateLimit:WindowSeconds", 60);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = TimeSpan.FromSeconds(windowSeconds) }));
            options.OnRejected = async (context, cancellationToken) =>
            {
                var http = context.HttpContext;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    http.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await http.Response.WriteAsJsonAsync(
                    ProblemFactory.Create(http, 429, ErrorCodes.RateLimited, "Too many requests"),
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };
        });

        var origins = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
        if (origins.Length > 0)
        {
            services.AddCors(options => options.AddDefaultPolicy(policy =>
                policy.WithOrigins(origins).WithMethods("GET", "POST", "PUT", "PATCH", "DELETE").AllowAnyHeader().AllowCredentials().SetPreflightMaxAge(TimeSpan.FromMinutes(10))));
        }

        if (config.GetValue("ForwardedHeaders:Enabled", false))
        {
            services.Configure<ForwardedHeadersOptions>(options =>
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        }

        // ---- Operations ----
        services.AddHealthChecks(); // add readiness checks with .AddCheck("db", ..., tags: ["ready"])
        services.AddApiDocs(config);

        return services;
    }

    public static WebApplication UseCommonPipeline(this WebApplication app)
    {
        if (app.Configuration.GetValue("ForwardedHeaders:Enabled", false)) app.UseForwardedHeaders();

        app.UseMiddleware<RequestIdMiddleware>();
        app.UseExceptionHandler();

        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            await next();
        });

        if (!app.Environment.IsDevelopment()) app.UseHsts();
        app.UseStatusCodePages(); // 404/405 and other empty responses become problem+json too

        if ((app.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? []).Length > 0) app.UseCors();

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseApiDocs();

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous().DisableRateLimiting();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous().DisableRateLimiting();
        return app;
    }
}
