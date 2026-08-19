using GeekProject.BoringCms.Extensions;
using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Tests;

public sealed class RuntimeRegistrationTests
{
    [Fact]
    public void AddBoringCms_registers_only_enabled_modules()
    {
        var services = new ServiceCollection();
        services.AddBoringCms();

        using var provider = services.BuildServiceProvider();

        Assert.Null(provider.GetService<IBlogStore>());
        Assert.Null(provider.GetService<IDocsStore>());
    }

    [Fact]
    public void AddBlog_and_AddDocs_register_stores_and_options()
    {
        var services = new ServiceCollection();
        services
            .AddBoringCms(options =>
            {
                options.DatabasePath = "content.db";
                options.IncludeDrafts = true;
            })
            .AddBlog(options => options.Path = "/articles/")
            .AddDocs(options => options.Path = "manual");

        using var provider = services.BuildServiceProvider();

        Assert.NotNull(services.SingleOrDefault(descriptor => descriptor.ServiceType == typeof(IBlogStore)));
        Assert.NotNull(services.SingleOrDefault(descriptor => descriptor.ServiceType == typeof(IDocsStore)));
        Assert.Equal("content.db", provider.GetRequiredService<IOptions<BoringCmsOptions>>().Value.DatabasePath);
        Assert.True(provider.GetRequiredService<IOptions<BoringCmsOptions>>().Value.IncludeDrafts);
        Assert.Equal("/articles/", provider.GetRequiredService<IOptions<BlogOptions>>().Value.Path);
        Assert.Equal("manual", provider.GetRequiredService<IOptions<DocsOptions>>().Value.Path);
    }

    [Fact]
    public void AddBlog_uses_expected_paging_defaults()
    {
        var services = new ServiceCollection();
        services.AddBoringCms().AddBlog();

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<BlogOptions>>().Value;

        Assert.Equal(10, options.DefaultPageSize);
        Assert.Equal(100, options.MaxPageSize);
    }
}
