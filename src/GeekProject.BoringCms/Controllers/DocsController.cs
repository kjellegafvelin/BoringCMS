using GeekProject.BoringCms.Models;
using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DocsController(IDocsStore store, IOptions<DocsOptions> options, IHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => await PageCore("", "Index", cancellationToken);

    public async Task<IActionResult> Page(string? path, CancellationToken cancellationToken) => await PageCore(path ?? "", "Page", cancellationToken);

    private async Task<IActionResult> PageCore(string path, string viewName, CancellationToken cancellationToken)
    {
        EnsureHostView(viewName, options.Value.UseDefaultViews);
        var node = await store.GetNodeAsync(path, cancellationToken);
        if (node is null)
        {
            return NotFound();
        }

        var docsPath = PathOptions.NormalizeRoute(options.Value.Path);
        return View(viewName, new DocsPageViewModel
        {
            Title = node.Title, Html = node.Html, IsDraft = node.IsDraft, UpdatedAt = node.UpdatedAt,
            Url = docsPath + (string.IsNullOrEmpty(node.RelativePath) ? "" : "/" + node.RelativePath),
            Navigation = await store.GetNavigationAsync(cancellationToken)
        });
    }

    private void EnsureHostView(string viewName, bool useDefaultViews)
    {
        if (!useDefaultViews && !System.IO.File.Exists(Path.Combine(environment.ContentRootPath, "Views", "Docs", viewName + ".cshtml")))
        {
            throw new InvalidOperationException($"BoringCMS default views are disabled, but Views/Docs/{viewName}.cshtml was not found.");
        }
    }
}
