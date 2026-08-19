namespace GeekProject.BoringCms.Blog;

public sealed class BlogPostPage
{
    public IReadOnlyList<BlogPost> Posts { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}