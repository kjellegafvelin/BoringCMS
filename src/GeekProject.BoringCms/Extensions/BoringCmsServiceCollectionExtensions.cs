using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeekProject.BoringCms.Extensions;

public static class BoringCmsServiceCollectionExtensions
{
    public static IServiceCollection AddBoringCms(this IServiceCollection services, Action<BoringCmsOptions>? configure = null)
    {
        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.AddSingleton<SqliteConnectionFactory>();
        return services;
    }

    public static IServiceCollection AddBlog(this IServiceCollection services, Action<BlogOptions>? configure = null)
    {
        services.AddOptions<BlogOptions>()
            .Validate(options => options.DefaultPageSize > 0 && options.DefaultPageSize <= options.MaxPageSize,
                "DefaultPageSize must be positive and no greater than MaxPageSize.")
            .Validate(options => options.MaxPageSize > 0, "MaxPageSize must be positive.");

        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.AddDbContextFactory<BlogDbContext>((serviceProvider, builder) =>
            builder.UseSqlite(serviceProvider.GetRequiredService<SqliteConnectionFactory>().ConnectionString));
        services.AddSingleton<IBlogStore, SqliteBlogStore>();
        return services;
    }

    public static IServiceCollection AddDocs(this IServiceCollection services, Action<DocsOptions>? configure = null)
    {
        services.AddOptions<DocsOptions>();

        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.AddSingleton<IDocsStore, SqliteDocsStore>();
        return services;
    }
}
