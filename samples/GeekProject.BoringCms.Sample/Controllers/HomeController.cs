using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using GeekProject.BoringCms.Sample.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace GeekProject.BoringCms.Sample.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
public sealed class HomeController(IServiceProvider services) : Controller
{
    public IActionResult Index()
    {
        var blog = services.GetService<IBlogStore>() is not null
            ? services.GetService<Microsoft.Extensions.Options.IOptions<BlogOptions>>()?.Value
            : null;
        var docs = services.GetService<IDocsStore>() is not null
            ? services.GetService<Microsoft.Extensions.Options.IOptions<DocsOptions>>()?.Value
            : null;

        return View(new HomeViewModel
        {
            BlogPath = blog is null ? null : PathOptions.NormalizeRoute(blog.Path),
            DocsPath = docs is null ? null : PathOptions.NormalizeRoute(docs.Path)
        });
    }
}