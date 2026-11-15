using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using PharmaCore.Api.Common.Authentication;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Middleware;

namespace PharmaCore.Api.Extensions;

public static class CommonServiceExtensions
{
    public static IServiceCollection AddCommonServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        var hasSigningKey = !string.IsNullOrWhiteSpace(jwtOptions.SigningKey);

        if (!hasSigningKey && !environment.IsDevelopment())
        {
            throw new InvalidOperationException("Authentication:Jwt:SigningKey must be configured outside Development.");
        }

        if (hasSigningKey)
        {
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(jwtOptions.SigningKey!)),
                        ValidateIssuer = !string.IsNullOrWhiteSpace(jwtOptions.Issuer),
                        ValidIssuer = jwtOptions.Issuer,
                        ValidateAudience = !string.IsNullOrWhiteSpace(jwtOptions.Audience),
                        ValidAudience = jwtOptions.Audience,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.FromMinutes(1)
                    };
                });
        }
        else
        {
            services.AddAuthentication();
        }

        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthPolicies.ProtectedApi, policy =>
            {
                if (environment.IsDevelopment())
                {
                    policy.RequireAssertion(_ => true);
                    return;
                }

                policy.RequireAuthenticatedUser();
            });
        });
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
}
