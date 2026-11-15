using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Extensions;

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

    [Fact]
    public void Production_configuration_without_a_signing_key_fails_startup()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
        var environment = new TestHostEnvironment { EnvironmentName = Environments.Production };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.AddCommonServices(configuration, environment));

        Assert.Contains("SigningKey", exception.Message, StringComparison.Ordinal);
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "PharmaCore.UnitTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
