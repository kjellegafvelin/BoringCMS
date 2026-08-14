namespace GeekProject.BoringCms.Models;

public sealed class BlogIndexViewModel
{
    public IReadOnlyList<BlogPostViewModel> Posts { get; init; } = [];
}
