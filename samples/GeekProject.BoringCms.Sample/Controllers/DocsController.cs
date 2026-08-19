using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using GeekProject.BoringCms.Sample.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Sample.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DocsController(IDocsStore store, IOptions<DocsOptions> options) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => await PageCore("", "Index", cancellationToken);

    public async Task<IActionResult> Page(string? path, CancellationToken cancellationToken) => await PageCore(path ?? "", "Page", cancellationToken);

    private async Task<IActionResult> PageCore(string path, string viewName, CancellationToken cancellationToken)
    {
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
}