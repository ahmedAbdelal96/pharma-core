using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace PharmaCore.Api.Common.Authorization;

public sealed class PermissionRequirement(params string[] permissionCodes) : IAuthorizationRequirement
{
    public IReadOnlyList<string> PermissionCodes { get; } = permissionCodes;

    // Kept for diagnostics/backward compatibility with the original single-code shape.
    public string PermissionCode => PermissionCodes.FirstOrDefault() ?? string.Empty;
}

public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (requirement.PermissionCodes.Any(code => context.User.HasClaim("permission", code)))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public const string Prefix = "PharmaCore.Permission:";

    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(Prefix, StringComparison.Ordinal))
        {
            var permissionCodes = policyName[Prefix.Length..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var policy = new AuthorizationPolicyBuilder("PharmaCore.Session")
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permissionCodes))
                .Build();
            return Task.FromResult<AuthorizationPolicy?>(policy);
        }

        return base.GetPolicyAsync(policyName);
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    public RequirePermissionAttribute(string permissionCode)
    {
        PermissionCode = permissionCode;
        Policy = PermissionPolicyProvider.Prefix + permissionCode;
    }

    public string PermissionCode { get; }
}

/// <summary>
/// Any-of permission gate for the small-pharmacy fast paths (for example, an
/// employee who may create a purchase must be able to look up supplier items
/// and reopen a held invoice without also being granted full purchase view).
/// The owning service still performs the precise business check.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class RequireAnyPermissionAttribute : AuthorizeAttribute
{
    public RequireAnyPermissionAttribute(params string[] permissionCodes)
    {
        if (permissionCodes.Length == 0) throw new ArgumentException("At least one permission code is required.", nameof(permissionCodes));
        PermissionCodes = permissionCodes;
        Policy = PermissionPolicyProvider.Prefix + string.Join(",", permissionCodes);
    }

    public IReadOnlyList<string> PermissionCodes { get; }
}
