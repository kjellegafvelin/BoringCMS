using GeekProject.BoringCms.Blog;
using GeekProject.BoringCms.Models;
using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Sample.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
public sealed class BlogController(IBlogStore store, IOptions<BlogOptions> options) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var posts = await store.GetPostsAsync(cancellationToken);
        var path = PathOptions.NormalizeRoute(options.Value.Path);
        return View(new BlogIndexViewModel
        {
            Posts = posts.Select(post => ToViewModel(post, path)).ToList()
        });
    }

    public async Task<IActionResult> Post(string slug, CancellationToken cancellationToken)
    {
        var post = await store.GetPostAsync(slug, cancellationToken);
        return post is null ? NotFound() : View(ToViewModel(post, PathOptions.NormalizeRoute(options.Value.Path)));
    }

    private static BlogPostViewModel ToViewModel(BlogPost post, string path) => new()
    {
        Title = post.Title, Html = post.Html, IsDraft = post.IsDraft,
        PublishedAt = post.PublishedAt, UpdatedAt = post.UpdatedAt,
        Url = path + "/" + post.Slug
    };
}