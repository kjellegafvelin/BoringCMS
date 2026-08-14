using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GeekProject.BoringCms.Extensions;

public static class BoringCmsEndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapBoringCms(this IEndpointRouteBuilder endpoints)
    {
        var services = endpoints.ServiceProvider;
        var blog = services.GetService<Microsoft.Extensions.Options.IOptions<BlogOptions>>()?.Value;
        var docs = services.GetService<Microsoft.Extensions.Options.IOptions<DocsOptions>>()?.Value;

        endpoints.MapControllerRoute("boringcms-home", "", new { controller = "Home", action = "Index" });

        if (services.GetService<IBlogStore>() is not null && blog is not null)
        {
            var path = PathOptions.NormalizeRoute(blog.Path).Trim('/');
            endpoints.MapControllerRoute("boringcms-blog-index", path, new { controller = "Blog", action = "Index" });
            endpoints.MapControllerRoute("boringcms-blog-post", path + "/{slug}", new { controller = "Blog", action = "Post" });
        }

        if (services.GetService<IDocsStore>() is not null && docs is not null)
        {
            var path = PathOptions.NormalizeRoute(docs.Path).Trim('/');
            endpoints.MapControllerRoute("boringcms-docs-index", path, new { controller = "Docs", action = "Index" });
            endpoints.MapControllerRoute("boringcms-docs-page", path + "/{**path}", new { controller = "Docs", action = "Page" });
        }

        return endpoints;
    }
}
