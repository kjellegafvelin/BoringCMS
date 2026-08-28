namespace GeekProject.BoringCms.Sample.ViewModels;

public sealed class BlogPostViewModel
{
    public string Title { get; init; } = "";
    public string Html { get; init; } = "";
    public string Url { get; init; } = "";
    public bool IsDraft { get; init; }
    public DateTime PublishedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
    public IReadOnlyList<RelatedBlogPostViewModel> RelatedPosts { get; init; } = [];
}

public sealed class RelatedBlogPostViewModel
{
    public string Title { get; init; } = "";
    public string Url { get; init; } = "";
    public DateTime PublishedAt { get; init; }
}