using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.UnitTests;

public sealed class PaginationTests
{
    [Fact]
    public void PageRequest_clamps_invalid_values_to_safe_bounds()
    {
        var request = new PageRequest(0, 500);

        Assert.Equal(1, request.Page);
        Assert.Equal(100, request.PageSize);
        Assert.Equal(0, request.Skip);
    }
}
