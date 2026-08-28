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

    public async Task<IReadOnlyList<BlogPost>> GetPostsByTagsAsync(IReadOnlyCollection<string> tags, int count, CancellationToken cancellationToken = default)
    {
        var normalizedTags = NormalizeTags(tags);
        var maxPageSize = blogOptions.Value.MaxPageSize;
        if (count < 1 || count > maxPageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, $"Count must be between 1 and {maxPageSize}.");
        }

        await ValidateSchemaAsync(cancellationToken);
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.BlogPosts
            .AsNoTracking()
            .Where(post => (IncludeDrafts || !post.IsDraft) && post.PublishedAt <= DateTime.Today)
            .Where(post => post.TagLinks.Any(link => normalizedTags.Contains(link.BlogTag.Name)))
            .OrderByDescending(post => post.PublishedAt)
            .ThenBy(post => post.Slug)
            .Take(count)
            .Select(ToBlogPost())
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetAllTagsAsync(CancellationToken cancellationToken = default)
    {
        await ValidateSchemaAsync(cancellationToken);
        await using var context = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await context.BlogTags
            .AsNoTracking()
            .Where(tag => tag.PostLinks.Any(link =>
                (IncludeDrafts || !link.BlogPost.IsDraft) && link.BlogPost.PublishedAt <= DateTime.Today))
            .OrderBy(tag => tag.Name)
            .ThenBy(tag => tag.DisplayName)
            .Select(tag => tag.DisplayName)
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
        Description = post.Description,
        Html = post.Html,
        IsDraft = post.IsDraft,
        PublishedAt = post.PublishedAt,
        UpdatedAt = post.UpdatedAt,
        Tags = post.TagLinks
            .OrderBy(link => link.Position)
            .Select(link => link.BlogTag.DisplayName)
            .ToList()
    };

    private static string[] NormalizeTags(IReadOnlyCollection<string> tags)
    {
        ArgumentNullException.ThrowIfNull(tags);
        var normalizedTags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tag in tags)
        {
            if (string.IsNullOrWhiteSpace(tag))
            {
                throw new ArgumentException("Tags must contain one or more non-blank values.", nameof(tags));
            }

            normalizedTags.Add(tag.Trim().ToUpperInvariant());
        }

        if (normalizedTags.Count == 0)
        {
            throw new ArgumentException("At least one tag is required.", nameof(tags));
        }

        return normalizedTags.ToArray();
    }
}
