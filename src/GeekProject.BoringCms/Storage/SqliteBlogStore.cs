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
        Html = post.Html,
        IsDraft = post.IsDraft,
        PublishedAt = post.PublishedAt,
        UpdatedAt = post.UpdatedAt
    };
}
