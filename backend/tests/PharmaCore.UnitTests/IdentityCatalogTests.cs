using PharmaCore.Api.Modules.Identity.Services;

namespace PharmaCore.UnitTests;

public sealed class IdentityCatalogTests
{
    [Fact]
    public void Permission_catalog_codes_and_stable_ids_are_unique()
    {
        var permissions = IdentityCatalog.Permissions;

        Assert.Equal(permissions.Count, permissions.Select(item => item.Code).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(permissions.Count, permissions.Select(item => IdentityCatalog.StableId($"permission:{item.Code}")).Distinct().Count());
    }
}
