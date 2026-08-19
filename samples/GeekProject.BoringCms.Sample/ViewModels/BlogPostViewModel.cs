namespace GeekProject.BoringCms.Sample.ViewModels;

public sealed class BlogPostViewModel
{
    public string Title { get; init; } = "";
    public string Html { get; init; } = "";
    public string Url { get; init; } = "";
    public bool IsDraft { get; init; }
    public DateTime PublishedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}