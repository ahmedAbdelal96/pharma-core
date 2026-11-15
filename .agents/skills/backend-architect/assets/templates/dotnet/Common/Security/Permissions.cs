using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace __RootNamespace__.Common.Security;

/// <summary>
/// Declares the permission an action needs, e.g. <c>[HasPermission("products:update")]</c>.
/// Several attributes on one action mean ALL are required. Every endpoint must declare its policy:
/// <c>[HasPermission]</c>, <c>[Authorize]</c> (any logged-in user) or <c>[AllowAnonymous]</c> (public).
/// The fallback policy still requires authentication, so a forgotten attribute is never public.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "perm:";

    public HasPermissionAttribute(string permission) => Policy = PolicyPrefix + permission;
}

public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

/// <summary>Builds a policy on demand for any "perm:xxx" name, so permissions need no per-policy registration.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
            return await base.GetPolicyAsync(policyName);

        return new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(policyName[HasPermissionAttribute.PolicyPrefix.Length..]))
            .Build();
    }
}

/// <summary>
/// Succeeds when the token carries the permission claim (or "*", i.e. super admin).
/// NOTE: claims inside a token go stale until it expires. For instant revocation, load permissions from a
/// cache keyed by user id here instead of trusting the token.
/// </summary>
public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.HasClaim(c => c.Type == "permission" && (c.Value == requirement.Permission || c.Value == "*")))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
