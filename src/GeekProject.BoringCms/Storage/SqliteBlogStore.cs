using GeekProject.BoringCms.Blog;
using GeekProject.BoringCms.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Storage;

internal sealed class SqliteBlogStore(
    SqliteConnectionFactory connectionFactory,
    IDbContextFactory<BlogDbContext> dbContextFactory,
    IOptions<BoringCmsOptions> options,
    IOptions<BlogOptions> blogOptions,
    IHostEnvironment environment) : IBlogStore
{
    private bool IncludeDrafts => options.Value.IncludeDrafts && environment.IsDevelopment();

    public async Task<BlogPost?> GetPostAsync(string slug, CancellationToken cancellationToken = default)
    {
        await ValidateSchemaAsync(cancellationToken);
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.BlogPosts
            .AsNoTracking()
            .Where(post => post.Slug == slug && (IncludeDrafts || !post.IsDraft))
            .Select(ToBlogPost())
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BlogPost>> GetPostsAsync(CancellationToken cancellationToken = default)
    {
        await ValidateSchemaAsync(cancellationToken);
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.BlogPosts
            .AsNoTracking()
            .Where(post => IncludeDrafts || !post.IsDraft)
            .OrderByDescending(post => post.PublishedAt)
            .ThenBy(post => post.Slug)
            .Select(ToBlogPost())
            .ToListAsync(cancellationToken);
    }

    public async Task<BlogPostPage> GetPostsPageAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), page, "Page must be at least 1.");
        }

        var pagingOptions = blogOptions.Value;
        if (pageSize < 1 || pageSize > pagingOptions.MaxPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), pageSize, $"Page size must be between 1 and {pagingOptions.MaxPageSize}.");
        }

        await ValidateSchemaAsync(cancellationToken);
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var visiblePosts = context.BlogPosts
            .AsNoTracking()
            .Where(post => (IncludeDrafts || !post.IsDraft) && post.PublishedAt <= DateTime.Today);
        var totalCount = await visiblePosts.CountAsync(cancellationToken);
        var totalPages = (totalCount + pageSize - 1) / pageSize;
        if ((page > totalPages && totalPages > 0) || (page > 1 && totalPages == 0))
        {
            return new BlogPostPage
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages
            };
        }

        var posts = await visiblePosts
            .OrderByDescending(post => post.PublishedAt)
            .ThenBy(post => post.Slug)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ToBlogPost())
            .ToListAsync(cancellationToken);

        return new BlogPostPage
        {
            Posts = posts,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }

    private async Task ValidateSchemaAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
    }

    private static System.Linq.Expressions.Expression<Func<BlogPostEntity, BlogPost>> ToBlogPost() => post => new BlogPost
    {
        Id = post.Id,
        SourcePath = post.SourcePath,
        Slug = post.Slug,
        Title = post.Title,
        Description = post.Description,
        Html = post.Html,
        IsDraft = post.IsDraft,
        PublishedAt = post.PublishedAt,
        UpdatedAt = post.UpdatedAt
    };
}
