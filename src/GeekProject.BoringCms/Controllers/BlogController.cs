using GeekProject.BoringCms.Blog;
using GeekProject.BoringCms.Models;
using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
public sealed class BlogController(IBlogStore store, IOptions<BlogOptions> options, IHostEnvironment environment) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        EnsureHostView("Index", options.Value.UseDefaultViews, "Blog");
        var posts = await store.GetPostsAsync(cancellationToken);
        var path = PathOptions.NormalizeRoute(options.Value.Path);
        return View(new BlogIndexViewModel
        {
            Posts = posts.Select(post => ToViewModel(post, path)).ToList()
        });
    }

    public async Task<IActionResult> Post(string slug, CancellationToken cancellationToken)
    {
        EnsureHostView("Post", options.Value.UseDefaultViews, "Blog");
        var post = await store.GetPostAsync(slug, cancellationToken);
        return post is null ? NotFound() : View(ToViewModel(post, PathOptions.NormalizeRoute(options.Value.Path)));
    }

    private void EnsureHostView(string viewName, bool useDefaultViews, string folder)
    {
        if (!useDefaultViews && !System.IO.File.Exists(Path.Combine(environment.ContentRootPath, "Views", folder, viewName + ".cshtml")))
        {
            throw new InvalidOperationException($"BoringCMS default views are disabled, but Views/{folder}/{viewName}.cshtml was not found.");
        }
    }

    private static BlogPostViewModel ToViewModel(BlogPost post, string path) => new()
    {
        Title = post.Title, Html = post.Html, IsDraft = post.IsDraft,
        PublishedAt = post.PublishedAt, UpdatedAt = post.UpdatedAt,
        Url = path + "/" + post.Slug
    };
}
