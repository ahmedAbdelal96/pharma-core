using Microsoft.AspNetCore.Mvc;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Logging;
using PharmaCore.Api.Common.Middleware;
using PharmaCore.Api.Common.Security;
using PharmaCore.Api.Common.Time;

namespace PharmaCore.Api.Extensions;

public static class CommonServiceExtensions
{
    public static IServiceCollection AddCommonServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthPolicies.ProtectedApi, policy =>
            {
                policy.RequireAuthenticatedUser();
            });
        });
        services.AddHttpContextAccessor();
        services.AddSingleton<IDailyLogReader, DailyFileLogReader>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddOptions<PharmacyTimeOptions>()
            .Bind(configuration.GetSection(PharmacyTimeOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.TimeZoneId)
                && TryFindTimeZone(options.TimeZoneId), "PharmacyTime:TimeZoneId must be a recognized time zone ID.")
            .ValidateOnStart();
        services.AddSingleton<IPharmacyCalendar, PharmacyCalendar>();
        services.AddOptions<CsrfOptions>()
            .Configure(options =>
            {
                options.AllowedOrigins = configuration
                    .GetSection(CsrfOptions.SectionName)
                    .GetSection(nameof(CsrfOptions.AllowedOrigins))
                    .Get<string[]>() ?? [];
            })
            .Validate(options => options.AllowedOrigins.Length > 0 && options.AllowedOrigins.All(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri) && !string.IsNullOrWhiteSpace(uri.Host)), "Security:Csrf:AllowedOrigins must contain at least one absolute origin.")
            .ValidateOnStart();
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var problem = new ValidationProblemDetails(context.ModelState)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Validation failed",
                    Instance = context.HttpContext.Request.Path
                };
                problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
                return new BadRequestObjectResult(problem);
            };
        });

        return services;
    }

    private static bool TryFindTimeZone(string timeZoneId)
    {
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); return true; }
        catch (TimeZoneNotFoundException) { return false; }
        catch (InvalidTimeZoneException) { return false; }
    }
}
