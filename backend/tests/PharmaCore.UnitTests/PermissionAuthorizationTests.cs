using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using PharmaCore.Api.Common.Authorization;

namespace PharmaCore.UnitTests;

public sealed class PermissionAuthorizationTests
{
    [Fact]
    public async Task Any_permission_requirement_succeeds_with_one_matching_claim()
    {
        var requirement = new PermissionRequirement("purchases.view", "purchases.create", "purchases.edit");
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("permission", "purchases.create")], "test"));
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);

        await new PermissionAuthorizationHandler().HandleAsync(context);

        Assert.True(context.HasSucceeded);
    }

    [Fact]
    public async Task Any_permission_requirement_fails_without_a_matching_claim()
    {
        var requirement = new PermissionRequirement("cash.expense.record", "cash.income.record");
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("permission", "cash.summary.view")], "test"));
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);

        await new PermissionAuthorizationHandler().HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }

    [Fact]
    public void Require_any_permission_attribute_builds_one_any_of_policy()
    {
        var attribute = new RequireAnyPermissionAttribute("purchases.view", "purchases.create");

        Assert.Equal("PharmaCore.Permission:purchases.view,purchases.create", attribute.Policy);
        Assert.Equal(["purchases.view", "purchases.create"], attribute.PermissionCodes);
    }
}
