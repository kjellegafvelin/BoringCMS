using GeekProject.BoringCms.Blog;
using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using GeekProject.BoringCms.Sample.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Sample.Controllers;

[ApiExplorerSettings(IgnoreApi = true)]
public sealed class BlogController(IBlogStore store, IOptions<BlogOptions> options) : Controller
{
    public async Task<IActionResult> Index([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return NotFound();
        }

        var currentPage = page ?? 1;
        var currentPageSize = pageSize ?? options.Value.DefaultPageSize;
        BlogPostPage postPage;
        try
        {
            postPage = await store.GetPostsPageAsync(currentPage, currentPageSize, cancellationToken);
        }
        catch (ArgumentOutOfRangeException)
        {
            return NotFound();
        }

        if (currentPage > 1 && (postPage.TotalPages == 0 || currentPage > postPage.TotalPages))
        {
            return NotFound();
        }

        var path = PathOptions.NormalizeRoute(options.Value.Path);
        return View(new BlogIndexViewModel
        {
            Posts = postPage.Posts.Select(post => ToViewModel(post, path)).ToList(),
            Page = postPage.Page,
            PageSize = postPage.PageSize,
            TotalCount = postPage.TotalCount,
            TotalPages = postPage.TotalPages
        });
    }

    public async Task<IActionResult> Post(string slug, CancellationToken cancellationToken)
    {
        var post = await store.GetPostAsync(slug, cancellationToken);
        if (post is null)
        {
            return NotFound();
        }

        var path = PathOptions.NormalizeRoute(options.Value.Path);
        var relatedPosts = post.Tags.Count == 0
            ? []
            : (await store.GetPostsByTagsAsync(post.Tags, 4, cancellationToken))
                .Where(relatedPost => relatedPost.Id != post.Id)
                .Take(3)
                .Select(relatedPost => new RelatedBlogPostViewModel
                {
                    Title = relatedPost.Title,
                    Url = path + "/" + relatedPost.Slug,
                    PublishedAt = relatedPost.PublishedAt
                })
                .ToList();

        return View(ToViewModel(post, path, relatedPosts));
    }

    private static BlogPostViewModel ToViewModel(BlogPost post, string path, IReadOnlyList<RelatedBlogPostViewModel>? relatedPosts = null) => new()
    {
        Title = post.Title, Html = post.Html, IsDraft = post.IsDraft,
        PublishedAt = post.PublishedAt, UpdatedAt = post.UpdatedAt,
        Url = path + "/" + post.Slug,
        Tags = post.Tags,
        RelatedPosts = relatedPosts ?? []
    };
}