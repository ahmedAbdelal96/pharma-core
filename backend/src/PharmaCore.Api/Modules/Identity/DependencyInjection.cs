using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using PharmaCore.Api.Common.Authentication;
using PharmaCore.Api.Common.Auditing;
using PharmaCore.Api.Modules.Identity.Authentication;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Identity.Services;

using SessionSecurityOptions = PharmaCore.Api.Common.Authentication.SessionOptions;

namespace PharmaCore.Api.Modules.Identity;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.AddOptions<SessionSecurityOptions>()
            .BindConfiguration(SessionSecurityOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(options => options.RenewalMinIntervalMinutes < options.IdleTimeoutMinutes, "Security:Session renewal interval must be shorter than the idle timeout.")
            .ValidateOnStart();
        services.AddOptions<LoginSecurityOptions>()
            .BindConfiguration(LoginSecurityOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = SessionAuthenticationDefaults.Scheme;
            options.DefaultChallengeScheme = SessionAuthenticationDefaults.Scheme;
        }).AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(SessionAuthenticationDefaults.Scheme, _ => { });

        services.AddSingleton<IPasswordHasher<UserAccount>, PasswordHasher<UserAccount>>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<ICurrentUserContext, CurrentUserContext>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<IAuditQueryService, AuditQueryService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IIdentityPublicReadService, IdentityPublicReadService>();
        services.AddScoped<IIdentityLifecycleService, IdentityLifecycleService>();
        services.AddScoped<IIdentityOwnerLifecycleGuard, IdentityOwnerLifecycleGuard>();
        services.AddScoped<IBootstrapService, BootstrapService>();
        services.AddScoped<IdentityCatalogSeeder>();
        return services;
    }
}
