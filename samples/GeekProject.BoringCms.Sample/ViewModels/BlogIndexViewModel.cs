namespace GeekProject.BoringCms.Sample.ViewModels;

public sealed class BlogIndexViewModel
{
    public IReadOnlyList<BlogPostViewModel> Posts { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
}